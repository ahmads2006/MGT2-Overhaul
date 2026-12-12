using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public abstract class AIModelTaskDestination
    {
        public abstract AIModelTaskType TaskType { get; }
        public abstract string ProjectId { get; }
        public abstract string ModelId { get; }
        public abstract string SpecializationId { get; }
        public abstract int? SourceVersionNumber { get; }
        public abstract string SourceVersionId { get; }

        public abstract bool MatchesTaskIdentity(AIModelTaskIdentity taskIdentity);
    }

    public sealed class AIModelTrainingTaskDestination : AIModelTaskDestination
    {
        public override AIModelTaskType TaskType => AIModelTaskType.ModelTraining;
        public string TrainingProjectId => ProjectId;
        public override string ProjectId { get; }
        public override string ModelId { get; }
        public override string SpecializationId { get; }
        public override int? SourceVersionNumber { get; }
        public override string SourceVersionId { get; }

        public AIModelTrainingTaskDestination(
            string trainingProjectId,
            string modelId,
            string specializationId,
            int? sourceVersionNumber,
            string sourceVersionId)
        {
            AIModel.RequireIdentifier(trainingProjectId, nameof(trainingProjectId));
            AIModel.RequireIdentifier(modelId, nameof(modelId));
            AIModel.RequireIdentifier(specializationId, nameof(specializationId));
            if (sourceVersionNumber.HasValue && sourceVersionNumber.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(sourceVersionNumber));

            string expectedSourceVersionId = sourceVersionNumber.HasValue
                ? AIModelVersion.CreateVersionId(modelId, sourceVersionNumber.Value)
                : null;
            if (!string.Equals(sourceVersionId, expectedSourceVersionId, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Source-version identity does not match the model and version number.",
                    nameof(sourceVersionId));
            }

            ProjectId = trainingProjectId;
            ModelId = modelId;
            SpecializationId = specializationId;
            SourceVersionNumber = sourceVersionNumber;
            SourceVersionId = sourceVersionId;
        }

        public static AIModelTrainingTaskDestination FromTaskIdentity(AIModelTaskIdentity identity)
        {
            if (identity == null)
                throw new ArgumentNullException(nameof(identity));
            if (identity.Type != AIModelTaskType.ModelTraining)
                throw new ArgumentException("Task identity is not a model-training task.", nameof(identity));

            return new AIModelTrainingTaskDestination(
                identity.ProjectId,
                identity.ModelId,
                identity.SpecializationId,
                identity.SourceVersionNumber,
                identity.SourceVersionId);
        }

        public static AIModelTrainingTaskDestination FromTrainingProject(AIModelTrainingProject project, AIModel model)
        {
            if (project == null)
                throw new ArgumentNullException(nameof(project));
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            string sourceVersionId = project.SourceVersionNumber.HasValue
                ? AIModelVersion.CreateVersionId(model.ModelId, project.SourceVersionNumber.Value)
                : null;
            return new AIModelTrainingTaskDestination(
                project.ProjectId,
                model.ModelId,
                model.TypeId,
                project.SourceVersionNumber,
                sourceVersionId);
        }

        public override bool MatchesTaskIdentity(AIModelTaskIdentity taskIdentity)
        {
            if (taskIdentity == null || taskIdentity.Type != AIModelTaskType.ModelTraining)
                return false;

            return string.Equals(ProjectId, taskIdentity.ProjectId, StringComparison.Ordinal) &&
                   string.Equals(ModelId, taskIdentity.ModelId, StringComparison.Ordinal) &&
                   string.Equals(SpecializationId, taskIdentity.SpecializationId, StringComparison.Ordinal) &&
                   SourceVersionNumber == taskIdentity.SourceVersionNumber &&
                   string.Equals(SourceVersionId, taskIdentity.SourceVersionId, StringComparison.Ordinal) &&
                   taskIdentity.ObjectiveId == null;
        }
    }

    public sealed class AIModelTechnologyTaskDestination : AIModelTaskDestination
    {
        public override AIModelTaskType TaskType => AIModelTaskType.TechnologyDevelopment;
        public string TechnologyProjectId => ProjectId;
        public override string ProjectId { get; }
        public string ObjectiveId { get; }
        public string TechnologyId { get; }
        public override string ModelId { get; }
        public override string SpecializationId { get; }
        public override int? SourceVersionNumber { get; }
        public override string SourceVersionId { get; }

        public AIModelTechnologyTaskDestination(
            string technologyProjectId,
            string objectiveId,
            string technologyId,
            string modelId,
            string specializationId,
            int? sourceVersionNumber,
            string sourceVersionId)
        {
            AIModel.RequireIdentifier(technologyProjectId, nameof(technologyProjectId));
            AIModel.RequireIdentifier(objectiveId, nameof(objectiveId));
            AIModel.RequireIdentifier(technologyId, nameof(technologyId));
            AIModel.RequireIdentifier(modelId, nameof(modelId));
            AIModel.RequireIdentifier(specializationId, nameof(specializationId));
            if (sourceVersionNumber.HasValue && sourceVersionNumber.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(sourceVersionNumber));

            string expectedSourceVersionId = sourceVersionNumber.HasValue
                ? AIModelVersion.CreateVersionId(modelId, sourceVersionNumber.Value)
                : null;
            if (!string.Equals(sourceVersionId, expectedSourceVersionId, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Source-version identity does not match the model and version number.",
                    nameof(sourceVersionId));
            }

            ProjectId = technologyProjectId;
            ObjectiveId = objectiveId;
            TechnologyId = technologyId;
            ModelId = modelId;
            SpecializationId = specializationId;
            SourceVersionNumber = sourceVersionNumber;
            SourceVersionId = sourceVersionId;
        }

        public static AIModelTechnologyTaskDestination FromObjective(
            AIModelProjectTechnologyState state,
            AIModelTechnologyDevelopmentObjective objective)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (objective == null)
                throw new ArgumentNullException(nameof(objective));

            return new AIModelTechnologyTaskDestination(
                state.ProjectId,
                objective.ObjectiveId,
                objective.TechnologyId,
                state.ModelId,
                state.SpecializationId,
                state.SourceVersionNumber,
                state.SourceVersionId);
        }

        public static AIModelTechnologyTaskDestination FromTaskIdentity(
            AIModelTaskIdentity identity,
            string technologyId)
        {
            if (identity == null)
                throw new ArgumentNullException(nameof(identity));
            if (identity.Type != AIModelTaskType.TechnologyDevelopment)
                throw new ArgumentException("Task identity is not a technology-development task.", nameof(identity));

            return new AIModelTechnologyTaskDestination(
                identity.ProjectId,
                identity.ObjectiveId,
                technologyId,
                identity.ModelId,
                identity.SpecializationId,
                identity.SourceVersionNumber,
                identity.SourceVersionId);
        }

        public override bool MatchesTaskIdentity(AIModelTaskIdentity taskIdentity)
        {
            if (taskIdentity == null || taskIdentity.Type != AIModelTaskType.TechnologyDevelopment)
                return false;

            return string.Equals(ProjectId, taskIdentity.ProjectId, StringComparison.Ordinal) &&
                   string.Equals(ObjectiveId, taskIdentity.ObjectiveId, StringComparison.Ordinal) &&
                   string.Equals(ModelId, taskIdentity.ModelId, StringComparison.Ordinal) &&
                   string.Equals(SpecializationId, taskIdentity.SpecializationId, StringComparison.Ordinal) &&
                   SourceVersionNumber == taskIdentity.SourceVersionNumber &&
                   string.Equals(SourceVersionId, taskIdentity.SourceVersionId, StringComparison.Ordinal);
        }
    }
}

