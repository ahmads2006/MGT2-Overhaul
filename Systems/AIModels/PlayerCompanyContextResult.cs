using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class PlayerCompanyContextResult
    {
        public PlayerCompanyContextStatus Status { get; }
        public Guid? CampaignId { get; }
        public int? CompanyId { get; }
        public bool IsAvailable => Status == PlayerCompanyContextStatus.Available;

        private PlayerCompanyContextResult(
            PlayerCompanyContextStatus status,
            Guid? campaignId,
            int? companyId)
        {
            Status = status;
            CampaignId = status == PlayerCompanyContextStatus.Available ? campaignId : null;
            CompanyId = status == PlayerCompanyContextStatus.Available ? companyId : null;
        }

        public static PlayerCompanyContextResult Unavailable(PlayerCompanyContextStatus status)
        {
            if (status == PlayerCompanyContextStatus.Available)
                throw new ArgumentException("Available results must include both identity values.", nameof(status));

            return new PlayerCompanyContextResult(status, null, null);
        }

        public static PlayerCompanyContextResult AvailableFor(Guid campaignId, int companyId)
        {
            if (campaignId == Guid.Empty)
                throw new ArgumentException("Campaign identity cannot be empty.", nameof(campaignId));
            if (companyId <= 0)
                throw new ArgumentOutOfRangeException(nameof(companyId), "Company identity must be positive.");

            return new PlayerCompanyContextResult(
                PlayerCompanyContextStatus.Available,
                campaignId,
                companyId);
        }
    }
}
