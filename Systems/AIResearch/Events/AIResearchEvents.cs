using MGT2_OverhaulMod.Systems.AIResearch.Models;

namespace MGT2_OverhaulMod.Systems.AIResearch.Events
{
    public sealed class AIResearchStartedEvent
    {
        public string NodeId { get; }
        public ResearchDate? CurrentDate { get; }
        public int DepartmentId { get; }

        public AIResearchStartedEvent(string nodeId, ResearchDate? currentDate, int departmentId = -1)
        {
            NodeId = nodeId;
            CurrentDate = currentDate;
            DepartmentId = departmentId;
        }
    }

    public sealed class AIResearchProgressChangedEvent
    {
        public string NodeId { get; }
        public int DepartmentId { get; }
        public decimal PreviousWork { get; }
        public decimal WorkCompleted { get; }
        public decimal WorkRequired { get; }

        public AIResearchProgressChangedEvent(
            string nodeId,
            int departmentId,
            decimal previousWork,
            decimal workCompleted,
            decimal workRequired)
        {
            NodeId = nodeId;
            DepartmentId = departmentId;
            PreviousWork = previousWork;
            WorkCompleted = workCompleted;
            WorkRequired = workRequired;
        }
    }

    public sealed class AIResearchAvailabilityChangedEvent
    {
        public string NodeId { get; }
        public ResearchNodeStatus PreviousStatus { get; }
        public ResearchNodeStatus CurrentStatus { get; }

        public AIResearchAvailabilityChangedEvent(
            string nodeId,
            ResearchNodeStatus previousStatus,
            ResearchNodeStatus currentStatus)
        {
            NodeId = nodeId;
            PreviousStatus = previousStatus;
            CurrentStatus = currentStatus;
        }
    }

    public sealed class AIResearchCompletedEvent
    {
        public string NodeId { get; }
        public ResearchDate? CompletionDate { get; }
        public int DepartmentId { get; }

        public AIResearchCompletedEvent(string nodeId, ResearchDate? completionDate, int departmentId = -1)
        {
            NodeId = nodeId;
            CompletionDate = completionDate;
            DepartmentId = departmentId;
        }
    }
}
