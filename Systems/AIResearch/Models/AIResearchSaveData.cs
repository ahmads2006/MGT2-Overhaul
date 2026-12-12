using System.Collections.Generic;
using MGT2_OverhaulMod.Core.Persistence;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.AIResearch.Models
{
    public sealed class AIResearchSaveData : IModSaveData
    {
        public string SaveKey => "AIResearch";

        public int Version { get; set; } = 2;
        public HashSet<string> CompletedNodeIds { get; set; } = new HashSet<string>();
        public List<ResearchNodeProgressData> NodeProgressRecords { get; set; } =
            new List<ResearchNodeProgressData>();
        public int CurrentWeek { get; set; }
        public bool HasCurrentDate { get; set; }
        public int CurrentYear { get; set; }
        public int CurrentMonth { get; set; }
        public string LastProcessedWeekKey { get; set; }

        // Version 1 compatibility fields. They are read only for migration and are not written.
        public string ActiveResearchId { get; set; }
        public decimal ActiveWorkCompleted { get; set; }
        public int ActiveWeeksElapsed { get; set; }

        public JToken SaveData()
        {
            return JObject.FromObject(new
            {
                Version,
                CompletedNodeIds,
                NodeProgressRecords,
                CurrentWeek,
                HasCurrentDate,
                CurrentYear,
                CurrentMonth,
                LastProcessedWeekKey
            });
        }

        public void LoadData(JToken data)
        {
            if (data == null)
            {
                ResetState();
                return;
            }

            var loaded = data.ToObject<AIResearchSaveData>();
            if (loaded == null)
            {
                ResetState();
                return;
            }

            Version = loaded.Version;
            CompletedNodeIds = loaded.CompletedNodeIds ?? new HashSet<string>();
            NodeProgressRecords = loaded.NodeProgressRecords ?? new List<ResearchNodeProgressData>();
            CurrentWeek = loaded.CurrentWeek;
            ActiveResearchId = loaded.ActiveResearchId;
            ActiveWorkCompleted = loaded.ActiveWorkCompleted;
            ActiveWeeksElapsed = loaded.ActiveWeeksElapsed;
            HasCurrentDate = loaded.HasCurrentDate;
            CurrentYear = loaded.CurrentYear;
            CurrentMonth = loaded.CurrentMonth;
            LastProcessedWeekKey = loaded.LastProcessedWeekKey;
        }

        public void ResetState()
        {
            Version = 2;
            CompletedNodeIds = new HashSet<string>();
            NodeProgressRecords = new List<ResearchNodeProgressData>();
            CurrentWeek = 0;
            ActiveResearchId = null;
            ActiveWorkCompleted = 0m;
            ActiveWeeksElapsed = 0;
            HasCurrentDate = false;
            CurrentYear = 0;
            CurrentMonth = 0;
            LastProcessedWeekKey = null;
        }

        public static AIResearchSaveData CreateDefault()
        {
            return new AIResearchSaveData();
        }
    }
}
