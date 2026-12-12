using System;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTrainingWorkRouter
    {
        private readonly AIModelDepartmentTaskWorkRouter _taskRouter;

        public AIModelTrainingWorkRouter(
            Func<PlayerCompanyContextResult> contextProvider,
            AIModelManager models,
            AIModelCatalog catalog,
            AIResearchDepartmentManager departments)
            : this(
                contextProvider,
                models,
                catalog,
                new AIModelDepartmentTaskWorkRouter(
                    models,
                    departments))
        {
        }

        public AIModelTrainingWorkRouter(
            Func<PlayerCompanyContextResult> contextProvider,
            AIModelManager models,
            AIModelCatalog catalog,
            AIModelDepartmentTaskWorkRouter taskRouter)
        {
            if (contextProvider == null)
                throw new ArgumentNullException(nameof(contextProvider));
            if (models == null)
                throw new ArgumentNullException(nameof(models));
            if (catalog == null)
                throw new ArgumentNullException(nameof(catalog));
            _taskRouter = taskRouter ?? throw new ArgumentNullException(nameof(taskRouter));
        }

        public AIModelDepartmentTaskWorkRouter TaskRouter => _taskRouter;

        public AIModelDepartmentTaskRoutingResult RouteTask(
            int employeeId,
            int profession,
            int departmentId,
            int livePhysicalRoomType,
            int assignedRoomId,
            string expectedTaskId = null,
            long? expectedTaskRevision = null)
        {
            return _taskRouter.Route(
                employeeId,
                profession,
                departmentId,
                livePhysicalRoomType,
                assignedRoomId,
                expectedTaskId,
                expectedTaskRevision);
        }

        public AIModelTrainingRoutingResult Route(
            int employeeId,
            int profession,
            int departmentId,
            int livePhysicalRoomType,
            int assignedRoomId)
        {
            AIModelDepartmentTaskRoutingResult route = RouteTask(
                employeeId,
                profession,
                departmentId,
                livePhysicalRoomType,
                assignedRoomId);
            if (!route.IsReady)
                return Reject(
                    MapStatus(route.Status),
                    route.Message,
                    route.Context,
                    route.Project,
                    route.Model,
                    route.Task);
            if (route.Task.Identity.Type != AIModelTaskType.ModelTraining)
            {
                return Reject(
                    AIModelTrainingRoutingStatus.TechnologyTaskNotConsumable,
                    "Technology routing is available, but this training-only processor cannot consume it.",
                    route.Context,
                    route.Project,
                    route.Model,
                    route.Task);
            }

            return new AIModelTrainingRoutingResult(
                AIModelTrainingRoutingStatus.Ready,
                null,
                route.Context,
                route.Project,
                route.Model,
                route.Specialization,
                route.Task);
        }

        private static AIModelTrainingRoutingStatus MapStatus(
            AIModelDepartmentTaskRoutingStatus status)
        {
            switch (status)
            {
                case AIModelDepartmentTaskRoutingStatus.CampaignUnavailable:
                    return AIModelTrainingRoutingStatus.CampaignUnavailable;
                case AIModelDepartmentTaskRoutingStatus.EmployeeNotEligible:
                    return AIModelTrainingRoutingStatus.EmployeeNotEligible;
                case AIModelDepartmentTaskRoutingStatus.DepartmentNotFound:
                    return AIModelTrainingRoutingStatus.DepartmentNotFound;
                case AIModelDepartmentTaskRoutingStatus.OwnershipMismatch:
                    return AIModelTrainingRoutingStatus.OwnershipMismatch;
                case AIModelDepartmentTaskRoutingStatus.SpecializationMismatch:
                    return AIModelTrainingRoutingStatus.SpecializationMismatch;
                case AIModelDepartmentTaskRoutingStatus.TargetNotFound:
                    return AIModelTrainingRoutingStatus.ProjectNotFound;
                case AIModelDepartmentTaskRoutingStatus.TargetNotActive:
                case AIModelDepartmentTaskRoutingStatus.SourceVersionStale:
                case AIModelDepartmentTaskRoutingStatus.CompletedTask:
                case AIModelDepartmentTaskRoutingStatus.InvalidatedTask:
                    return AIModelTrainingRoutingStatus.ProjectNotActive;
                case AIModelDepartmentTaskRoutingStatus.MissingAssignment:
                case AIModelDepartmentTaskRoutingStatus.PausedTask:
                case AIModelDepartmentTaskRoutingStatus.TaskAssignedElsewhere:
                case AIModelDepartmentTaskRoutingStatus.StaleRevision:
                case AIModelDepartmentTaskRoutingStatus.InvalidTaskIdentity:
                    return AIModelTrainingRoutingStatus.NoAssignedProject;
                default:
                    return AIModelTrainingRoutingStatus.InternalFailure;
            }
        }

        private static AIModelTrainingRoutingResult Reject(
            AIModelTrainingRoutingStatus status,
            string message,
            PlayerCompanyContextResult context = null,
            AIModelTrainingProject project = null,
            AIModel model = null,
            AIModelTaskAssignment task = null)
        {
            return new AIModelTrainingRoutingResult(
                status,
                message,
                context,
                project,
                model,
                task: task);
        }

    }
}
