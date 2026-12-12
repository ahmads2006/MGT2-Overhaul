using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIStudioModelAssignment
    {
        public string AssignmentId { get; }
        public AIStudioProjectKey ProjectKey { get; }
        public Guid CampaignId => ProjectKey.CampaignId;
        public int OwnerCompanyId => ProjectKey.OwnerCompanyId;
        public int VanillaGameId => ProjectKey.VanillaGameId;
        public string ModelId { get; }
        public string VersionId { get; }
        public string SpecializationId { get; }
        public AIStudioWorkCategory WorkCategory { get; }
        public int Revision { get; }

        internal AIStudioModelAssignment(
            string assignmentId,
            AIStudioProjectKey projectKey,
            string modelId,
            string versionId,
            string specializationId,
            AIStudioWorkCategory workCategory,
            int revision)
        {
            if (!AIModelCatalog.IsValidIdentifier(assignmentId) ||
                !AIModelCatalog.IsValidIdentifier(modelId) ||
                !AIModelCatalog.IsValidIdentifier(versionId) ||
                !AIModelCatalog.IsValidIdentifier(specializationId))
            {
                throw new ArgumentException("Model assignment identifiers must be valid.");
            }
            if (projectKey.CampaignId == Guid.Empty ||
                projectKey.OwnerCompanyId <= 0 ||
                projectKey.VanillaGameId < 0)
                throw new ArgumentException("Model assignment project identity is invalid.", nameof(projectKey));
            if (!Enum.IsDefined(typeof(AIStudioWorkCategory), workCategory))
                throw new ArgumentOutOfRangeException(nameof(workCategory));
            if (revision <= 0)
                throw new ArgumentOutOfRangeException(nameof(revision));

            AssignmentId = assignmentId;
            ProjectKey = projectKey;
            ModelId = modelId;
            VersionId = versionId;
            SpecializationId = specializationId;
            WorkCategory = workCategory;
            Revision = revision;
        }
    }
}
