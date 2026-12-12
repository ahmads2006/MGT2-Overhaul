namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Describes the service tier of a rented cloud-hosting provider.
    /// Determines bandwidth commitment, overage rates, and base monthly fee.
    /// </summary>
    public enum HostingProviderTier
    {
        /// <summary>Low-cost shared hosting. Higher overage rates, limited committed bandwidth.</summary>
        BudgetCloud = 0,

        /// <summary>Standard dedicated cloud tier. Balanced cost and bandwidth commitment.</summary>
        StandardTier = 1,

        /// <summary>Premium enterprise cloud. Highest commitment, lowest overage rate per GB.</summary>
        EnterpriseCloud = 2
    }
}

