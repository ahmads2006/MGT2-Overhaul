namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Describes the hardware tier of a player-owned physical server unit.
    /// Higher tiers provide greater bandwidth capacity at higher purchase and maintenance cost.
    /// </summary>
    public enum ServerTier
    {
        /// <summary>Entry-level 1U rack-mounted server. Low cost, modest bandwidth.</summary>
        RackUnit = 0,

        /// <summary>Mid-range blade server chassis. Moderate cost, good bandwidth density.</summary>
        BladeServer = 1,

        /// <summary>Enterprise data-center rack unit. High cost, maximum bandwidth capacity.</summary>
        DataCenterUnit = 2
    }
}

