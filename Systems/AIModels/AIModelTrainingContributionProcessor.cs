using System;
using System.Collections.Generic;
using System.Globalization;
using MGT2_OverhaulMod.Core;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTrainingContributionProcessor : IModSystem
    {
        public const string CurrentProcessorVersion = "ai-model-contribution.v1";

        private readonly AIModelTrainingWorkRouter _router;
        private readonly AIModelManager _models;
        private readonly Func<AIModelGameDate> _dateProvider;
        private bool _initialized;

        public string Id => "AIModels.TrainingContributionProcessor";
        public string Name => "AI Model Training Contribution Processor";
        public int Priority => 10;

        public AIModelTrainingContributionProcessor(
            AIModelTrainingWorkRouter router,
            AIModelManager models,
            Func<AIModelGameDate> dateProvider)
        {
            _router = router ?? throw new ArgumentNullException(nameof(router));
            _models = models ?? throw new ArgumentNullException(nameof(models));
            _dateProvider = dateProvider ?? throw new ArgumentNullException(nameof(dateProvider));
        }

        public void Initialize()
        {
            _initialized = true;
        }

        public void OnNewGame()
        {
        }

        public void OnSaveLoaded()
        {
        }

        public void OnDayPassed(int day, int month, int year)
        {
        }

        public void OnMonthPassed(int month, int year)
        {
        }

        public void OnSave()
        {
        }

        public void OnShutdown()
        {
            _initialized = false;
        }

        public AIModelTrainingContributionResult ProcessWorkContribution(
            int employeeId,
            int profession,
            int departmentId,
            int livePhysicalRoomType,
            int assignedRoomId,
            Func<bool> revalidateWorkAssignment,
            Func<string, decimal?> skillResolver)
        {
            if (!_initialized)
            {
                return Reject(
                    AIModelTrainingRoutingStatus.InternalFailure,
                    "The training contribution processor is not initialized.");
            }

            AIModelTrainingRoutingResult route = _router.Route(
                employeeId,
                profession,
                departmentId,
                livePhysicalRoomType,
                assignedRoomId);
            if (!route.IsReady)
                return Reject(route.Status, route.Message);

            if (revalidateWorkAssignment == null || !SafeRevalidate(revalidateWorkAssignment))
            {
                return Reject(
                    AIModelTrainingRoutingStatus.EmployeeNotEligible,
                    "The employee's live work assignment could not be revalidated.");
            }
            if (skillResolver == null)
            {
                return Reject(
                    AIModelTrainingRoutingStatus.InvalidEmployeeSkills,
                    "Employee skill data is unavailable.");
            }

            try
            {
                var skillSnapshot = new List<KeyValuePair<string, decimal>>();
                decimal weightedSkillTotal = 0m;
                decimal totalWeight = 0m;
                foreach (KeyValuePair<string, decimal> weightedSkill in
                    route.Specialization.RelevantEmployeeSkillWeights)
                {
                    decimal? value = skillResolver(weightedSkill.Key);
                    if (!value.HasValue || value.Value < 0m)
                    {
                        return Reject(
                            AIModelTrainingRoutingStatus.InvalidEmployeeSkills,
                            $"Employee skill '{weightedSkill.Key}' is missing or invalid.");
                    }

                    skillSnapshot.Add(new KeyValuePair<string, decimal>(
                        weightedSkill.Key,
                        value.Value));
                    weightedSkillTotal += value.Value * weightedSkill.Value;
                    totalWeight += weightedSkill.Value;
                }

                if (skillSnapshot.Count == 0 || totalWeight <= 0m)
                {
                    return Reject(
                        AIModelTrainingRoutingStatus.InvalidEmployeeSkills,
                        "The registered specialization has no usable employee skill weights.");
                }

                decimal contributionValue = weightedSkillTotal / totalWeight;
                if (contributionValue <= 0m)
                {
                    return Reject(
                        AIModelTrainingRoutingStatus.InvalidContribution,
                        "The employee's relevant skills produce no positive contribution.");
                }
                if (!SafeRevalidate(revalidateWorkAssignment))
                {
                    return Reject(
                        AIModelTrainingRoutingStatus.EmployeeNotEligible,
                        "The employee's work assignment changed during contribution processing.");
                }

                AIModelGameDate date = _dateProvider();
                string sourceEventId = CreateSourceEventId(
                    route.Context,
                    date,
                    departmentId,
                    employeeId);
                var contribution = new AIModelTrainingContribution(
                    Guid.NewGuid(),
                    route.Context.CampaignId.Value.ToString("D"),
                    route.Context.CompanyId.Value.ToString(CultureInfo.InvariantCulture),
                    employeeId,
                    departmentId,
                    route.Project.ProjectId,
                    route.Project.SourceVersionNumber,
                    route.Model.ModelId,
                    route.Specialization.Id,
                    date,
                    skillSnapshot,
                    contributionValue,
                    sourceEventId,
                    CurrentProcessorVersion);

                var taskContribution = new AIModelTrainingTaskContribution(
                    contribution.ContributionId,
                    contribution.SourceEventId,
                    contribution.CampaignId,
                    contribution.OwnerCompanyId,
                    contribution.DepartmentId,
                    contribution.EmployeeId,
                    contribution.ContributionDate,
                    route.Task.Identity.TaskId,
                    route.Task.Revision,
                    AIModelTrainingTaskDestination.FromTaskIdentity(route.Task.Identity),
                    contribution.ContributionValue,
                    contribution.SkillSnapshot,
                    contribution.ProcessorVersion);

                if (!_models.TryAcceptTaskContribution(
                        taskContribution,
                        contribution,
                        assignedRoomId,
                        out AIModelTaskContributionValidationResult intakeResult,
                        out AIModelTrainingRoutingStatus legacyStatus,
                        out string error,
                        livePhysicalRoomType))
                {
                    return Reject(
                        intakeResult.Status == AIModelTaskContributionValidationStatus.Accepted
                            ? legacyStatus
                            : MapIntakeStatus(intakeResult.Status),
                        error ?? intakeResult.Message ??
                            "The training target changed before contribution acceptance.");
                }

                return new AIModelTrainingContributionResult(
                    AIModelTrainingRoutingStatus.Accepted,
                    "Training contribution accepted.",
                    contribution,
                    taskContribution);
            }
            catch (OverflowException ex)
            {
                return Reject(
                    AIModelTrainingRoutingStatus.InvalidEmployeeSkills,
                    $"Employee skill calculation exceeded its supported range: {ex.Message}");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError(
                    $"[AIModelTrainingContribution] Failed processing employee {employeeId} in department {departmentId}: {ex}");
                return Reject(
                    AIModelTrainingRoutingStatus.InternalFailure,
                    $"Contribution processing failed: {ex.GetType().Name}.");
            }
        }

        private static bool SafeRevalidate(Func<bool> revalidate)
        {
            try
            {
                return revalidate();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIModelTrainingContribution] Work-assignment revalidation failed: {ex}");
                return false;
            }
        }

        internal static string CreateSourceEventId(
            PlayerCompanyContextResult context,
            AIModelGameDate date,
            int departmentId,
            int employeeId)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "ai-training-work.{0}.{1}.{2}.{3}.{4}.{5}.{6}",
                context.CampaignId.Value.ToString("N"),
                context.CompanyId.Value,
                date.Year,
                date.Month,
                date.Week,
                departmentId,
                employeeId);
        }

        private static AIModelTrainingContributionResult Reject(
            AIModelTrainingRoutingStatus status,
            string message)
        {
            return new AIModelTrainingContributionResult(status, message);
        }

        private static AIModelTrainingRoutingStatus MapIntakeStatus(
            AIModelTaskContributionValidationStatus status)
        {
            switch (status)
            {
                case AIModelTaskContributionValidationStatus.CampaignUnavailable:
                    return AIModelTrainingRoutingStatus.CampaignUnavailable;
                case AIModelTaskContributionValidationStatus.UnknownRoom:
                case AIModelTaskContributionValidationStatus.NonAiRoom:
                    return AIModelTrainingRoutingStatus.DepartmentNotFound;
                case AIModelTaskContributionValidationStatus.EmployeeRoomMismatch:
                case AIModelTaskContributionValidationStatus.MissingActiveTask:
                case AIModelTaskContributionValidationStatus.PausedTask:
                case AIModelTaskContributionValidationStatus.CompletedTask:
                case AIModelTaskContributionValidationStatus.InvalidatedTask:
                case AIModelTaskContributionValidationStatus.TaskIdMismatch:
                case AIModelTaskContributionValidationStatus.TaskRevisionMismatch:
                    return AIModelTrainingRoutingStatus.NoAssignedProject;
                case AIModelTaskContributionValidationStatus.OwnershipMismatch:
                    return AIModelTrainingRoutingStatus.OwnershipMismatch;
                case AIModelTaskContributionValidationStatus.DuplicateSourceEvent:
                case AIModelTaskContributionValidationStatus.DuplicateContributionId:
                    return AIModelTrainingRoutingStatus.DuplicateContribution;
                case AIModelTaskContributionValidationStatus.InvalidContributionValue:
                    return AIModelTrainingRoutingStatus.InvalidContribution;
                case AIModelTaskContributionValidationStatus.InvalidSkills:
                    return AIModelTrainingRoutingStatus.InvalidEmployeeSkills;
                default:
                    return AIModelTrainingRoutingStatus.InternalFailure;
            }
        }
    }
}
