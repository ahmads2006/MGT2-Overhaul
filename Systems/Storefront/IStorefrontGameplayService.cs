using MGT2_OverhaulMod.Systems.Storefront.Models;

namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Player-facing gameplay interaction contract for the Digital Storefront system.
    /// Connects storefront founding and management to actual in-game progression,
    /// validates player ownership, available operations, and rejects invalid actions.
    /// </summary>
    public interface IStorefrontGameplayService
    {
        /// <summary>
        /// Checks whether digital storefront features are currently unlocked in the active session
        /// (respecting vanilla milestone unlock #59 / February 2003).
        /// </summary>
        bool IsDigitalStorefrontUnlocked();

        /// <summary>
        /// Checks whether the player can currently found a primary digital storefront group.
        /// </summary>
        /// <param name="reason">Human-readable diagnostic reason if founding is not available.</param>
        /// <returns>True if founding is currently permitted; otherwise false.</returns>
        bool CanFoundPlayerStorefront(out string reason);

        /// <summary>
        /// Founds the player's primary storefront group and initial digital storefront.
        /// Rejects if digital storefronts are locked, if the player already owns a group,
        /// or if input parameters fail validation.
        /// </summary>
        StorefrontOperationResult<StorefrontGroup> FoundPlayerStorefront(
            string displayName,
            float commissionRate = 0.30f,
            int? foundedYear = null,
            int? foundedMonth = null,
            string customStorefrontId = null);

        /// <summary>
        /// Checks whether the player can currently create a subsidiary storefront.
        /// </summary>
        /// <param name="reason">Human-readable diagnostic reason if creation is not available.</param>
        /// <returns>True if creation is currently permitted; otherwise false.</returns>
        bool CanCreateSubsidiary(out string reason);

        /// <summary>
        /// Creates a new subsidiary storefront under the player's existing storefront group.
        /// Rejects if digital storefronts are locked, if the player has no primary group,
        /// or if input parameters fail validation.
        /// </summary>
        StorefrontOperationResult<Models.Storefront> CreatePlayerSubsidiary(
            string displayName,
            float commissionRate = 0.30f,
            int tierLevel = 1,
            int? foundedYear = null,
            int? foundedMonth = null,
            string customStorefrontId = null);

        /// <summary>
        /// Upgrades the platform tier of a player-owned storefront.
        /// Rejects if digital storefronts are locked, if the storefront is not owned by the player,
        /// or if the target tier is invalid or not an upgrade.
        /// </summary>
        StorefrontOperationResult<Models.Storefront> UpgradePlayerStorefrontTier(
            string storefrontId,
            int targetTierLevel);

        /// <summary>
        /// Opens or closes a player-owned storefront.
        /// Rejects if the storefront is not owned by the player.
        /// </summary>
        StorefrontOperationResult SetPlayerStorefrontActive(
            string storefrontId,
            bool isActive);

        /// <summary>
        /// Signs a distribution contract for a player game or player storefront.
        /// Rejects if digital storefronts are locked or if ownership authorization fails.
        /// </summary>
        StorefrontOperationResult<DistributionContract> SignPlayerContract(
            int gameId,
            string storefrontId,
            bool isExclusive = false,
            float commissionDiscount = 0f,
            int? signedYear = null,
            int? signedMonth = null,
            string customContractId = null);

        /// <summary>
        /// Terminates an active distribution contract associated with a player game or player storefront.
        /// Rejects if the player does not have authority over the contract.
        /// </summary>
        StorefrontOperationResult TerminatePlayerContract(string contractId);

        /// <summary>
        /// Checks whether a given storefront is owned by the player.
        /// </summary>
        bool IsPlayerOwnedStorefront(string storefrontId);

        /// <summary>
        /// Checks whether a given storefront group is owned by the player.
        /// </summary>
        bool IsPlayerOwnedGroup(string groupId);
    }
}

