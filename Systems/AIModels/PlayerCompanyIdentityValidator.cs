namespace MGT2_OverhaulMod.Systems.AIModels
{
    public static class PlayerCompanyIdentityValidator
    {
        public static PlayerCompanyIdentityValidationResult Validate(
            int playerCompanyId,
            int? publisherCompanyId,
            bool? isPlayer,
            bool? isDeveloper,
            bool? isPublisher)
        {
            if (playerCompanyId <= 0)
                return PlayerCompanyIdentityValidationResult.Unavailable(
                    PlayerCompanyContextStatus.IdentityMismatch);

            if (!publisherCompanyId.HasValue)
                return PlayerCompanyIdentityValidationResult.Unavailable(
                    PlayerCompanyContextStatus.CompanyUnavailable);

            if (publisherCompanyId.Value != playerCompanyId ||
                isPlayer != true ||
                isDeveloper != true ||
                isPublisher != true)
            {
                return PlayerCompanyIdentityValidationResult.Unavailable(
                    PlayerCompanyContextStatus.IdentityMismatch);
            }

            return PlayerCompanyIdentityValidationResult.AvailableFor(playerCompanyId);
        }
    }
}
