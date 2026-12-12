using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.AIResearch.Departments
{
    internal sealed class AIResearchDepartmentSaveData
    {
        public int Version { get; set; }
        public List<AIResearchDepartmentRecord> Departments { get; set; } =
            new List<AIResearchDepartmentRecord>();
        public Dictionary<int, string> InvalidDepartmentIds { get; set; } =
            new Dictionary<int, string>();
    }
}
