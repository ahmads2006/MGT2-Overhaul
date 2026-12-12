using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIStudioProjectStatus
    {
        InDevelopment,
        Shelved,
        Released,
        Missing,
        Unverifiable
    }

    public struct AIStudioProjectKey : IEquatable<AIStudioProjectKey>
    {
        public Guid CampaignId { get; }
        public int OwnerCompanyId { get; }
        public int VanillaGameId { get; }

        public AIStudioProjectKey(Guid campaignId, int ownerCompanyId, int vanillaGameId)
        {
            if (campaignId == Guid.Empty)
                throw new ArgumentException("Campaign identity cannot be empty.", nameof(campaignId));
            if (ownerCompanyId <= 0)
                throw new ArgumentOutOfRangeException(nameof(ownerCompanyId));
            if (vanillaGameId < 0)
                throw new ArgumentOutOfRangeException(nameof(vanillaGameId));

            CampaignId = campaignId;
            OwnerCompanyId = ownerCompanyId;
            VanillaGameId = vanillaGameId;
        }

        public bool Equals(AIStudioProjectKey other)
        {
            return CampaignId == other.CampaignId &&
                OwnerCompanyId == other.OwnerCompanyId &&
                VanillaGameId == other.VanillaGameId;
        }

        public override bool Equals(object obj)
        {
            return obj is AIStudioProjectKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = CampaignId.GetHashCode();
                hash = (hash * 397) ^ OwnerCompanyId;
                return (hash * 397) ^ VanillaGameId;
            }
        }

        public static bool operator ==(AIStudioProjectKey left, AIStudioProjectKey right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(AIStudioProjectKey left, AIStudioProjectKey right)
        {
            return !left.Equals(right);
        }
    }

    public sealed class AIStudioProjectBinding
    {
        public AIStudioProjectKey Key { get; }
        public Guid CampaignId => Key.CampaignId;
        public int OwnerCompanyId => Key.OwnerCompanyId;
        public int VanillaGameId => Key.VanillaGameId;
        public AIStudioProjectStatus ProjectStatusSnapshot { get; }
        public bool IsActive { get; }
        public string BindingId =>
            "ai-studio-project-" +
            CampaignId.ToString("N") + "-" +
            OwnerCompanyId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" +
            VanillaGameId.ToString(System.Globalization.CultureInfo.InvariantCulture);

        internal AIStudioProjectBinding(
            AIStudioProjectKey key,
            AIStudioProjectStatus projectStatusSnapshot,
            bool isActive = true)
        {
            if (key.CampaignId == Guid.Empty ||
                key.OwnerCompanyId <= 0 ||
                key.VanillaGameId < 0)
                throw new ArgumentException("Project binding identity is invalid.", nameof(key));
            if (projectStatusSnapshot != AIStudioProjectStatus.InDevelopment)
                throw new ArgumentException(
                    "A project binding can only snapshot an in-development project.",
                    nameof(projectStatusSnapshot));

            Key = key;
            ProjectStatusSnapshot = projectStatusSnapshot;
            IsActive = isActive;
        }

        internal AIStudioProjectBinding MarkInactive()
        {
            return IsActive
                ? new AIStudioProjectBinding(Key, ProjectStatusSnapshot, isActive: false)
                : this;
        }
    }
}
