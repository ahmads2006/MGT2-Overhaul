namespace MGT2_OverhaulMod.Systems.AIResearch.Models
{
    public sealed class ResearchNodeState
    {
        public ResearchNodeDefinition Definition { get; }
        public ResearchNodeStatus Status { get; }
        public decimal WorkCompleted { get; }
        public decimal WorkRequired { get; }
        public int WeeksElapsed { get; }
        public int WeeksRequired { get; }
        public string LockReason { get; }

        public ResearchNodeState(
            ResearchNodeDefinition definition,
            ResearchNodeStatus status,
            decimal workCompleted,
            decimal workRequired,
            int weeksElapsed,
            int weeksRequired,
            string lockReason)
        {
            Definition = definition;
            Status = status;
            WorkCompleted = workCompleted;
            WorkRequired = workRequired;
            WeeksElapsed = weeksElapsed;
            WeeksRequired = weeksRequired;
            LockReason = lockReason;
        }
    }
}
