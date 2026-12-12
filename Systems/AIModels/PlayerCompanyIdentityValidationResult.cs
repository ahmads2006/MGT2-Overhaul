namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class PlayerCompanyIdentityValidationResult
    {
        public PlayerCompanyContextStatus Status { get; }
        public int? CompanyId { get; }
        public bool IsAvailable => Status == PlayerCompanyContextStatus.Available;

        private PlayerCompanyIdentityValidationResult(PlayerCompanyContextStatus status, int? companyId)
        {
            Status = status;
            CompanyId = status == PlayerCompanyContextStatus.Available ? companyId : null;
        }

        public static PlayerCompanyIdentityValidationResult Unavailable(PlayerCompanyContextStatus status)
        {
            if (status == PlayerCompanyContextStatus.Available)
                throw new System.ArgumentException("Available results must include a company ID.", nameof(status));

            return new PlayerCompanyIdentityValidationResult(status, null);
        }

        public static PlayerCompanyIdentityValidationResult AvailableFor(int companyId)
        {
            if (companyId <= 0)
                throw new System.ArgumentOutOfRangeException(nameof(companyId), "Company identity must be positive.");

            return new PlayerCompanyIdentityValidationResult(
                PlayerCompanyContextStatus.Available,
                companyId);
        }
    }
}
