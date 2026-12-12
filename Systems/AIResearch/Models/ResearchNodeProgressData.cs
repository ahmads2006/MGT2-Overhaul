namespace MGT2_OverhaulMod.Systems.AIResearch.Models
{
    public sealed class ResearchNodeProgressData
    {
        public string NodeId { get; set; }
        public decimal WorkCompleted { get; set; }
        public int WeeksElapsed { get; set; }
        public bool HasStarted { get; set; }
        public int StartedYear { get; set; }
        public int StartedMonth { get; set; }
        public int StartedWeek { get; set; }
    }
}
