using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelDepartmentTaskRoutingStatus
    {
        Ready,
        CampaignUnavailable,
        EmployeeNotEligible,
        DepartmentNotFound,
        MissingAssignment,
        PausedTask,
        CompletedTask,
        InvalidatedTask,
        TaskAssignedElsewhere,
        StaleRevision,
        InvalidTaskIdentity,
        TargetNotFound,
        TargetNotActive,
        OwnershipMismatch,
        SpecializationMismatch,
        SourceVersionStale
    }

    public sealed class AIModelDepartmentTaskRoutingResult
    {
        public AIModelDepartmentTaskRoutingStatus Status { get; }
        public AIModelTaskAssignment Task { get; }
        public AIModelTrainingProject Project { get; }
        public AIModel Model { get; }
        public AIModelDefinition Specialization { get; }
        public AIModelProjectTechnologyState TechnologyState { get; }
        public AIModelTechnologyDevelopmentObjective TechnologyObjective { get; }
        public PlayerCompanyContextResult Context { get; }
        public string Message { get; }
        public bool IsReady => Status == AIModelDepartmentTaskRoutingStatus.Ready &&
            Task != null;

        internal AIModelDepartmentTaskRoutingResult(
            AIModelDepartmentTaskRoutingStatus status,
            string message,
            PlayerCompanyContextResult context = null,
            AIModelTaskAssignment task = null,
            AIModelTrainingProject project = null,
            AIModel model = null,
            AIModelDefinition specialization = null,
            AIModelProjectTechnologyState technologyState = null,
            AIModelTechnologyDevelopmentObjective technologyObjective = null)
        {
            Status = status;
            Message = message;
            Context = context;
            Task = task;
            Project = project;
            Model = model;
            Specialization = specialization;
            TechnologyState = technologyState;
            TechnologyObjective = technologyObjective;
        }
    }
}
