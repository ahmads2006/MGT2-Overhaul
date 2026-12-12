namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Identifies the ownership category of a digital storefront.
    /// </summary>
    public enum StorefrontType
    {
        /// <summary>The primary storefront owned directly by the player's group.</summary>
        PlayerPrimary = 0,

        /// <summary>A subsidiary storefront created under the player's group.</summary>
        PlayerSubsidiary = 1,

        /// <summary>An NPC-controlled competing storefront.</summary>
        NpcCompetitor = 2
    }
}

