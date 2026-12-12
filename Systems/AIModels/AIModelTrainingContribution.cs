using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTrainingRoutingStatus
    {
        Ready,
        Accepted,
        CampaignUnavailable,
        EmployeeNotEligible,
        DepartmentNotFound,
        NoAssignedProject,
        ProjectNotFound,
        ProjectNotActive,
        ModelNotFound,
        OwnershipMismatch,
        SpecializationMismatch,
        InvalidEmployeeSkills,
        InvalidContribution,
        DuplicateContribution,
        TechnologyTaskNotConsumable,
        InternalFailure
    }

    public sealed class AIModelTrainingRoutingResult
    {
        public AIModelTrainingRoutingStatus Status { get; }
        public AIModelTrainingProject Project { get; }
        public AIModel Model { get; }
        public AIModelDefinition Specialization { get; }
        public AIModelTaskAssignment Task { get; }
        public PlayerCompanyContextResult Context { get; }
        public string Message { get; }
        public bool IsReady => Status == AIModelTrainingRoutingStatus.Ready;

        internal AIModelTrainingRoutingResult(
            AIModelTrainingRoutingStatus status,
            string message,
            PlayerCompanyContextResult context = null,
            AIModelTrainingProject project = null,
            AIModel model = null,
            AIModelDefinition specialization = null,
            AIModelTaskAssignment task = null)
        {
            Status = status;
            Message = message;
            Context = context;
            Project = project;
            Model = model;
            Specialization = specialization;
            Task = task;
        }
    }

    public sealed class AIModelTrainingContributionResult
    {
        public AIModelTrainingRoutingStatus Status { get; }
        public AIModelTrainingContribution Contribution { get; }
        public AIModelTrainingTaskContribution TaskContribution { get; }
        public string Message { get; }
        public bool IsAccepted => Status == AIModelTrainingRoutingStatus.Accepted &&
            Contribution != null &&
            TaskContribution != null;

        internal AIModelTrainingContributionResult(
            AIModelTrainingRoutingStatus status,
            string message,
            AIModelTrainingContribution contribution = null,
            AIModelTrainingTaskContribution taskContribution = null)
        {
            Status = status;
            Message = message;
            Contribution = contribution;
            TaskContribution = taskContribution;
        }
    }

    public sealed class AIModelTrainingContribution
    {
        private readonly ReadOnlyDictionary<string, decimal> _skillSnapshot;

        public Guid ContributionId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public int EmployeeId { get; }
        public int DepartmentId { get; }
        public string TrainingProjectId { get; }
        public int? SourceVersionNumber { get; }
        public string ModelId { get; }
        public string SpecializationId { get; }
        public AIModelGameDate ContributionDate { get; }
        public IReadOnlyDictionary<string, decimal> SkillSnapshot => _skillSnapshot;
        public decimal ContributionValue { get; }
        public string SourceEventId { get; }
        public string ProcessorVersion { get; }

        internal AIModelTrainingContribution(
            Guid contributionId,
            string campaignId,
            string ownerCompanyId,
            int employeeId,
            int departmentId,
            string trainingProjectId,
            int? sourceVersionNumber,
            string modelId,
            string specializationId,
            AIModelGameDate contributionDate,
            IEnumerable<KeyValuePair<string, decimal>> skillSnapshot,
            decimal contributionValue,
            string sourceEventId,
            string processorVersion)
        {
            if (contributionId == Guid.Empty)
                throw new ArgumentException("Contribution ID must be nonempty.", nameof(contributionId));
            AIModel.RequireIdentifier(campaignId, nameof(campaignId));
            AIModel.RequireIdentifier(ownerCompanyId, nameof(ownerCompanyId));
            AIModel.RequireIdentifier(trainingProjectId, nameof(trainingProjectId));
            AIModel.RequireIdentifier(modelId, nameof(modelId));
            AIModel.RequireIdentifier(specializationId, nameof(specializationId));
            AIModel.RequireIdentifier(sourceEventId, nameof(sourceEventId));
            AIModel.RequireIdentifier(processorVersion, nameof(processorVersion));
            if (employeeId < 0)
                throw new ArgumentOutOfRangeException(nameof(employeeId));
            if (departmentId <= 0)
                throw new ArgumentOutOfRangeException(nameof(departmentId));
            if (sourceVersionNumber.HasValue && sourceVersionNumber.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(sourceVersionNumber));
            if (contributionDate.Year < 1)
                throw new ArgumentException("Contribution date must be valid.", nameof(contributionDate));
            if (contributionValue <= 0m)
                throw new ArgumentOutOfRangeException(nameof(contributionValue));

            var snapshot = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, decimal> skill in
                skillSnapshot ?? throw new ArgumentNullException(nameof(skillSnapshot)))
            {
                if (!AIModelSkillIds.IsSupported(skill.Key) ||
                    skill.Value < 0m ||
                    snapshot.ContainsKey(skill.Key))
                {
                    throw new ArgumentException("Skill snapshot contains invalid or duplicate values.", nameof(skillSnapshot));
                }
                snapshot.Add(skill.Key, skill.Value);
            }
            if (snapshot.Count == 0)
                throw new ArgumentException("Skill snapshot cannot be empty.", nameof(skillSnapshot));

            ContributionId = contributionId;
            CampaignId = campaignId;
            OwnerCompanyId = ownerCompanyId;
            EmployeeId = employeeId;
            DepartmentId = departmentId;
            TrainingProjectId = trainingProjectId;
            SourceVersionNumber = sourceVersionNumber;
            ModelId = modelId;
            SpecializationId = specializationId;
            ContributionDate = contributionDate;
            _skillSnapshot = new ReadOnlyDictionary<string, decimal>(snapshot);
            ContributionValue = contributionValue;
            SourceEventId = sourceEventId;
            ProcessorVersion = processorVersion;
        }

        internal static AIModelTrainingContribution Restore(
            Guid contributionId,
            string campaignId,
            string ownerCompanyId,
            int employeeId,
            int departmentId,
            string trainingProjectId,
            int? sourceVersionNumber,
            string modelId,
            string specializationId,
            AIModelGameDate contributionDate,
            IEnumerable<KeyValuePair<string, decimal>> skillSnapshot,
            decimal contributionValue,
            string sourceEventId,
            string processorVersion)
        {
            return new AIModelTrainingContribution(
                contributionId,
                campaignId,
                ownerCompanyId,
                employeeId,
                departmentId,
                trainingProjectId,
                sourceVersionNumber,
                modelId,
                specializationId,
                contributionDate,
                skillSnapshot,
                contributionValue,
                sourceEventId,
                processorVersion);
        }
    }
}
