using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelContributionSettlement
    {
        public Guid ContributionId { get; }
        public AIModelTaskType TaskType { get; }
        public decimal AcceptedWork { get; }
        public decimal PendingWork { get; }
        public decimal TrainingConsumedWork { get; }
        public decimal TechnologyCommittedWork { get; }
        public decimal ExplicitTerminalUnappliedWork { get; }
        public string TerminalUnappliedReason { get; }

        public bool IsFullySettled => PendingWork == 0m;

        public AIModelContributionSettlement(
            Guid contributionId,
            AIModelTaskType taskType,
            decimal acceptedWork,
            decimal pendingWork,
            decimal trainingConsumedWork,
            decimal technologyCommittedWork,
            decimal explicitTerminalUnappliedWork,
            string terminalUnappliedReason = null)
        {
            if (contributionId == Guid.Empty)
                throw new ArgumentException("Contribution ID must be nonempty.", nameof(contributionId));
            if (!Enum.IsDefined(typeof(AIModelTaskType), taskType))
                throw new ArgumentOutOfRangeException(nameof(taskType));

            if (acceptedWork <= 0m)
                throw new ArgumentOutOfRangeException(nameof(acceptedWork), "Accepted work must be positive.");
            if (pendingWork < 0m)
                throw new ArgumentOutOfRangeException(nameof(pendingWork), "Pending work cannot be negative.");
            if (trainingConsumedWork < 0m)
                throw new ArgumentOutOfRangeException(nameof(trainingConsumedWork), "Training consumed work cannot be negative.");
            if (technologyCommittedWork < 0m)
                throw new ArgumentOutOfRangeException(nameof(technologyCommittedWork), "Technology committed work cannot be negative.");
            if (explicitTerminalUnappliedWork < 0m)
                throw new ArgumentOutOfRangeException(nameof(explicitTerminalUnappliedWork), "Explicit terminal unapplied work cannot be negative.");

            if (taskType == AIModelTaskType.ModelTraining && technologyCommittedWork > 0m)
            {
                throw new InvalidOperationException(
                    "Training contributions cannot have technology committed work.");
            }
            if (taskType == AIModelTaskType.TechnologyDevelopment && trainingConsumedWork > 0m)
            {
                throw new InvalidOperationException(
                    "Technology contributions cannot have training consumed work.");
            }

            decimal totalSettledAndPending = checked(pendingWork + trainingConsumedWork + technologyCommittedWork + explicitTerminalUnappliedWork);
            if (totalSettledAndPending != acceptedWork)
            {
                throw new InvalidOperationException(
                    $"Local conservation violated for contribution {contributionId}: AcceptedWork ({acceptedWork}) != Pending ({pendingWork}) + TrainingConsumed ({trainingConsumedWork}) + TechnologyCommitted ({technologyCommittedWork}) + ExplicitTerminalUnapplied ({explicitTerminalUnappliedWork}).");
            }

            ContributionId = contributionId;
            TaskType = taskType;
            AcceptedWork = acceptedWork;
            PendingWork = pendingWork;
            TrainingConsumedWork = trainingConsumedWork;
            TechnologyCommittedWork = technologyCommittedWork;
            ExplicitTerminalUnappliedWork = explicitTerminalUnappliedWork;
            TerminalUnappliedReason = terminalUnappliedReason;
        }

        public static AIModelContributionSettlement CreateInitial(AIModelTaskContribution contribution)
        {
            if (contribution == null)
                throw new ArgumentNullException(nameof(contribution));
            if (contribution.IsLegacyUnbound)
                throw new InvalidOperationException("Cannot create a task settlement for a legacy unbound contribution.");

            return new AIModelContributionSettlement(
                contribution.ContributionId,
                contribution.TaskType,
                contribution.ContributionValue,
                contribution.ContributionValue,
                0m,
                0m,
                0m,
                null);
        }

        public AIModelContributionSettlement WithTrainingConsumed(decimal amount)
        {
            if (TaskType != AIModelTaskType.ModelTraining)
            {
                throw new InvalidOperationException(
                    "Training settlement cannot be recorded against TechnologyDevelopment contribution.");
            }
            if (amount <= 0m)
                throw new ArgumentOutOfRangeException(nameof(amount), "Settlement amount must be positive.");
            if (amount > PendingWork)
            {
                throw new InvalidOperationException(
                    $"Training settlement amount ({amount}) cannot exceed pending work ({PendingWork}).");
            }

            return new AIModelContributionSettlement(
                ContributionId,
                TaskType,
                AcceptedWork,
                PendingWork - amount,
                TrainingConsumedWork + amount,
                0m,
                ExplicitTerminalUnappliedWork,
                TerminalUnappliedReason);
        }

        public AIModelContributionSettlement WithTechnologyCommitted(decimal amount)
        {
            if (TaskType != AIModelTaskType.TechnologyDevelopment)
            {
                throw new InvalidOperationException(
                    "Technology settlement cannot be recorded against ModelTraining contribution.");
            }
            if (amount <= 0m)
                throw new ArgumentOutOfRangeException(nameof(amount), "Settlement amount must be positive.");
            if (amount > PendingWork)
            {
                throw new InvalidOperationException(
                    $"Technology commitment amount ({amount}) cannot exceed pending work ({PendingWork}).");
            }

            return new AIModelContributionSettlement(
                ContributionId,
                TaskType,
                AcceptedWork,
                PendingWork - amount,
                0m,
                TechnologyCommittedWork + amount,
                ExplicitTerminalUnappliedWork,
                TerminalUnappliedReason);
        }

        public AIModelContributionSettlement WithTerminalUnapplied(decimal amount, string reason = null)
        {
            if (amount <= 0m)
                throw new ArgumentOutOfRangeException(nameof(amount), "Terminal unapplied amount must be positive.");
            if (amount > PendingWork)
            {
                throw new InvalidOperationException(
                    $"Terminal unapplied amount ({amount}) cannot exceed pending work ({PendingWork}).");
            }

            return new AIModelContributionSettlement(
                ContributionId,
                TaskType,
                AcceptedWork,
                PendingWork - amount,
                TrainingConsumedWork,
                TechnologyCommittedWork,
                ExplicitTerminalUnappliedWork + amount,
                reason ?? TerminalUnappliedReason ?? "Task permanently ineligible");
        }
    }
}

