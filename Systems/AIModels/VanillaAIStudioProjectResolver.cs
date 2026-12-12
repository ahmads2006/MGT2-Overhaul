using System;
using UnityEngine;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class VanillaAIStudioProjectResolver : IAIStudioProjectResolver
    {
        public AIStudioProjectResolution Resolve(int vanillaGameId)
        {
            if (vanillaGameId < 0)
                return Unverifiable(vanillaGameId);

            try
            {
                GameObject mainObject = GameObject.Find("Main");
                mainScript main = mainObject != null
                    ? mainObject.GetComponent<mainScript>()
                    : null;
                games gameRegistry = main != null ? main.games_ : null;
                gameScript[] gameScripts = gameRegistry != null
                    ? gameRegistry.arrayGamesScripts
                    : null;
                if (main == null || gameScripts == null)
                    return Unverifiable(vanillaGameId);

                gameScript match = null;
                foreach (gameScript game in gameScripts)
                {
                    if (game == null || game.myID != vanillaGameId)
                        continue;
                    if (match != null)
                        return Unverifiable(vanillaGameId);
                    match = game;
                }

                if (match == null)
                {
                    return new AIStudioProjectResolution(
                        vanillaGameId,
                        null,
                        AIStudioProjectStatus.Missing);
                }

                AIStudioProjectStatus status;
                if (match.inDevelopment && !match.isOnMarket)
                    status = AIStudioProjectStatus.InDevelopment;
                else if (!match.inDevelopment &&
                         (match.isOnMarket || match.weeksOnMarket > 0))
                    status = AIStudioProjectStatus.Released;
                else if (!match.inDevelopment && !match.isOnMarket)
                    status = AIStudioProjectStatus.Shelved;
                else
                    return Unverifiable(vanillaGameId);

                int? ownerCompanyId = match.developerID > 0 &&
                    match.developerID == main.myID &&
                    match.IsMyGame()
                    ? match.developerID
                    : (int?)null;

                return new AIStudioProjectResolution(
                    vanillaGameId,
                    ownerCompanyId,
                    status);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError(
                    $"[VanillaAIStudioProjectResolver] Could not verify vanilla game {vanillaGameId}: {ex}");
                return Unverifiable(vanillaGameId);
            }
        }

        private static AIStudioProjectResolution Unverifiable(int vanillaGameId)
        {
            return new AIStudioProjectResolution(
                vanillaGameId,
                null,
                AIStudioProjectStatus.Unverifiable);
        }
    }
}
