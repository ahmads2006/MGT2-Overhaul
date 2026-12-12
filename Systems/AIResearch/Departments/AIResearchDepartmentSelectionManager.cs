using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.AIResearch.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.AIResearch.Departments
{
    public sealed class AIResearchDepartmentSelectionManager : IModSystem, IModSaveData
    {
        private const int CurrentDataVersion = 1;
        private readonly object _lock = new object();
        private readonly Dictionary<int, string> _selectedNodeIds = new Dictionary<int, string>();
        private readonly AIResearchDepartmentManager _departments;
        private readonly IAIResearchService _research;

        public AIResearchDepartmentSelectionManager(
            AIResearchDepartmentManager departments,
            IAIResearchService research)
        {
            _departments = departments ?? throw new ArgumentNullException(nameof(departments));
            _research = research ?? throw new ArgumentNullException(nameof(research));
            _departments.DepartmentIdentityInvalidated += OnDepartmentIdentityInvalidated;
        }

        public string Id => "AIResearch.DepartmentSelections";
        public string Name => "AI Research Department Selections";
        public int Priority => 7;
        public string SaveKey => "AIResearchDepartmentSelections";

        public void Initialize()
        {
        }

        public void OnNewGame()
        {
            ResetState();
        }

        public void OnSaveLoaded()
        {
            HashSet<int> validRoomIds = new HashSet<int>(
                _departments.GetDepartments().Select(department => department.RoomId));

            lock (_lock)
            {
                foreach (int roomId in _selectedNodeIds.Keys.ToArray())
                {
                    if (!validRoomIds.Contains(roomId))
                        _selectedNodeIds.Remove(roomId);
                }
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
            _departments.DepartmentIdentityInvalidated -= OnDepartmentIdentityInvalidated;
            lock (_lock)
                _selectedNodeIds.Clear();
        }

        public string GetSelectedNodeId(int roomId)
        {
            lock (_lock)
                return _selectedNodeIds.TryGetValue(roomId, out string nodeId) ? nodeId : null;
        }

        public AIResearchOperationResult SelectProject(int roomId, string nodeId, int livePhysicalRoomType)
        {
            DepartmentIdentityResolution resolution = _departments.ResolveIdentity(
                roomId,
                livePhysicalRoomType,
                out _,
                out string identityReason);
            if (resolution != DepartmentIdentityResolution.Valid)
            {
                return AIResearchOperationResult.Failure(
                    AIResearchOperationStatus.NodeNotAvailable,
                    resolution == DepartmentIdentityResolution.Invalid
                        ? identityReason ?? "The AI Research Department identity is invalid."
                        : "The room is not a registered AI Research Department.");
            }

            ResearchNodeState state = _research.GetNodeState(nodeId);
            if (state == null)
            {
                return AIResearchOperationResult.Failure(
                    AIResearchOperationStatus.UnknownNode,
                    $"Unknown AI research node '{nodeId}'.");
            }

            lock (_lock)
            {
                if (_selectedNodeIds.TryGetValue(roomId, out string current) &&
                    string.Equals(current, nodeId, StringComparison.Ordinal))
                {
                    return AIResearchOperationResult.Success("This project is already selected for the department.");
                }

                if (state.Status != ResearchNodeStatus.Available &&
                    state.Status != ResearchNodeStatus.Active)
                {
                    AIResearchOperationStatus status = state.Status == ResearchNodeStatus.Completed
                        ? AIResearchOperationStatus.AlreadyCompleted
                        : AIResearchOperationStatus.NodeNotAvailable;
                    return AIResearchOperationResult.Failure(
                        status,
                        state.LockReason ?? $"AI research node '{nodeId}' is not currently available.");
                }

                _selectedNodeIds[roomId] = nodeId;
            }

            return AIResearchOperationResult.Success("Selected AI research project for this department.");
        }

        public JToken SaveData()
        {
            lock (_lock)
            {
                var data = new AIResearchDepartmentSelectionSaveData
                {
                    Version = CurrentDataVersion,
                    SelectedNodeIds = new Dictionary<int, string>(_selectedNodeIds)
                };
                return JToken.Parse(JsonConvert.SerializeObject(data));
            }
        }

        public void LoadData(JToken token)
        {
            if (token == null)
            {
                OnNewGame();
                return;
            }

            AIResearchDepartmentSelectionSaveData loaded;
            try
            {
                loaded = token.ToObject<AIResearchDepartmentSelectionSaveData>();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchSelections] Invalid sidecar data; clearing department selections: {ex}");
                OnNewGame();
                return;
            }

            if (loaded == null || loaded.Version != CurrentDataVersion || loaded.SelectedNodeIds == null)
            {
                Plugin.Log?.LogWarning("[AIResearchSelections] Unsupported or invalid sidecar data; clearing department selections.");
                OnNewGame();
                return;
            }

            var validated = new Dictionary<int, string>();
            foreach (KeyValuePair<int, string> entry in loaded.SelectedNodeIds)
            {
                if (entry.Key < 0 ||
                    string.IsNullOrWhiteSpace(entry.Value) ||
                    !_research.Definitions.Any(definition =>
                        string.Equals(definition.Id, entry.Value, StringComparison.Ordinal)))
                {
                    Plugin.Log?.LogWarning($"[AIResearchSelections] Ignored invalid selection for room {entry.Key}.");
                    continue;
                }
                validated[entry.Key] = entry.Value;
            }

            lock (_lock)
            {
                _selectedNodeIds.Clear();
                foreach (KeyValuePair<int, string> entry in validated)
                    _selectedNodeIds.Add(entry.Key, entry.Value);
            }
        }

        public void ResetState()
        {
            lock (_lock)
                _selectedNodeIds.Clear();
        }

        private void OnDepartmentIdentityInvalidated(int roomId)
        {
            lock (_lock)
                _selectedNodeIds.Remove(roomId);
        }
    }

    internal sealed class AIResearchDepartmentSelectionSaveData
    {
        public int Version { get; set; }
        public Dictionary<int, string> SelectedNodeIds { get; set; } =
            new Dictionary<int, string>();
    }
}
