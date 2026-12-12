using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTrainingWeekStatus
    {
        Processed,
        AlreadyProcessed,
        StaleWeek,
        ContextUnavailable,
        InvalidInput,
        Failed
    }

    public sealed class AIModelTrainingProjectWeekResult
    {
        public string ProjectId { get; }
        public decimal RequiredCompute { get; }
        public decimal AllocatedCompute { get; }
        public decimal WorkProcessed { get; }
        public decimal TotalWorkCompleted { get; }
        public int CompletedTrainingWeeks { get; }
        public AIModelTrainingProjectState State { get; }

        internal AIModelTrainingProjectWeekResult(
            string projectId,
            decimal requiredCompute,
            decimal allocatedCompute,
            decimal workProcessed,
            decimal totalWorkCompleted,
            int completedTrainingWeeks,
            AIModelTrainingProjectState state)
        {
            ProjectId = projectId;
            RequiredCompute = requiredCompute;
            AllocatedCompute = allocatedCompute;
            WorkProcessed = workProcessed;
            TotalWorkCompleted = totalWorkCompleted;
            CompletedTrainingWeeks = completedTrainingWeeks;
            State = state;
        }
    }

    public sealed class AIModelTrainingWeekResult
    {
        public AIModelTrainingWeekStatus Status { get; }
        public AIModelTrainingWeekIdentity? WeekIdentity { get; }
        public decimal AvailableCompute { get; }
        public decimal ConsumedCompute { get; }
        public decimal WorkProcessed { get; }
        public IReadOnlyList<AIModelTrainingProjectWeekResult> Projects { get; }
        public string Error { get; }
        public bool Succeeded => Status == AIModelTrainingWeekStatus.Processed ||
            Status == AIModelTrainingWeekStatus.AlreadyProcessed;

        internal AIModelTrainingWeekResult(
            AIModelTrainingWeekStatus status,
            AIModelTrainingWeekIdentity? weekIdentity,
            decimal availableCompute,
            decimal consumedCompute,
            decimal workProcessed,
            IEnumerable<AIModelTrainingProjectWeekResult> projects,
            string error)
        {
            Status = status;
            WeekIdentity = weekIdentity;
            AvailableCompute = availableCompute;
            ConsumedCompute = consumedCompute;
            WorkProcessed = workProcessed;
            Projects = Array.AsReadOnly(
                (projects ?? Enumerable.Empty<AIModelTrainingProjectWeekResult>()).ToArray());
            Error = error;
        }

        internal static AIModelTrainingWeekResult Failure(
            AIModelTrainingWeekStatus status,
            string error,
            AIModelTrainingWeekIdentity? weekIdentity = null)
        {
            return new AIModelTrainingWeekResult(
                status,
                weekIdentity,
                0m,
                0m,
                0m,
                Array.Empty<AIModelTrainingProjectWeekResult>(),
                error);
        }
    }
}
