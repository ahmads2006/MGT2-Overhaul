using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.AIResearch.Events;
using MGT2_OverhaulMod.Systems.AIResearch.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.AIResearch
{
    public sealed class AIResearchManager : IModSystem, IModSaveData, IAIResearchService
    {
        private const int CurrentDataVersion = 2;

        private readonly object _lock = new object();
        private readonly object _progressLogLock = new object();
        private readonly AIResearchCatalog _catalog;
        private readonly IVanillaResearchPrerequisiteAdapter _vanillaAdapter;
        private readonly EventBus _events;
        private readonly AIResearchSaveData _data = AIResearchSaveData.CreateDefault();
        private readonly Dictionary<string, ResearchNodeProgressData> _progress =
            new Dictionary<string, ResearchNodeProgressData>(StringComparer.Ordinal);
        private readonly HashSet<string> _loggedProgressNodes = new HashSet<string>(StringComparer.Ordinal);
        private long _committedProgressCount;
        private bool _initialized;

        public AIResearchManager(
            AIResearchCatalog catalog = null,
            IVanillaResearchPrerequisiteAdapter vanillaAdapter = null,
            EventBus events = null)
        {
            _catalog = catalog ?? AIResearchCatalog.CreateDefault();
            _vanillaAdapter = vanillaAdapter ?? new VanillaResearchPrerequisiteAdapter();
            _events = events;
        }

        public string Id => "AIResearch.Manager";
        public string Name => "AI Research Manager";
        public int Priority => 5;
        public string SaveKey => "AIResearch";
        public IReadOnlyList<ResearchNodeDefinition> Definitions => _catalog.Definitions;
        public bool IsInitialized { get { lock (_lock) { return _initialized; } } }

        public void Initialize()
        {
            lock (_lock)
            {
                RefreshCurrentDate_NoLock();
                _initialized = true;
            }
        }

        public void OnNewGame()
        {
            ResetState();
            ResetProgressDiagnostics();
            lock (_lock)
                RefreshCurrentDate_NoLock();
        }

        public void OnSaveLoaded()
        {
            ResetProgressDiagnostics();
            lock (_lock)
                RefreshCurrentDate_NoLock();
        }

        public void OnDayPassed(int day, int month, int year)
        {
            if (year < 1 || month < 1 || month > 12 || day < 0)
                return;

            List<AIResearchCompletedEvent> completedEvents = new List<AIResearchCompletedEvent>();
            List<AIResearchAvailabilityChangedEvent> availabilityEvents;
            lock (_lock)
            {
                Dictionary<string, ResearchNodeStatus> priorStatuses = CaptureStatuses_NoLock();
                _data.HasCurrentDate = true;
                _data.CurrentYear = year;
                _data.CurrentMonth = month;

                string weekKey = $"{year}:{month}:{day}";
                if (string.Equals(_data.LastProcessedWeekKey, weekKey, StringComparison.Ordinal))
                    return;

                _data.LastProcessedWeekKey = weekKey;
                _data.CurrentWeek = day;
                foreach (ResearchNodeProgressData progress in _progress.Values)
                {
                    if (!progress.HasStarted || _data.CompletedNodeIds.Contains(progress.NodeId))
                        continue;

                    if (progress.WeeksElapsed < int.MaxValue)
                        progress.WeeksElapsed++;

                    if (_catalog.TryGetDefinition(progress.NodeId, out ResearchNodeDefinition definition) &&
                        TryCompleteNode_NoLock(definition))
                    {
                        completedEvents.Add(new AIResearchCompletedEvent(progress.NodeId, CurrentDate_NoLock()));
                    }
                }
                availabilityEvents = CreateStateChanges_NoLock(priorStatuses);
            }

            foreach (AIResearchCompletedEvent completedEvent in completedEvents)
                _events?.Publish(completedEvent);
            PublishStateChanges(availabilityEvents);
        }

        public void OnMonthPassed(int month, int year)
        {
            if (year < 1 || month < 1 || month > 12)
                return;

            List<AIResearchAvailabilityChangedEvent> availabilityEvents;
            lock (_lock)
            {
                Dictionary<string, ResearchNodeStatus> priorStatuses = CaptureStatuses_NoLock();
                _data.HasCurrentDate = true;
                _data.CurrentYear = year;
                _data.CurrentMonth = month;
                availabilityEvents = CreateStateChanges_NoLock(priorStatuses);
            }
            PublishStateChanges(availabilityEvents);
        }

        public void OnSave()
        {
        }

        public void OnShutdown()
        {
            lock (_lock)
                _initialized = false;
        }

        public IReadOnlyList<ResearchNodeState> GetNodeStates()
        {
            lock (_lock)
                return _catalog.Definitions.Select(GetNodeState_NoLock).ToArray();
        }

        public ResearchNodeState GetNodeState(string nodeId)
        {
            if (!_catalog.TryGetDefinition(nodeId, out ResearchNodeDefinition definition))
                return null;

            lock (_lock)
                return GetNodeState_NoLock(definition);
        }

        public AIResearchOperationResult ApplyResearchWork(string nodeId, decimal workAmount, int departmentId)
        {
            if (workAmount <= 0m)
                return AIResearchOperationResult.Failure(
                    AIResearchOperationStatus.InvalidWorkAmount,
                    "Research work amount must be positive.");

            if (!_catalog.TryGetDefinition(nodeId, out ResearchNodeDefinition definition))
                return AIResearchOperationResult.Failure(
                    AIResearchOperationStatus.UnknownNode,
                    $"Unknown AI research node '{nodeId}'.");

            List<AIResearchAvailabilityChangedEvent> availabilityEvents;
            AIResearchStartedEvent startedEvent = null;
            AIResearchProgressChangedEvent progressEvent = null;
            AIResearchCompletedEvent completedEvent = null;
            lock (_lock)
            {
                if (_data.CompletedNodeIds.Contains(nodeId))
                    return AIResearchOperationResult.Failure(
                        AIResearchOperationStatus.AlreadyCompleted,
                        $"AI research node '{nodeId}' is already completed.");

                ResearchNodeState state = GetNodeState_NoLock(definition);
                if (state.Status != ResearchNodeStatus.Available &&
                    state.Status != ResearchNodeStatus.Active)
                {
                    return AIResearchOperationResult.Failure(
                        AIResearchOperationStatus.NodeNotAvailable,
                        state.LockReason ?? $"AI research node '{nodeId}' is not currently available.");
                }

                _progress.TryGetValue(nodeId, out ResearchNodeProgressData progress);
                if (progress != null && progress.WorkCompleted >= definition.WorkCost)
                {
                    return AIResearchOperationResult.Failure(
                        AIResearchOperationStatus.NodeNotAvailable,
                        $"AI research node '{nodeId}' has met its work requirement and is awaiting its minimum duration.");
                }

                Dictionary<string, ResearchNodeStatus> priorStatuses = CaptureStatuses_NoLock();
                if (progress == null)
                {
                    ResearchDate? startDate = CurrentDate_NoLock();
                    progress = new ResearchNodeProgressData
                    {
                        NodeId = nodeId,
                        HasStarted = true,
                        StartedYear = startDate.HasValue ? startDate.Value.Year : 0,
                        StartedMonth = startDate.HasValue ? startDate.Value.Month : 0,
                        StartedWeek = _data.CurrentWeek
                    };
                    _progress.Add(nodeId, progress);
                    startedEvent = new AIResearchStartedEvent(nodeId, startDate, departmentId);
                }

                decimal previousWork = progress.WorkCompleted;
                decimal acceptedWork = Math.Min(workAmount, Math.Max(0m, definition.WorkCost - previousWork));
                if (acceptedWork <= 0m)
                    return AIResearchOperationResult.Failure(
                        AIResearchOperationStatus.NodeNotAvailable,
                        $"AI research node '{nodeId}' has no remaining work capacity.");

                progress.WorkCompleted += acceptedWork;
                progressEvent = new AIResearchProgressChangedEvent(
                    nodeId,
                    departmentId,
                    previousWork,
                    progress.WorkCompleted,
                    definition.WorkCost);

                if (TryCompleteNode_NoLock(definition))
                    completedEvent = new AIResearchCompletedEvent(nodeId, CurrentDate_NoLock(), departmentId);
                availabilityEvents = CreateStateChanges_NoLock(priorStatuses);
            }

            if (startedEvent != null)
                _events?.Publish(startedEvent);
            _events?.Publish(progressEvent);
            if (completedEvent != null)
                _events?.Publish(completedEvent);
            PublishStateChanges(availabilityEvents);
            LogCommittedProgress(progressEvent, completedEvent);

            return AIResearchOperationResult.Success(
                completedEvent == null
                    ? "Research work recorded."
                    : $"Completed AI research '{nodeId}'.");
        }

        public IReadOnlyCollection<string> GetCompletedUnlockEffectIds()
        {
            lock (_lock)
            {
                return _data.CompletedNodeIds
                    .Where(id => _catalog.TryGetDefinition(id, out _))
                    .Select(id =>
                    {
                        _catalog.TryGetDefinition(id, out ResearchNodeDefinition definition);
                        return definition;
                    })
                    .SelectMany(definition => definition.UnlockEffectIds)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToArray();
            }
        }

        public JToken SaveData()
        {
            lock (_lock)
            {
                var data = new AIResearchSaveData
                {
                    Version = CurrentDataVersion,
                    CompletedNodeIds = new HashSet<string>(_data.CompletedNodeIds, StringComparer.Ordinal),
                    NodeProgressRecords = _progress.Values
                        .OrderBy(progress => progress.NodeId, StringComparer.Ordinal)
                        .Select(CloneProgress)
                        .ToList(),
                    CurrentWeek = _data.CurrentWeek,
                    HasCurrentDate = _data.HasCurrentDate,
                    CurrentYear = _data.CurrentYear,
                    CurrentMonth = _data.CurrentMonth,
                    LastProcessedWeekKey = _data.LastProcessedWeekKey
                };
                return data.SaveData();
            }
        }

        public void LoadData(JToken token)
        {
            if (token == null)
            {
                ResetState();
                return;
            }

            AIResearchSaveData loaded;
            try
            {
                loaded = token.ToObject<AIResearchSaveData>();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearch] Invalid sidecar data; resetting research state: {ex.Message}");
                ResetState();
                return;
            }

            if (!IsValidSaveData(loaded))
            {
                Plugin.Log?.LogWarning("[AIResearch] Unsupported or invalid sidecar data; resetting research state.");
                ResetState();
                return;
            }

            var completed = new HashSet<string>(
                loaded.CompletedNodeIds.Where(id => !string.IsNullOrWhiteSpace(id) &&
                    _catalog.TryGetDefinition(id, out _)),
                StringComparer.Ordinal);
            foreach (string unknownId in loaded.CompletedNodeIds.Where(id =>
                         string.IsNullOrWhiteSpace(id) || !_catalog.TryGetDefinition(id, out _)))
            {
                Plugin.Log?.LogWarning($"[AIResearch] Ignored unknown completed node '{unknownId}'.");
            }

            var restoredProgress = loaded.Version == 1
                ? MigrateVersionOneProgress(loaded, completed)
                : LoadVersionTwoProgress(loaded, completed);

            lock (_lock)
            {
                _data.Version = CurrentDataVersion;
                _data.CompletedNodeIds = completed;
                _data.CurrentWeek = Math.Max(0, loaded.CurrentWeek);
                _data.HasCurrentDate = loaded.HasCurrentDate;
                _data.CurrentYear = loaded.HasCurrentDate ? loaded.CurrentYear : 0;
                _data.CurrentMonth = loaded.HasCurrentDate ? loaded.CurrentMonth : 0;
                _data.LastProcessedWeekKey = loaded.LastProcessedWeekKey;
                _progress.Clear();
                foreach (KeyValuePair<string, ResearchNodeProgressData> entry in restoredProgress)
                    _progress.Add(entry.Key, entry.Value);
                RefreshCurrentDate_NoLock();
            }
        }

        public void ResetState()
        {
            lock (_lock)
            {
                _data.ResetState();
                _progress.Clear();
            }
        }

        private ResearchNodeState GetNodeState_NoLock(ResearchNodeDefinition definition)
        {
            if (_data.CompletedNodeIds.Contains(definition.Id))
            {
                _progress.TryGetValue(definition.Id, out ResearchNodeProgressData completedProgress);
                return new ResearchNodeState(
                    definition,
                    ResearchNodeStatus.Completed,
                    completedProgress?.WorkCompleted ?? definition.WorkCost,
                    definition.WorkCost,
                    completedProgress?.WeeksElapsed ?? definition.MinimumDurationWeeks,
                    definition.MinimumDurationWeeks,
                    null);
            }

            if (_progress.TryGetValue(definition.Id, out ResearchNodeProgressData progress) && progress.HasStarted)
            {
                return new ResearchNodeState(
                    definition,
                    ResearchNodeStatus.Active,
                    progress.WorkCompleted,
                    definition.WorkCost,
                    progress.WeeksElapsed,
                    definition.MinimumDurationWeeks,
                    null);
            }

            string reason = GetLockReason_NoLock(definition);
            return new ResearchNodeState(
                definition,
                reason == null ? ResearchNodeStatus.Available : ResearchNodeStatus.Locked,
                0m,
                definition.WorkCost,
                0,
                definition.MinimumDurationWeeks,
                reason);
        }

        private string GetLockReason_NoLock(ResearchNodeDefinition definition)
        {
            foreach (string prerequisiteId in definition.PrerequisiteIds)
            {
                if (!_data.CompletedNodeIds.Contains(prerequisiteId))
                    return $"Requires completed AI research '{prerequisiteId}'.";
            }

            foreach (int unlockId in definition.VanillaPrerequisiteUnlockIds)
            {
                VanillaUnlockStatus status = _vanillaAdapter.GetUnlockStatus(unlockId, out string reason);
                if (status != VanillaUnlockStatus.Unlocked)
                {
                    return status == VanillaUnlockStatus.Unknown
                        ? $"Vanilla prerequisite unlock #{unlockId} is unresolved: {reason}"
                        : $"Requires vanilla unlock #{unlockId}.";
                }
            }

            if (definition.AvailableFrom.HasValue)
            {
                ResearchDate requiredDate = definition.AvailableFrom.Value;
                if (!CurrentDate_NoLock().HasValue)
                    return $"Availability date {requiredDate} cannot be checked because the game date is unavailable.";
                if (CurrentDate_NoLock().Value < requiredDate)
                    return $"Available from {requiredDate}.";
            }

            return null;
        }

        private bool TryCompleteNode_NoLock(ResearchNodeDefinition definition)
        {
            if (_data.CompletedNodeIds.Contains(definition.Id) ||
                !_progress.TryGetValue(definition.Id, out ResearchNodeProgressData progress) ||
                progress.WorkCompleted < definition.WorkCost ||
                progress.WeeksElapsed < definition.MinimumDurationWeeks)
                return false;

            return _data.CompletedNodeIds.Add(definition.Id);
        }

        private Dictionary<string, ResearchNodeStatus> CaptureStatuses_NoLock()
        {
            return _catalog.Definitions.ToDictionary(
                definition => definition.Id,
                definition => GetNodeState_NoLock(definition).Status,
                StringComparer.Ordinal);
        }

        private List<AIResearchAvailabilityChangedEvent> CreateStateChanges_NoLock(
            Dictionary<string, ResearchNodeStatus> priorStatuses)
        {
            return _catalog.Definitions
                .Select(definition =>
                {
                    ResearchNodeStatus previous = priorStatuses[definition.Id];
                    ResearchNodeStatus current = GetNodeState_NoLock(definition).Status;
                    return previous == current
                        ? null
                        : new AIResearchAvailabilityChangedEvent(definition.Id, previous, current);
                })
                .Where(change => change != null)
                .ToList();
        }

        private void PublishStateChanges(IEnumerable<AIResearchAvailabilityChangedEvent> changes)
        {
            foreach (AIResearchAvailabilityChangedEvent change in changes)
                _events?.Publish(change);
        }

        private void LogCommittedProgress(
            AIResearchProgressChangedEvent progress,
            AIResearchCompletedEvent completed)
        {
            long committedCount;
            bool firstForNode;
            lock (_progressLogLock)
            {
                committedCount = ++_committedProgressCount;
                firstForNode = _loggedProgressNodes.Add(progress.NodeId);
            }

            if (firstForNode || committedCount % 100 == 0 || completed != null)
            {
                Plugin.Log?.LogInfo(
                    $"[AIResearch] Committed progress: node='{progress.NodeId}', department={progress.DepartmentId}, " +
                    $"work={progress.PreviousWork:0.##}->{progress.WorkCompleted:0.##}/{progress.WorkRequired:0.##}, " +
                    $"committedTotal={committedCount}.");
            }

            if (completed != null)
            {
                Plugin.Log?.LogInfo(
                    $"[AIResearch] Research completed: node='{completed.NodeId}', department={completed.DepartmentId}, " +
                    $"completionDate={completed.CompletionDate?.ToString() ?? "<unknown>"}.");
            }
        }

        private void ResetProgressDiagnostics()
        {
            lock (_progressLogLock)
            {
                _loggedProgressNodes.Clear();
                _committedProgressCount = 0;
            }
        }

        private Dictionary<string, ResearchNodeProgressData> MigrateVersionOneProgress(
            AIResearchSaveData loaded,
            HashSet<string> completed)
        {
            var result = new Dictionary<string, ResearchNodeProgressData>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(loaded.ActiveResearchId))
                return result;

            if (!_catalog.TryGetDefinition(loaded.ActiveResearchId, out ResearchNodeDefinition definition) ||
                completed.Contains(loaded.ActiveResearchId))
            {
                Plugin.Log?.LogWarning(
                    $"[AIResearch] Could not migrate version 1 active node '{loaded.ActiveResearchId}' because it is unknown or already completed.");
                return result;
            }

            decimal work = Math.Min(Math.Max(0m, loaded.ActiveWorkCompleted), definition.WorkCost);
            result.Add(definition.Id, new ResearchNodeProgressData
            {
                NodeId = definition.Id,
                WorkCompleted = work,
                WeeksElapsed = Math.Max(0, loaded.ActiveWeeksElapsed),
                HasStarted = true,
                StartedYear = loaded.HasCurrentDate ? loaded.CurrentYear : 0,
                StartedMonth = loaded.HasCurrentDate ? loaded.CurrentMonth : 0,
                StartedWeek = Math.Max(0, loaded.CurrentWeek)
            });
            Plugin.Log?.LogInfo($"[AIResearch] Migrated version 1 active research '{definition.Id}' to per-node progress.");
            return result;
        }

        private Dictionary<string, ResearchNodeProgressData> LoadVersionTwoProgress(
            AIResearchSaveData loaded,
            HashSet<string> completed)
        {
            var result = new Dictionary<string, ResearchNodeProgressData>(StringComparer.Ordinal);
            List<ResearchNodeProgressData> records = loaded.NodeProgressRecords ??
                new List<ResearchNodeProgressData>();
            HashSet<string> duplicateIds = new HashSet<string>(
                records.Where(record => record != null && !string.IsNullOrWhiteSpace(record.NodeId))
                    .GroupBy(record => record.NodeId, StringComparer.Ordinal)
                    .Where(group => group.Count() > 1)
                    .Select(group => group.Key),
                StringComparer.Ordinal);

            foreach (string duplicateId in duplicateIds)
                Plugin.Log?.LogWarning($"[AIResearch] Ignored duplicate progress records for node '{duplicateId}'.");

            foreach (ResearchNodeProgressData record in records)
            {
                if (record == null || string.IsNullOrWhiteSpace(record.NodeId) ||
                    duplicateIds.Contains(record.NodeId))
                    continue;

                if (!_catalog.TryGetDefinition(record.NodeId, out ResearchNodeDefinition definition))
                {
                    Plugin.Log?.LogWarning($"[AIResearch] Ignored progress for unknown node '{record.NodeId}'.");
                    continue;
                }

                if (record.WorkCompleted < 0m || record.WeeksElapsed < 0 || !record.HasStarted)
                {
                    Plugin.Log?.LogWarning($"[AIResearch] Ignored invalid progress record for node '{record.NodeId}'.");
                    continue;
                }

                var restored = CloneProgress(record);
                restored.WorkCompleted = Math.Min(restored.WorkCompleted, definition.WorkCost);
                if (restored.StartedYear < 0 || restored.StartedMonth < 0 ||
                    restored.StartedMonth > 12 || restored.StartedWeek < 0)
                {
                    restored.StartedYear = 0;
                    restored.StartedMonth = 0;
                    restored.StartedWeek = 0;
                }

                if (completed.Contains(record.NodeId))
                    restored.WorkCompleted = definition.WorkCost;
                result.Add(record.NodeId, restored);
            }
            return result;
        }

        private void RefreshCurrentDate_NoLock()
        {
            if (_vanillaAdapter.TryGetCurrentDate(out ResearchDate date))
            {
                _data.HasCurrentDate = true;
                _data.CurrentYear = date.Year;
                _data.CurrentMonth = date.Month;
            }
        }

        private ResearchDate? CurrentDate_NoLock()
        {
            return _data.HasCurrentDate
                ? new ResearchDate(_data.CurrentYear, _data.CurrentMonth)
                : (ResearchDate?)null;
        }

        private static ResearchNodeProgressData CloneProgress(ResearchNodeProgressData progress)
        {
            return new ResearchNodeProgressData
            {
                NodeId = progress.NodeId,
                WorkCompleted = progress.WorkCompleted,
                WeeksElapsed = progress.WeeksElapsed,
                HasStarted = progress.HasStarted,
                StartedYear = progress.StartedYear,
                StartedMonth = progress.StartedMonth,
                StartedWeek = progress.StartedWeek
            };
        }

        private static bool IsValidSaveData(AIResearchSaveData loaded)
        {
            return loaded != null &&
                   (loaded.Version == 1 || loaded.Version == CurrentDataVersion) &&
                   loaded.CompletedNodeIds != null &&
                   loaded.ActiveWorkCompleted >= 0m &&
                   loaded.ActiveWeeksElapsed >= 0 &&
                   loaded.CurrentWeek >= 0 &&
                   (!loaded.HasCurrentDate ||
                    (loaded.CurrentYear >= 1 && loaded.CurrentMonth >= 1 && loaded.CurrentMonth <= 12)) &&
                   (loaded.ActiveResearchId == null || loaded.ActiveWorkCompleted >= 0m);
        }
    }
}
