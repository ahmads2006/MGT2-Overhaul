namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Represents a geographic sales region.
    /// In the initial implementation all allocation is global; regional values
    /// are reserved for future expansion when per-region demand data becomes
    /// available from Assembly-CSharp.
    /// </summary>
    public enum RegionalMarket
    {
        /// <summary>Aggregate worldwide market (used for all allocation in initial implementation).</summary>
        Global = 0,

        /// <summary>North American regional market (reserved for future use).</summary>
        NorthAmerica = 1,

        /// <summary>European regional market (reserved for future use).</summary>
        Europe = 2,

        /// <summary>Asian regional market (reserved for future use).</summary>
        Asia = 3
    }
}

