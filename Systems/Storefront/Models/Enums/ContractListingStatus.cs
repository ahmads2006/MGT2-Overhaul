namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Lifecycle status of a game's distribution contract with a storefront.
    /// </summary>
    public enum ContractListingStatus
    {
        /// <summary>Contract is live; the game is available for sale on the storefront.</summary>
        Active = 0,

        /// <summary>The title has been removed from the storefront listing but the contract record is retained.</summary>
        Delisted = 1,

        /// <summary>The contract has been fully terminated and the title is no longer eligible for reinstatement.</summary>
        Terminated = 2
    }
}

