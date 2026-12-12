using System;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using MGT2_OverhaulMod.Systems.AIResearch.Work;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelDepartmentTaskWorkRouter
    {
        private readonly AIModelManager _models;
        private readonly AIResearchDepartmentManager _departments;

        public AIModelDepartmentTaskWorkRouter(
            AIModelManager models,
            AIResearchDepartmentManager departments)
        {
            _models = models ?? throw new ArgumentNullException(nameof(models));
            _departments = departments ?? throw new ArgumentNullException(nameof(departments));
        }

        public AIModelDepartmentTaskRoutingResult Route(
            int employeeId,
            int profession,
            int departmentId,
            int livePhysicalRoomType,
            int assignedRoomId,
            string expectedTaskId = null,
            long? expectedTaskRevision = null)
        {
            if (employeeId < 0 ||
                !AIResearchWorkService.IsValidProfession(profession) ||
                departmentId <= 0 ||
                assignedRoomId != departmentId)
            {
                return Reject(
                    AIModelDepartmentTaskRoutingStatus.EmployeeNotEligible,
                    "Employee identity, profession, or room assignment is not eligible.");
            }

            if (_departments.ResolveIdentity(
                    departmentId,
                    livePhysicalRoomType,
                    out _,
                    out string departmentError) != DepartmentIdentityResolution.Valid)
            {
                return Reject(
                    AIModelDepartmentTaskRoutingStatus.DepartmentNotFound,
                    departmentError ?? "The assigned room is not a verified AI Research Department.");
            }

            return _models.TryResolveDepartmentTaskForRouting(
                departmentId,
                expectedTaskId,
                expectedTaskRevision);
        }

        private static AIModelDepartmentTaskRoutingResult Reject(
            AIModelDepartmentTaskRoutingStatus status,
            string message)
        {
            return new AIModelDepartmentTaskRoutingResult(status, message);
        }
    }
}
