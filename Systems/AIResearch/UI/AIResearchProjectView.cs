using MGT2_OverhaulMod.Systems.AIResearch.Models;

namespace MGT2_OverhaulMod.Systems.AIResearch.UI
{
    public sealed class AIResearchProjectView
    {
        public ResearchNodeState State { get; }
        public bool IsSelectedForDepartment { get; }
        public bool CanSelect { get; }

        public AIResearchProjectView(ResearchNodeState state, bool isSelectedForDepartment)
        {
            State = state;
            IsSelectedForDepartment = isSelectedForDepartment;
            CanSelect = state != null &&
                (state.Status == ResearchNodeStatus.Available ||
                 state.Status == ResearchNodeStatus.Active);
        }
    }
}
