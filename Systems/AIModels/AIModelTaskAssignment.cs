using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTaskType
    {
        ModelTraining,
        TechnologyDevelopment
    }

    public enum AIModelTaskLifecycleState
    {
        Active,
        Paused,
        Completed,
        Invalidated
    }

    public enum AIModelTaskLifecycleReason
    {
        None,
        ExplicitlyPaused,
        ReplacedByPlayer,
        TargetCompleted,
        TargetInvalidated,
        DepartmentInvalidated,
        ProjectCancelled,
        SourceVersionStale,
        ObjectiveUnavailable
    }

    public enum AIModelTaskOperationStatus
    {
        Succeeded,
        AlreadyActive,
        AlreadyInState,
        NoActiveTask,
        TaskAssignedElsewhere,
        DepartmentNotFound,
        TaskNotFound,
        InvalidTarget,
        InvalidIdentity,
        InvalidTransition,
        StaleRevision,
        Conflict
    }

    public sealed class AIModelTaskIdentity
    {
        public string TaskId { get; }
        public AIModelTaskType Type { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string ProjectId { get; }
        public string ModelId { get; }
        public string SpecializationId { get; }
        public int? SourceVersionNumber { get; }
        public string SourceVersionId { get; }
        public string ObjectiveId { get; }

        private AIModelTaskIdentity(
            AIModelTaskType type,
            string campaignId,
            string ownerCompanyId,
            string projectId,
            string modelId,
            string specializationId,
            int? sourceVersionNumber,
            string sourceVersionId,
            string objectiveId)
        {
            if (!Enum.IsDefined(typeof(AIModelTaskType), type))
                throw new ArgumentOutOfRangeException(nameof(type));
            AIModel.RequireIdentifier(campaignId, nameof(campaignId));
            AIModel.RequireIdentifier(ownerCompanyId, nameof(ownerCompanyId));
            AIModel.RequireIdentifier(projectId, nameof(projectId));
            AIModel.RequireIdentifier(modelId, nameof(modelId));
            AIModel.RequireIdentifier(specializationId, nameof(specializationId));
            if (sourceVersionNumber.HasValue && sourceVersionNumber.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(sourceVersionNumber));
            if (type == AIModelTaskType.TechnologyDevelopment)
                AIModel.RequireIdentifier(objectiveId, nameof(objectiveId));
            else if (objectiveId != null)
                throw new ArgumentException(
                    "Model-training tasks cannot identify a technology objective.",
                    nameof(objectiveId));

            string expectedSourceVersionId = sourceVersionNumber.HasValue
                ? AIModelVersion.CreateVersionId(modelId, sourceVersionNumber.Value)
                : null;
            if (!string.Equals(
                    sourceVersionId,
                    expectedSourceVersionId,
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Source-version identity does not match the model and version number.",
                    nameof(sourceVersionId));
            }

            Type = type;
            CampaignId = campaignId;
            OwnerCompanyId = ownerCompanyId;
            ProjectId = projectId;
            ModelId = modelId;
            SpecializationId = specializationId;
            SourceVersionNumber = sourceVersionNumber;
            SourceVersionId = sourceVersionId;
            ObjectiveId = objectiveId;
            string targetId = type == AIModelTaskType.ModelTraining
                ? projectId
                : objectiveId;
            TaskId = (type == AIModelTaskType.ModelTraining
                ? "model-training:"
                : "technology-development:") + targetId;
        }

        internal static AIModelTaskIdentity ForModelTraining(
            AIModelTrainingProject project,
            AIModel model)
        {
            if (project == null)
                throw new ArgumentNullException(nameof(project));
            if (model == null)
                throw new ArgumentNullException(nameof(model));
            if (!string.Equals(project.TargetModelId, model.ModelId, StringComparison.Ordinal) ||
                !string.Equals(project.CampaignId, model.CampaignId, StringComparison.Ordinal) ||
                !string.Equals(project.OwnerCompanyId, model.OwnerCompanyId, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Training project and model identities do not match.");
            }

            string sourceVersionId = project.SourceVersionNumber.HasValue
                ? AIModelVersion.CreateVersionId(model.ModelId, project.SourceVersionNumber.Value)
                : null;
            return new AIModelTaskIdentity(
                AIModelTaskType.ModelTraining,
                project.CampaignId,
                project.OwnerCompanyId,
                project.ProjectId,
                model.ModelId,
                model.TypeId,
                project.SourceVersionNumber,
                sourceVersionId,
                null);
        }

        internal static AIModelTaskIdentity ForTechnologyDevelopment(
            AIModelProjectTechnologyState projectState,
            AIModelTechnologyDevelopmentObjective objective)
        {
            if (projectState == null)
                throw new ArgumentNullException(nameof(projectState));
            if (objective == null)
                throw new ArgumentNullException(nameof(objective));
            if (!string.Equals(
                    objective.ProjectId,
                    projectState.ProjectId,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    objective.ModelId,
                    projectState.ModelId,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    objective.CampaignId,
                    projectState.CampaignId,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    objective.OwnerCompanyId,
                    projectState.OwnerCompanyId,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    objective.SpecializationId,
                    projectState.SpecializationId,
                    StringComparison.Ordinal) ||
                objective.SourceVersionNumber != projectState.SourceVersionNumber ||
                !string.Equals(
                    objective.SourceVersionId,
                    projectState.SourceVersionId,
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Technology objective identity does not match its project state.");
            }

            return new AIModelTaskIdentity(
                AIModelTaskType.TechnologyDevelopment,
                objective.CampaignId,
                objective.OwnerCompanyId,
                objective.ProjectId,
                objective.ModelId,
                objective.SpecializationId,
                objective.SourceVersionNumber,
                objective.SourceVersionId,
                objective.ObjectiveId);
        }

        internal static AIModelTaskIdentity Restore(
            string taskId,
            AIModelTaskType type,
            string campaignId,
            string ownerCompanyId,
            string projectId,
            string modelId,
            string specializationId,
            int? sourceVersionNumber,
            string sourceVersionId,
            string objectiveId)
        {
            var identity = new AIModelTaskIdentity(
                type,
                campaignId,
                ownerCompanyId,
                projectId,
                modelId,
                specializationId,
                sourceVersionNumber,
                sourceVersionId,
                objectiveId);
            if (!string.Equals(identity.TaskId, taskId, StringComparison.Ordinal))
                throw new ArgumentException("Task ID does not match its stable destination identity.", nameof(taskId));
            return identity;
        }

        internal bool HasSameTarget(AIModelTaskIdentity other)
        {
            return other != null &&
                string.Equals(TaskId, other.TaskId, StringComparison.Ordinal) &&
                Type == other.Type &&
                string.Equals(CampaignId, other.CampaignId, StringComparison.Ordinal) &&
                string.Equals(OwnerCompanyId, other.OwnerCompanyId, StringComparison.Ordinal) &&
                string.Equals(ProjectId, other.ProjectId, StringComparison.Ordinal) &&
                string.Equals(ModelId, other.ModelId, StringComparison.Ordinal) &&
                string.Equals(SpecializationId, other.SpecializationId, StringComparison.Ordinal) &&
                SourceVersionNumber == other.SourceVersionNumber &&
                string.Equals(SourceVersionId, other.SourceVersionId, StringComparison.Ordinal) &&
                string.Equals(ObjectiveId, other.ObjectiveId, StringComparison.Ordinal);
        }
    }

    public sealed class AIModelTaskAssignment
    {
        public AIModelTaskIdentity Identity { get; }
        public AIModelTaskLifecycleState State { get; }
        public AIModelTaskLifecycleReason Reason { get; }
        public int? DepartmentId { get; }
        public long Revision { get; }

        internal AIModelTaskAssignment(
            AIModelTaskIdentity identity,
            AIModelTaskLifecycleState state,
            AIModelTaskLifecycleReason reason,
            int? departmentId,
            long revision)
        {
            Identity = identity ?? throw new ArgumentNullException(nameof(identity));
            if (!Enum.IsDefined(typeof(AIModelTaskLifecycleState), state))
                throw new ArgumentOutOfRangeException(nameof(state));
            if (!Enum.IsDefined(typeof(AIModelTaskLifecycleReason), reason))
                throw new ArgumentOutOfRangeException(nameof(reason));
            if (revision <= 0)
                throw new ArgumentOutOfRangeException(nameof(revision));
            if ((state == AIModelTaskLifecycleState.Active) != departmentId.HasValue)
                throw new ArgumentException(
                    "Only an active task may have a department binding.",
                    nameof(departmentId));
            if (departmentId.HasValue && departmentId.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(departmentId));
            if (state == AIModelTaskLifecycleState.Active &&
                reason != AIModelTaskLifecycleReason.None)
                throw new ArgumentException(
                    "An active task must have the None lifecycle reason.",
                    nameof(reason));
            if (state == AIModelTaskLifecycleState.Paused &&
                reason != AIModelTaskLifecycleReason.ExplicitlyPaused &&
                reason != AIModelTaskLifecycleReason.ReplacedByPlayer &&
                reason != AIModelTaskLifecycleReason.DepartmentInvalidated)
                throw new ArgumentException(
                    "A paused task requires a pause lifecycle reason.",
                    nameof(reason));
            if (state == AIModelTaskLifecycleState.Completed &&
                reason != AIModelTaskLifecycleReason.TargetCompleted)
                throw new ArgumentException(
                    "A completed task requires the TargetCompleted reason.",
                    nameof(reason));
            if (state == AIModelTaskLifecycleState.Invalidated &&
                reason != AIModelTaskLifecycleReason.TargetInvalidated &&
                reason != AIModelTaskLifecycleReason.ProjectCancelled &&
                reason != AIModelTaskLifecycleReason.SourceVersionStale &&
                reason != AIModelTaskLifecycleReason.ObjectiveUnavailable)
                throw new ArgumentException(
                    "An invalidated task requires an invalidation lifecycle reason.",
                    nameof(reason));

            State = state;
            Reason = reason;
            DepartmentId = departmentId;
            Revision = revision;
        }

        internal AIModelTaskAssignment Transition(
            AIModelTaskLifecycleState state,
            AIModelTaskLifecycleReason reason,
            int? departmentId)
        {
            return new AIModelTaskAssignment(
                Identity,
                state,
                reason,
                departmentId,
                checked(Revision + 1));
        }
    }

    public sealed class AIModelTaskOperationResult
    {
        public AIModelTaskOperationStatus Status { get; }
        public bool Succeeded => Status == AIModelTaskOperationStatus.Succeeded ||
            Status == AIModelTaskOperationStatus.AlreadyActive ||
            Status == AIModelTaskOperationStatus.AlreadyInState;
        public AIModelTaskAssignment Task { get; }
        public string Error { get; }

        internal AIModelTaskOperationResult(
            AIModelTaskOperationStatus status,
            AIModelTaskAssignment task,
            string error)
        {
            Status = status;
            Task = task;
            Error = error;
        }
    }
}
