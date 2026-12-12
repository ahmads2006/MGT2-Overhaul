using System;
using UnityEngine;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public static class VanillaPlayerCompanyIdentityResolver
    {
        public static PlayerCompanyIdentityValidationResult Resolve()
        {
            try
            {
                GameObject mainObject = GameObject.Find("Main");
                mainScript main = mainObject != null ? mainObject.GetComponent<mainScript>() : null;
                if (main == null)
                {
                    return PlayerCompanyIdentityValidationResult.Unavailable(
                        PlayerCompanyContextStatus.CompanyUnavailable);
                }

                if (main.myID <= 0)
                {
                    return PlayerCompanyIdentityValidator.Validate(
                        main.myID,
                        null,
                        null,
                        null,
                        null);
                }

                if (main.myPubS_ == null)
                    main.FindMyPublisherScript();

                publisherScript publisher = main.myPubS_;
                if (publisher == null)
                {
                    return PlayerCompanyIdentityValidationResult.Unavailable(
                        PlayerCompanyContextStatus.CompanyUnavailable);
                }

                return PlayerCompanyIdentityValidator.Validate(
                    main.myID,
                    publisher.myID,
                    publisher.isPlayer,
                    publisher.developer,
                    publisher.publisher);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[VanillaPlayerCompanyIdentityResolver] Could not resolve player company identity: {ex}");
                return PlayerCompanyIdentityValidationResult.Unavailable(
                    PlayerCompanyContextStatus.CompanyUnavailable);
            }
        }
    }
}
