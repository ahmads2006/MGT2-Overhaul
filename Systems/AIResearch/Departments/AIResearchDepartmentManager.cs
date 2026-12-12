using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Persistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.AIResearch.Departments
{
    public sealed class AIResearchDepartmentManager : IModSystem, IModSaveData
    {
        public const int ResearchRoomPhysicalType = 2;
        public const string DepartmentKind = "AIResearch";
        private const int CurrentDataVersion = 1;
        private const int InvalidRoomId = -1;

        private readonly object _lock = new object();
        private readonly Dictionary<int, AIResearchDepartmentRecord> _departments =
            new Dictionary<int, AIResearchDepartmentRecord>();
        private readonly Dictionary<int, string> _invalidDepartmentIds =
            new Dictionary<int, string>();
        private readonly HashSet<int> _movingRoomIds = new HashSet<int>();
        private readonly Func<IEnumerable<DepartmentRoomSnapshot>> _loadedRoomsProvider;
        private HashSet<int> _roomIdsAtConstruction;
        private HashSet<int> _roomIdsAtRedesign;
        private int _redesignRoomId = InvalidRoomId;
        private bool _pendingAISelection;
        private bool _vanillaSelectionVerified;
        private bool _constructionInProgress;
        private bool _initialized;

        public AIResearchDepartmentManager(
            Func<IEnumerable<DepartmentRoomSnapshot>> loadedRoomsProvider = null)
        {
            _loadedRoomsProvider = loadedRoomsProvider;
        }

        public string Id => "AIResearch.Departments";
        public string Name => "AI Research Departments";
        public int Priority => 4;
        public string SaveKey => "AIResearchDepartments";
        public bool IsInitialized { get { lock (_lock) { return _initialized; } } }
        public bool HasPendingAISelection { get { lock (_lock) { return _pendingAISelection; } } }
        public bool HasPendingRedesign { get { lock (_lock) { return _redesignRoomId != InvalidRoomId; } } }
        public int Count { get { lock (_lock) { return _departments.Count; } } }
        public event Action<int> DepartmentIdentityInvalidated;

        public void Initialize()
        {
            lock (_lock)
                _initialized = true;
        }

        public void OnNewGame()
        {
            ResetState();
        }

        public void OnSaveLoaded()
        {
            if (_loadedRoomsProvider == null)
            {
                Plugin.Log?.LogWarning("[AIResearchDepartments] No loaded-room provider is configured; department reconciliation was skipped.");
                return;
            }

            try
            {
                int removed = ReconcileDepartments(_loadedRoomsProvider());
                Plugin.Log?.LogInfo(
                    $"[AIResearchDepartments] Reconciled {Count} department record(s) against loaded rooms; removed {removed} invalid or missing record(s).");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchDepartments] Failed to reconcile loaded rooms; persisted records were retained: {ex}");
            }
        }

        public void OnDayPassed(int day, int month, int year)
        {
        }

        public void OnMonthPassed(int month, int year)
        {
        }

        public void OnSave()
        {
        }

        public void OnShutdown()
        {
            lock (_lock)
            {
                ClearPendingSelection_NoLock();
                _movingRoomIds.Clear();
                ClearRedesign_NoLock();
                _initialized = false;
            }
        }

        public bool IsAIDepartment(int roomId)
        {
            lock (_lock)
                return _departments.ContainsKey(roomId) && !_invalidDepartmentIds.ContainsKey(roomId);
        }

        public bool TryGetDepartment(int roomId, out AIResearchDepartmentRecord department)
        {
            lock (_lock)
            {
                if (_invalidDepartmentIds.ContainsKey(roomId))
                {
                    department = null;
                    return false;
                }
                return _departments.TryGetValue(roomId, out department);
            }
        }

        public DepartmentIdentityResolution ResolveIdentity(
            int roomId,
            int livePhysicalRoomType,
            out AIResearchDepartmentRecord department,
            out string reason)
        {
            lock (_lock)
            {
                department = null;
                if (_invalidDepartmentIds.TryGetValue(roomId, out reason))
                    return DepartmentIdentityResolution.Invalid;

                if (!_departments.TryGetValue(roomId, out AIResearchDepartmentRecord record))
                {
                    reason = null;
                    return DepartmentIdentityResolution.None;
                }

                if (record.RoomId != roomId ||
                    record.PhysicalRoomType != ResearchRoomPhysicalType ||
                    !string.Equals(record.Kind, DepartmentKind, StringComparison.Ordinal) ||
                    record.SchemaVersion != CurrentDataVersion ||
                    livePhysicalRoomType != ResearchRoomPhysicalType)
                {
                    reason = $"Stored identity does not match the live Research Room (type {livePhysicalRoomType}).";
                    return DepartmentIdentityResolution.Invalid;
                }

                department = record;
                reason = null;
                return DepartmentIdentityResolution.Valid;
            }
        }

        public IReadOnlyList<AIResearchDepartmentRecord> GetDepartments()
        {
            lock (_lock)
                return _departments.Values
                    .Where(record => !_invalidDepartmentIds.ContainsKey(record.RoomId))
                    .OrderBy(record => record.RoomId)
                    .ToArray();
        }

        public bool RemoveDepartment(int roomId)
        {
            bool removed;
            lock (_lock)
            {
                if (_movingRoomIds.Contains(roomId) || _redesignRoomId == roomId)
                    return false;
                removed = _departments.Remove(roomId) | _invalidDepartmentIds.Remove(roomId);
            }
            if (removed)
                NotifyIdentityInvalidated(roomId);
            return removed;
        }

        public void BeginAIDepartmentSelection()
        {
            lock (_lock)
            {
                ClearPendingSelection_NoLock();
                ClearRedesign_NoLock();
                _pendingAISelection = true;
            }
        }

        public bool ObserveVanillaRoomSelection(int callbackArgument, int selectedType)
        {
            lock (_lock)
            {
                if (!_pendingAISelection)
                    return false;

                if (callbackArgument != ResearchRoomPhysicalType ||
                    selectedType != ResearchRoomPhysicalType)
                {
                    ClearPendingSelection_NoLock();
                    return false;
                }

                _vanillaSelectionVerified = true;
                return true;
            }
        }

        public bool BeginConstruction(
            int physicalRoomType,
            int replacementRoomId,
            IEnumerable<DepartmentRoomSnapshot> existingRooms)
        {
            lock (_lock)
            {
                if (!_pendingAISelection)
                    return false;

                if (!_vanillaSelectionVerified ||
                    physicalRoomType != ResearchRoomPhysicalType ||
                    replacementRoomId != InvalidRoomId ||
                    existingRooms == null)
                {
                    ClearPendingSelection_NoLock();
                    return false;
                }

                _roomIdsAtConstruction = new HashSet<int>(existingRooms.Select(room => room.RoomId));
                _constructionInProgress = true;
                return true;
            }
        }

        public IReadOnlyList<int> CompleteConstruction(
            int physicalRoomType,
            IEnumerable<DepartmentRoomSnapshot> currentRooms)
        {
            lock (_lock)
            {
                if (!_pendingAISelection || !_constructionInProgress || currentRooms == null)
                {
                    ClearPendingSelection_NoLock();
                    return Array.Empty<int>();
                }

                List<DepartmentRoomSnapshot> createdRooms = currentRooms
                    .Where(room => room.PhysicalRoomType == ResearchRoomPhysicalType &&
                        !_roomIdsAtConstruction.Contains(room.RoomId))
                    .GroupBy(room => room.RoomId)
                    .Select(group => group.First())
                    .ToList();

                var registeredIds = new List<int>();
                if (physicalRoomType == ResearchRoomPhysicalType &&
                    createdRooms.Count == 1 &&
                    IsValidRoomId(createdRooms[0].RoomId) &&
                    !_departments.ContainsKey(createdRooms[0].RoomId) &&
                    !_invalidDepartmentIds.ContainsKey(createdRooms[0].RoomId))
                {
                    DepartmentRoomSnapshot createdRoom = createdRooms[0];
                    _departments[createdRoom.RoomId] = CreateRecord(createdRoom.RoomId);
                    registeredIds.Add(createdRoom.RoomId);
                }

                ClearPendingSelection_NoLock();
                return registeredIds;
            }
        }

        public void CancelPendingSelection()
        {
            lock (_lock)
                ClearPendingSelection_NoLock();
        }

        public bool RegisterCopiedDepartment(int sourceRoomId, int copiedRoomId, int physicalRoomType)
        {
            lock (_lock)
            {
                if (!_departments.ContainsKey(sourceRoomId) ||
                    _invalidDepartmentIds.ContainsKey(sourceRoomId) ||
                    !IsValidRoomId(copiedRoomId) ||
                    physicalRoomType != ResearchRoomPhysicalType ||
                    _departments.ContainsKey(copiedRoomId) ||
                    _invalidDepartmentIds.ContainsKey(copiedRoomId))
                    return false;

                _departments[copiedRoomId] = CreateRecord(copiedRoomId);
                return true;
            }
        }

        public bool BeginMove(int roomId)
        {
            lock (_lock)
            {
                if (!_departments.ContainsKey(roomId))
                    return false;

                _movingRoomIds.Add(roomId);
                return true;
            }
        }

        public bool CompleteMove(int sourceRoomId, int? movedRoomId, int physicalRoomType)
        {
            bool completed = false;
            bool identityChanged = false;
            lock (_lock)
            {
                bool wasMoving = _movingRoomIds.Remove(sourceRoomId);
                if (!wasMoving || !_departments.ContainsKey(sourceRoomId))
                    return false;

                if (!movedRoomId.HasValue || physicalRoomType != ResearchRoomPhysicalType ||
                    !IsValidRoomId(movedRoomId.Value))
                {
                    _departments.Remove(sourceRoomId);
                    completed = false;
                    identityChanged = true;
                }
                else if (movedRoomId.Value != sourceRoomId)
                {
                    if (_departments.ContainsKey(movedRoomId.Value) ||
                        _invalidDepartmentIds.ContainsKey(movedRoomId.Value))
                    {
                        _departments.Remove(sourceRoomId);
                        completed = false;
                        identityChanged = true;
                    }
                    else
                    {
                        _departments.Remove(sourceRoomId);
                        _departments[movedRoomId.Value] = CreateRecord(movedRoomId.Value);
                        identityChanged = true;
                        completed = true;
                    }
                }
                else
                {
                    completed = true;
                }
            }
            if (identityChanged)
                NotifyIdentityInvalidated(sourceRoomId);
            return completed;
        }

        public void AbandonMoveTracking(int roomId)
        {
            lock (_lock)
                _movingRoomIds.Remove(roomId);
        }

        public bool BeginRedesign(int roomId, IEnumerable<DepartmentRoomSnapshot> existingRooms)
        {
            if (existingRooms == null)
                throw new ArgumentNullException(nameof(existingRooms));

            lock (_lock)
            {
                if (!_departments.ContainsKey(roomId) || _invalidDepartmentIds.ContainsKey(roomId))
                    return false;

                _redesignRoomId = roomId;
                _roomIdsAtRedesign = new HashSet<int>(existingRooms.Select(room => room.RoomId));
                return true;
            }
        }

        public bool CompleteRedesign(
            int replacementRoomId,
            int physicalRoomType,
            IEnumerable<DepartmentRoomSnapshot> currentRooms)
        {
            if (currentRooms == null)
                throw new ArgumentNullException(nameof(currentRooms));

            int invalidatedRoomId = InvalidRoomId;
            bool result;
            lock (_lock)
            {
                if (_redesignRoomId == InvalidRoomId || replacementRoomId != _redesignRoomId)
                    return false;

                int sourceRoomId = _redesignRoomId;
                List<DepartmentRoomSnapshot> rooms = currentRooms.ToList();
                if (physicalRoomType == ResearchRoomPhysicalType &&
                    rooms.Any(room => room.RoomId == sourceRoomId &&
                        room.PhysicalRoomType == ResearchRoomPhysicalType))
                {
                    ClearRedesign_NoLock();
                    return true;
                }

                List<DepartmentRoomSnapshot> replacements = physicalRoomType == ResearchRoomPhysicalType
                    ? rooms.Where(room => room.PhysicalRoomType == ResearchRoomPhysicalType &&
                        !_roomIdsAtRedesign.Contains(room.RoomId))
                        .GroupBy(room => room.RoomId)
                        .Select(group => group.First())
                        .ToList()
                    : new List<DepartmentRoomSnapshot>();

                if (replacements.Count == 1 &&
                    IsValidRoomId(replacements[0].RoomId) &&
                    !_departments.ContainsKey(replacements[0].RoomId) &&
                    !_invalidDepartmentIds.ContainsKey(replacements[0].RoomId))
                {
                    _departments.Remove(sourceRoomId);
                    _departments[replacements[0].RoomId] = CreateRecord(replacements[0].RoomId);
                    ClearRedesign_NoLock();
                    invalidatedRoomId = sourceRoomId;
                    result = true;
                }
                else
                {
                    _departments.Remove(sourceRoomId);
                    ClearRedesign_NoLock();
                    invalidatedRoomId = sourceRoomId;
                    result = false;
                }
            }
            if (invalidatedRoomId != InvalidRoomId)
                NotifyIdentityInvalidated(invalidatedRoomId);
            return result;
        }

        public void CancelPendingRedesign(IEnumerable<DepartmentRoomSnapshot> currentRooms)
        {
            if (currentRooms == null)
                throw new ArgumentNullException(nameof(currentRooms));

            int invalidatedRoomId = InvalidRoomId;
            lock (_lock)
            {
                if (_redesignRoomId != InvalidRoomId &&
                    !currentRooms.Any(room => room != null &&
                        room.RoomId == _redesignRoomId &&
                        room.PhysicalRoomType == ResearchRoomPhysicalType))
                {
                    _departments.Remove(_redesignRoomId);
                    invalidatedRoomId = _redesignRoomId;
                }

                ClearRedesign_NoLock();
            }
            if (invalidatedRoomId != InvalidRoomId)
                NotifyIdentityInvalidated(invalidatedRoomId);
        }

        public void AbandonPendingRedesign()
        {
            lock (_lock)
                ClearRedesign_NoLock();
        }

        public int ReconcileDepartments(IEnumerable<DepartmentRoomSnapshot> loadedRooms)
        {
            if (loadedRooms == null)
                throw new ArgumentNullException(nameof(loadedRooms));

            IGrouping<int, DepartmentRoomSnapshot>[] roomGroups = loadedRooms
                .Where(room => room != null)
                .GroupBy(room => room.RoomId)
                .ToArray();
            Dictionary<int, int> roomsById = roomGroups
                .ToDictionary(
                    group => group.Key,
                    group => group.Count() > 1
                        ? int.MinValue
                        : group.Any(room => room.PhysicalRoomType == ResearchRoomPhysicalType)
                        ? ResearchRoomPhysicalType
                        : group.First().PhysicalRoomType);
            int[] conflictingRoomIds = roomGroups
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToArray();

            List<int> invalidatedRoomIds;
            lock (_lock)
            {
                invalidatedRoomIds = new List<int>();
                foreach (int roomId in conflictingRoomIds)
                {
                    if (_departments.Remove(roomId))
                        invalidatedRoomIds.Add(roomId);
                    _invalidDepartmentIds[roomId] = "Multiple loaded rooms share the same room ID.";
                    Plugin.Log?.LogError(
                        $"[AIResearchDepartments] Conflicting live room IDs detected for room {roomId}; identity quarantined.");
                }
                foreach (int roomId in _departments.Keys.ToArray())
                {
                    if (!roomsById.TryGetValue(roomId, out int physicalRoomType))
                    {
                        _departments.Remove(roomId);
                        invalidatedRoomIds.Add(roomId);
                    }
                    else if (physicalRoomType != ResearchRoomPhysicalType)
                    {
                        _departments.Remove(roomId);
                        _invalidDepartmentIds[roomId] =
                            $"Stored AI Research Department no longer matches live room type {physicalRoomType}.";
                        invalidatedRoomIds.Add(roomId);
                        Plugin.Log?.LogError(
                            $"[AIResearchDepartments] Stale identity for room {roomId} conflicts with live room type {physicalRoomType}; identity quarantined.");
                    }
                }
                foreach (int roomId in _invalidDepartmentIds.Keys.ToArray())
                {
                    if (!roomsById.ContainsKey(roomId))
                    {
                        _invalidDepartmentIds.Remove(roomId);
                        invalidatedRoomIds.Add(roomId);
                    }
                }
            }
            foreach (int roomId in invalidatedRoomIds.Distinct())
                NotifyIdentityInvalidated(roomId);
            return invalidatedRoomIds.Count;
        }

        public JToken SaveData()
        {
            lock (_lock)
            {
                var saveData = new AIResearchDepartmentSaveData
                {
                    Version = CurrentDataVersion,
                    Departments = _departments.Values.OrderBy(record => record.RoomId).ToList(),
                    InvalidDepartmentIds = new Dictionary<int, string>(_invalidDepartmentIds)
                };
                return JToken.Parse(JsonConvert.SerializeObject(saveData));
            }
        }

        public void LoadData(JToken token)
        {
            if (token == null)
            {
                ResetState();
                return;
            }

            AIResearchDepartmentSaveData loaded;
            try
            {
                loaded = token.ToObject<AIResearchDepartmentSaveData>();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchDepartments] Invalid sidecar data; resetting departments: {ex}");
                ResetState();
                return;
            }

            if (loaded == null || loaded.Version != CurrentDataVersion || loaded.Departments == null)
            {
                Plugin.Log?.LogWarning("[AIResearchDepartments] Unsupported or invalid sidecar data; resetting departments.");
                ResetState();
                return;
            }

            lock (_lock)
            {
                _departments.Clear();
                _invalidDepartmentIds.Clear();
                _movingRoomIds.Clear();
                ClearPendingSelection_NoLock();
                ClearRedesign_NoLock();
                int rejectedRecords = loaded.Departments.Count(record =>
                    record == null || !IsValidRoomId(record.RoomId));
                var recordsWithIds = loaded.Departments
                    .Where(record => record != null && IsValidRoomId(record.RoomId))
                    .GroupBy(record => record.RoomId)
                    .ToDictionary(group => group.Key, group => group.ToList());

                foreach (KeyValuePair<int, List<AIResearchDepartmentRecord>> entry in recordsWithIds)
                {
                    List<AIResearchDepartmentRecord> records = entry.Value;
                    if (records.Count != 1)
                    {
                        rejectedRecords++;
                        _invalidDepartmentIds[entry.Key] = "Conflicting duplicate department identity records.";
                        continue;
                    }

                    AIResearchDepartmentRecord record = records[0];
                    if (record.PhysicalRoomType != ResearchRoomPhysicalType ||
                        !string.Equals(record.Kind, DepartmentKind, StringComparison.Ordinal) ||
                        record.SchemaVersion != CurrentDataVersion)
                    {
                        rejectedRecords++;
                        _invalidDepartmentIds[record.RoomId] = "Malformed department identity record.";
                        continue;
                    }

                    _departments.Add(record.RoomId, CreateRecord(record.RoomId));
                }

                if (loaded.InvalidDepartmentIds != null)
                {
                    foreach (KeyValuePair<int, string> invalid in loaded.InvalidDepartmentIds)
                    {
                        if (!IsValidRoomId(invalid.Key))
                            continue;
                        _departments.Remove(invalid.Key);
                        _invalidDepartmentIds[invalid.Key] =
                            string.IsNullOrWhiteSpace(invalid.Value)
                                ? "Invalid department identity was previously quarantined."
                                : invalid.Value;
                    }
                }

                if (rejectedRecords > 0)
                    Plugin.Log?.LogWarning($"[AIResearchDepartments] Ignored {rejectedRecords} invalid or duplicate department record(s) from sidecar data.");
            }
        }

        public void ResetState()
        {
            lock (_lock)
            {
                _departments.Clear();
                _invalidDepartmentIds.Clear();
                _movingRoomIds.Clear();
                ClearPendingSelection_NoLock();
                ClearRedesign_NoLock();
            }
        }

        private static bool IsValidRoomId(int roomId)
        {
            return roomId != InvalidRoomId;
        }

        private static AIResearchDepartmentRecord CreateRecord(int roomId)
        {
            return new AIResearchDepartmentRecord(
                roomId,
                ResearchRoomPhysicalType,
                DepartmentKind,
                CurrentDataVersion);
        }

        private void ClearPendingSelection_NoLock()
        {
            _pendingAISelection = false;
            _vanillaSelectionVerified = false;
            _constructionInProgress = false;
            _roomIdsAtConstruction = null;
        }

        private void ClearRedesign_NoLock()
        {
            _redesignRoomId = InvalidRoomId;
            _roomIdsAtRedesign = null;
        }

        private void NotifyIdentityInvalidated(int roomId)
        {
            try
            {
                DepartmentIdentityInvalidated?.Invoke(roomId);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchDepartments] Identity invalidation listener failed for room {roomId}: {ex}");
            }
        }
    }
}
