using System;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTrainingProject
    {
        public string ProjectId { get; }
        public string TargetModelId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string Kind { get; }
        public int? SourceVersionNumber { get; }
        public AIModelTrainingProjectState State { get; }
        public ModelEvaluationResult Evaluation { get; }
        public decimal TrainingWorkCompleted { get; }
        public int CompletedTrainingWeeks { get; }

        private AIModelTrainingProject(
            string projectId,
            string targetModelId,
            string campaignId,
            string ownerCompanyId,
            string kind,
            int? sourceVersionNumber,
            AIModelTrainingProjectState state,
            ModelEvaluationResult evaluation,
            decimal trainingWorkCompleted,
            int completedTrainingWeeks)
        {
            AIModel.RequireIdentifier(projectId, nameof(projectId));
            AIModel.RequireIdentifier(targetModelId, nameof(targetModelId));
            CampaignId = campaignId;
            OwnerCompanyId = ownerCompanyId;
            if (!AIModelTrainingProjectKind.IsKnown(kind))
                throw new ArgumentException($"Unknown training project kind '{kind}'.", nameof(kind));

            ProjectId = projectId;
            TargetModelId = targetModelId;
            Kind = kind;
            SourceVersionNumber = sourceVersionNumber;
            State = state;
            Evaluation = evaluation;
            if (trainingWorkCompleted < 0m)
                throw new ArgumentOutOfRangeException(nameof(trainingWorkCompleted));
            if (completedTrainingWeeks < 0)
                throw new ArgumentOutOfRangeException(nameof(completedTrainingWeeks));
            TrainingWorkCompleted = trainingWorkCompleted;
            CompletedTrainingWeeks = completedTrainingWeeks;
        }

        public static AIModelTrainingProject CreateInitialDevelopment(
            string projectId,
            AIModel targetModel)
        {
            if (targetModel == null)
                throw new ArgumentNullException(nameof(targetModel));
            if (targetModel.CurrentVersionNumber != 0)
                throw new ArgumentException(
                    "Initial development requires a model with no released versions.",
                    nameof(targetModel));

            return new AIModelTrainingProject(
                projectId,
                targetModel.ModelId,
                targetModel.CampaignId,
                targetModel.OwnerCompanyId,
                AIModelTrainingProjectKind.InitialDevelopment,
                null,
                AIModelTrainingProjectState.Created,
                null,
                0m,
                0);
        }

        public static AIModelTrainingProject CreateImprovement(
            string projectId,
            AIModel targetModel,
            int sourceVersionNumber)
        {
            if (targetModel == null)
                throw new ArgumentNullException(nameof(targetModel));
            if (sourceVersionNumber <= 0 ||
                sourceVersionNumber != targetModel.CurrentVersionNumber ||
                !targetModel.Versions.Any(version => version.VersionNumber == sourceVersionNumber))
            {
                throw new ArgumentException(
                    "Improvement project must reference the current released version of its target model.",
                    nameof(sourceVersionNumber));
            }

            return new AIModelTrainingProject(
                projectId,
                targetModel.ModelId,
                targetModel.CampaignId,
                targetModel.OwnerCompanyId,
                AIModelTrainingProjectKind.Improvement,
                sourceVersionNumber,
                AIModelTrainingProjectState.Created,
                null,
                0m,
                0);
        }

        public AIModelProjectTransitionResult TryTransitionTo(
            AIModelTrainingProjectState targetState,
            ModelEvaluationResult evaluation = null)
        {
            if (!IsPermittedTransition(State, targetState))
            {
                return AIModelProjectTransitionResult.Failure(
                    AIModelProjectTransitionStatus.InvalidTransition,
                    this,
                    $"Transition from {State} to {targetState} is not permitted.");
            }

            bool isEvaluationTransition =
                targetState == AIModelTrainingProjectState.EvaluatedPassed ||
                targetState == AIModelTrainingProjectState.EvaluationFailed;
            if (isEvaluationTransition)
            {
                bool expectedPass = targetState == AIModelTrainingProjectState.EvaluatedPassed;
                if (evaluation == null ||
                    !evaluation.HasEvaluationDate ||
                    evaluation.Passed != expectedPass ||
                    !string.Equals(evaluation.ModelId, TargetModelId, StringComparison.Ordinal) ||
                    !string.Equals(evaluation.ProjectId, ProjectId, StringComparison.Ordinal) ||
                    (evaluation.SpecializationId != null &&
                     (!string.Equals(evaluation.CampaignId, CampaignId, StringComparison.Ordinal) ||
                      !string.Equals(evaluation.OwnerCompanyId, OwnerCompanyId, StringComparison.Ordinal) ||
                      evaluation.SourceVersionNumber != SourceVersionNumber)))
                {
                    return AIModelProjectTransitionResult.Failure(
                        AIModelProjectTransitionStatus.InvalidEvaluation,
                        this,
                        "Evaluation must match this project and model and its pass status must match the target state.");
                }
            }
            else if (evaluation != null)
            {
                return AIModelProjectTransitionResult.Failure(
                    AIModelProjectTransitionStatus.InvalidEvaluation,
                    this,
                    "An evaluation may only be attached when transitioning to an evaluated state.");
            }

            return AIModelProjectTransitionResult.Success(new AIModelTrainingProject(
                ProjectId,
                TargetModelId,
                CampaignId,
                OwnerCompanyId,
                Kind,
                SourceVersionNumber,
                targetState,
                isEvaluationTransition ? evaluation : Evaluation,
                TrainingWorkCompleted,
                CompletedTrainingWeeks));
        }

        internal AIModelTrainingProject WithTrainingProgress(
            decimal trainingWorkCompleted,
            int completedTrainingWeeks,
            decimal requiredWork,
            int minimumWeeks)
        {
            if (State != AIModelTrainingProjectState.Training)
                throw new InvalidOperationException("Only a training project can receive training progress.");
            if (trainingWorkCompleted < TrainingWorkCompleted ||
                trainingWorkCompleted < 0m ||
                trainingWorkCompleted > requiredWork)
                throw new ArgumentOutOfRangeException(nameof(trainingWorkCompleted));
            if (completedTrainingWeeks < CompletedTrainingWeeks ||
                completedTrainingWeeks < 0)
                throw new ArgumentOutOfRangeException(nameof(completedTrainingWeeks));
            if (requiredWork <= 0m || minimumWeeks <= 0)
                throw new ArgumentOutOfRangeException(nameof(requiredWork));

            var updated = new AIModelTrainingProject(
                ProjectId,
                TargetModelId,
                CampaignId,
                OwnerCompanyId,
                Kind,
                SourceVersionNumber,
                AIModelTrainingProjectState.Training,
                null,
                trainingWorkCompleted,
                completedTrainingWeeks);
            if (trainingWorkCompleted < requiredWork || completedTrainingWeeks < minimumWeeks)
                return updated;

            AIModelProjectTransitionResult completion =
                updated.TryTransitionTo(AIModelTrainingProjectState.TrainingCompleted);
            if (!completion.Succeeded)
                throw new InvalidOperationException(completion.Error);
            return completion.Project;
        }

        internal static AIModelTrainingProject Restore(
            string projectId,
            string targetModelId,
            string campaignId,
            string ownerCompanyId,
            string kind,
            int? sourceVersionNumber,
            AIModelTrainingProjectState state,
            ModelEvaluationResult evaluation,
            decimal trainingWorkCompleted = 0m,
            int completedTrainingWeeks = 0)
        {
            if (!Enum.IsDefined(typeof(AIModelTrainingProjectState), state))
                throw new ArgumentOutOfRangeException(nameof(state));
            if (state == AIModelTrainingProjectState.EvaluatedPassed &&
                (evaluation == null || !evaluation.Passed))
                throw new ArgumentException("Passed project state requires a passing evaluation.", nameof(evaluation));
            if (state == AIModelTrainingProjectState.EvaluationFailed &&
                (evaluation == null || evaluation.Passed))
                throw new ArgumentException("Failed project state requires a failed evaluation.", nameof(evaluation));
            if (state == AIModelTrainingProjectState.Released &&
                (evaluation == null || !evaluation.Passed))
                throw new ArgumentException("Released project state requires a passing evaluation.", nameof(evaluation));
            if ((state == AIModelTrainingProjectState.Created ||
                 state == AIModelTrainingProjectState.Prepared ||
                 state == AIModelTrainingProjectState.Training ||
                 state == AIModelTrainingProjectState.TrainingCompleted ||
                 state == AIModelTrainingProjectState.Cancelled) &&
                evaluation != null)
                throw new ArgumentException("This project state cannot contain an evaluation.", nameof(evaluation));
            if (kind == AIModelTrainingProjectKind.InitialDevelopment &&
                sourceVersionNumber.HasValue)
                throw new ArgumentException("Initial projects cannot have a source version.", nameof(sourceVersionNumber));
            if (kind == AIModelTrainingProjectKind.Improvement &&
                (!sourceVersionNumber.HasValue || sourceVersionNumber.Value <= 0))
                throw new ArgumentException("Improvement projects require a positive source version.", nameof(sourceVersionNumber));

            return new AIModelTrainingProject(
                projectId,
                targetModelId,
                campaignId,
                ownerCompanyId,
                kind,
                sourceVersionNumber,
                state,
                evaluation,
                trainingWorkCompleted,
                completedTrainingWeeks);
        }

        private static bool IsPermittedTransition(
            AIModelTrainingProjectState current,
            AIModelTrainingProjectState target)
        {
            switch (current)
            {
                case AIModelTrainingProjectState.Created:
                    return target == AIModelTrainingProjectState.Prepared ||
                        target == AIModelTrainingProjectState.Cancelled;
                case AIModelTrainingProjectState.Prepared:
                    return target == AIModelTrainingProjectState.Training ||
                        target == AIModelTrainingProjectState.Cancelled;
                case AIModelTrainingProjectState.Training:
                    return target == AIModelTrainingProjectState.TrainingCompleted ||
                        target == AIModelTrainingProjectState.Cancelled;
                case AIModelTrainingProjectState.TrainingCompleted:
                    return target == AIModelTrainingProjectState.EvaluatedPassed ||
                        target == AIModelTrainingProjectState.EvaluationFailed;
                case AIModelTrainingProjectState.EvaluatedPassed:
                    return target == AIModelTrainingProjectState.Released;
                default:
                    return false;
            }
        }
    }
}
