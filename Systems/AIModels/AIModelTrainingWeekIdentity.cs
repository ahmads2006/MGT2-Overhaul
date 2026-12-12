using System;
using System.Globalization;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public struct AIModelTrainingWeekIdentity : IEquatable<AIModelTrainingWeekIdentity>
    {
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public AIModelGameDate Date { get; }

        public AIModelTrainingWeekIdentity(
            string campaignId,
            string ownerCompanyId,
            AIModelGameDate date)
        {
            if (!Guid.TryParseExact(campaignId, "D", out Guid parsedCampaignId) ||
                parsedCampaignId == Guid.Empty)
                throw new ArgumentException("Campaign ID must be a nonempty GUID.", nameof(campaignId));
            if (!int.TryParse(
                    ownerCompanyId,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out int companyId) ||
                companyId <= 0)
                throw new ArgumentException("Owner company ID must be positive.", nameof(ownerCompanyId));
            if (date.Year < 1 || date.Month < 1 || date.Month > 12 || date.Week < 0)
                throw new ArgumentException("Game week must be a valid in-game date.", nameof(date));

            CampaignId = parsedCampaignId.ToString("D");
            OwnerCompanyId = companyId.ToString(CultureInfo.InvariantCulture);
            Date = date;
        }

        public bool Equals(AIModelTrainingWeekIdentity other)
        {
            return string.Equals(CampaignId, other.CampaignId, StringComparison.Ordinal) &&
                string.Equals(OwnerCompanyId, other.OwnerCompanyId, StringComparison.Ordinal) &&
                Date == other.Date;
        }

        public override bool Equals(object obj)
        {
            return obj is AIModelTrainingWeekIdentity &&
                Equals((AIModelTrainingWeekIdentity)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(CampaignId ?? string.Empty);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(OwnerCompanyId ?? string.Empty);
                hash = (hash * 397) ^ Date.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(
            AIModelTrainingWeekIdentity left,
            AIModelTrainingWeekIdentity right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            AIModelTrainingWeekIdentity left,
            AIModelTrainingWeekIdentity right)
        {
            return !left.Equals(right);
        }
    }
}
