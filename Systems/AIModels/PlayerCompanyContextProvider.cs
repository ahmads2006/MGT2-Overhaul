using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class PlayerCompanyContextProvider : IPlayerCompanyContextProvider
    {
        private readonly Func<bool> _gameReady;
        private readonly Func<PlayerCompanyIdentityValidationResult> _companyResolver;
        private readonly Func<Guid?> _campaignIdResolver;

        public PlayerCompanyContextProvider(
            Func<bool> gameReady,
            Func<PlayerCompanyIdentityValidationResult> companyResolver,
            Func<Guid?> campaignIdResolver)
        {
            _gameReady = gameReady ?? throw new ArgumentNullException(nameof(gameReady));
            _companyResolver = companyResolver ?? throw new ArgumentNullException(nameof(companyResolver));
            _campaignIdResolver = campaignIdResolver ?? throw new ArgumentNullException(nameof(campaignIdResolver));
        }

        public PlayerCompanyContextResult Resolve()
        {
            try
            {
                if (!_gameReady())
                    return PlayerCompanyContextResult.Unavailable(PlayerCompanyContextStatus.GameNotReady);

                Guid? campaignId = _campaignIdResolver();
                if (!campaignId.HasValue || campaignId.Value == Guid.Empty)
                    return PlayerCompanyContextResult.Unavailable(PlayerCompanyContextStatus.CampaignUnknown);

                PlayerCompanyIdentityValidationResult company = _companyResolver();
                if (company == null)
                    return PlayerCompanyContextResult.Unavailable(PlayerCompanyContextStatus.CompanyUnavailable);

                if (!company.IsAvailable)
                    return PlayerCompanyContextResult.Unavailable(company.Status);

                if (!company.CompanyId.HasValue || company.CompanyId.Value <= 0)
                    return PlayerCompanyContextResult.Unavailable(PlayerCompanyContextStatus.IdentityMismatch);

                return PlayerCompanyContextResult.AvailableFor(campaignId.Value, company.CompanyId.Value);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[PlayerCompanyContextProvider] Could not resolve player company context: {ex}");
                return PlayerCompanyContextResult.Unavailable(PlayerCompanyContextStatus.CompanyUnavailable);
            }
        }
    }
}
