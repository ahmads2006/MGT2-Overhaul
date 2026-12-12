using System;
using System.Globalization;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public static class AIModelOwnershipValidator
    {
        public static bool IsOwnedBy(AIModel model, PlayerCompanyContextResult context)
        {
            if (model == null || context == null || !context.IsAvailable ||
                !context.CampaignId.HasValue || !context.CompanyId.HasValue)
            {
                return false;
            }

            return IsOwnedBy(
                model.CampaignId,
                model.OwnerCompanyId,
                context);
        }

        public static bool IsOwnedBy(
            string campaignId,
            string ownerCompanyId,
            PlayerCompanyContextResult context)
        {
            if (context == null || !context.IsAvailable ||
                !context.CampaignId.HasValue || !context.CompanyId.HasValue ||
                !Guid.TryParseExact(campaignId, "D", out Guid modelCampaignId) ||
                !int.TryParse(ownerCompanyId, NumberStyles.None, CultureInfo.InvariantCulture, out int modelCompanyId))
            {
                return false;
            }

            return modelCampaignId == context.CampaignId.Value &&
                   modelCompanyId == context.CompanyId.Value;
        }
    }
}
