using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public abstract class AIModelTaskContribution
    {
        private readonly ReadOnlyDictionary<string, decimal> _skillSnapshot;

        public Guid ContributionId { get; }
        public string SourceEventId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public int DepartmentId { get; }
        public int RoomId => DepartmentId;
        public int EmployeeId { get; }
        public AIModelGameDate ContributionDate { get; }
        public string TaskId { get; }
        public abstract AIModelTaskType TaskType { get; }
        public long? TaskRevisionAtAcceptance { get; }
        public abstract AIModelTaskDestination Destination { get; }
        public decimal ContributionValue { get; }
        public IReadOnlyDictionary<string, decimal> SkillSnapshot => _skillSnapshot;
        public string ProcessorVersion { get; }
        public bool IsLegacyUnbound { get; }

        protected AIModelTaskContribution(
            Guid contributionId,
            string sourceEventId,
            string campaignId,
            string ownerCompanyId,
            int departmentId,
            int employeeId,
            AIModelGameDate contributionDate,
            string taskId,
            long? taskRevisionAtAcceptance,
            decimal contributionValue,
            IEnumerable<KeyValuePair<string, decimal>> skillSnapshot,
            string processorVersion,
            bool isLegacyUnbound)
        {
            if (contributionId == Guid.Empty)
                throw new ArgumentException("Contribution ID must be nonempty.", nameof(contributionId));
            AIModel.RequireIdentifier(sourceEventId, nameof(sourceEventId));
            AIModel.RequireIdentifier(campaignId, nameof(campaignId));
            AIModel.RequireIdentifier(ownerCompanyId, nameof(ownerCompanyId));
            AIModel.RequireIdentifier(processorVersion, nameof(processorVersion));

            if (departmentId <= 0)
                throw new ArgumentOutOfRangeException(nameof(departmentId), "Department/room ID must be positive.");
            if (employeeId < 0)
                throw new ArgumentOutOfRangeException(nameof(employeeId), "Employee ID cannot be negative.");
            if (contributionDate.Year < 1)
                throw new ArgumentException("Contribution date must be valid.", nameof(contributionDate));
            if (contributionValue <= 0m)
                throw new ArgumentOutOfRangeException(nameof(contributionValue), "Contribution value must be positive.");

            if (!isLegacyUnbound)
            {
                if (string.IsNullOrWhiteSpace(taskId))
                    throw new ArgumentException("Task ID must be nonempty.", nameof(taskId));
                if (!taskRevisionAtAcceptance.HasValue || taskRevisionAtAcceptance.Value <= 0)
                    throw new ArgumentOutOfRangeException(nameof(taskRevisionAtAcceptance), "Task revision at acceptance must be positive.");
            }
            else
            {
                if (taskId != null)
                    throw new ArgumentException("Legacy unbound contributions must not have a task ID.", nameof(taskId));
                if (taskRevisionAtAcceptance.HasValue)
                    throw new ArgumentException("Legacy unbound contributions must not have a task revision.", nameof(taskRevisionAtAcceptance));
            }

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
            SourceEventId = sourceEventId;
            CampaignId = campaignId;
            OwnerCompanyId = ownerCompanyId;
            DepartmentId = departmentId;
            EmployeeId = employeeId;
            ContributionDate = contributionDate;
            TaskId = taskId;
            TaskRevisionAtAcceptance = taskRevisionAtAcceptance;
            ContributionValue = contributionValue;
            _skillSnapshot = new ReadOnlyDictionary<string, decimal>(snapshot);
            ProcessorVersion = processorVersion;
            IsLegacyUnbound = isLegacyUnbound;
        }

        public static AIModelTrainingTaskContribution CreateLegacyUnbound(AIModelTrainingContribution legacy)
        {
            if (legacy == null)
                throw new ArgumentNullException(nameof(legacy));

            string sourceVersionId = legacy.SourceVersionNumber.HasValue
                ? AIModelVersion.CreateVersionId(legacy.ModelId, legacy.SourceVersionNumber.Value)
                : null;
            var destination = new AIModelTrainingTaskDestination(
                legacy.TrainingProjectId,
                legacy.ModelId,
                legacy.SpecializationId,
                legacy.SourceVersionNumber,
                sourceVersionId);

            return new AIModelTrainingTaskContribution(
                legacy.ContributionId,
                legacy.SourceEventId,
                legacy.CampaignId,
                legacy.OwnerCompanyId,
                legacy.DepartmentId,
                legacy.EmployeeId,
                legacy.ContributionDate,
                null,
                null,
                destination,
                legacy.ContributionValue,
                legacy.SkillSnapshot,
                legacy.ProcessorVersion,
                isLegacyUnbound: true);
        }
    }

    public sealed class AIModelTrainingTaskContribution : AIModelTaskContribution
    {
        public override AIModelTaskType TaskType => AIModelTaskType.ModelTraining;
        public override AIModelTaskDestination Destination => TrainingDestination;
        public AIModelTrainingTaskDestination TrainingDestination { get; }

        public AIModelTrainingTaskContribution(
            Guid contributionId,
            string sourceEventId,
            string campaignId,
            string ownerCompanyId,
            int departmentId,
            int employeeId,
            AIModelGameDate contributionDate,
            string taskId,
            long? taskRevisionAtAcceptance,
            AIModelTrainingTaskDestination destination,
            decimal contributionValue,
            IEnumerable<KeyValuePair<string, decimal>> skillSnapshot,
            string processorVersion,
            bool isLegacyUnbound = false)
            : base(
                contributionId,
                sourceEventId,
                campaignId,
                ownerCompanyId,
                departmentId,
                employeeId,
                contributionDate,
                taskId,
                taskRevisionAtAcceptance,
                contributionValue,
                skillSnapshot,
                processorVersion,
                isLegacyUnbound)
        {
            TrainingDestination = destination ?? throw new ArgumentNullException(nameof(destination));
            if (!isLegacyUnbound)
            {
                if (taskId != null && !taskId.StartsWith("model-training:", StringComparison.Ordinal))
                    throw new ArgumentException("Model-training contribution task ID must have prefix 'model-training:'.", nameof(taskId));
            }
        }
    }

    public sealed class AIModelTechnologyTaskContribution : AIModelTaskContribution
    {
        public override AIModelTaskType TaskType => AIModelTaskType.TechnologyDevelopment;
        public override AIModelTaskDestination Destination => TechnologyDestination;
        public AIModelTechnologyTaskDestination TechnologyDestination { get; }

        public AIModelTechnologyTaskContribution(
            Guid contributionId,
            string sourceEventId,
            string campaignId,
            string ownerCompanyId,
            int departmentId,
            int employeeId,
            AIModelGameDate contributionDate,
            string taskId,
            long taskRevisionAtAcceptance,
            AIModelTechnologyTaskDestination destination,
            decimal contributionValue,
            IEnumerable<KeyValuePair<string, decimal>> skillSnapshot,
            string processorVersion)
            : base(
                contributionId,
                sourceEventId,
                campaignId,
                ownerCompanyId,
                departmentId,
                employeeId,
                contributionDate,
                taskId,
                taskRevisionAtAcceptance,
                contributionValue,
                skillSnapshot,
                processorVersion,
                isLegacyUnbound: false)
        {
            TechnologyDestination = destination ?? throw new ArgumentNullException(nameof(destination));
            if (taskId != null && !taskId.StartsWith("technology-development:", StringComparison.Ordinal))
                throw new ArgumentException("Technology-development contribution task ID must have prefix 'technology-development:'.", nameof(taskId));
        }
    }
}
