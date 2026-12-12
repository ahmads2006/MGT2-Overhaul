using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.StockMarket.Dividends
{
    /// <summary>
    /// Financial quote estimating the feasibility, costs, and investor payouts for a proposed dividend distribution.
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class DividendQuote
    {
        /// <summary>Identifier of the issuing company.</summary>
        public int CompanyId { get; set; }

        /// <summary>Corporate name of the issuing company.</summary>
        public string CompanyName { get; set; } = string.Empty;

        /// <summary>Current treasury cash balance available in company reserves.</summary>
        public long AvailableTreasuryCash { get; set; }

        /// <summary>Total qualifying shares held by all registered shareholders.</summary>
        public long TotalInvestorShares { get; set; }

        /// <summary>Proposed dividend payout per qualifying share in USD.</summary>
        public decimal DividendPerShare { get; set; }

        /// <summary>Total capital required to pay all eligible shareholders in full.</summary>
        public long TotalRequiredCapital { get; set; }

        /// <summary>Remaining treasury cash balance after the dividend is fully distributed.</summary>
        public long ProjectedRemainingTreasury => AvailableTreasuryCash - TotalRequiredCapital;

        /// <summary>Total number of eligible shareholders who will receive a payout.</summary>
        public int EligibleShareholdersCount { get; set; }

        /// <summary>Projected dividend payout per investor ID.</summary>
        public Dictionary<int, long> EstimatedInvestorPayouts { get; set; } = new Dictionary<int, long>();

        /// <summary>Whether all eligibility and capital requirements are met to distribute.</summary>
        public bool CanDistribute { get; set; }

        /// <summary>Explanation if the dividend distribution cannot proceed.</summary>
        public string ReasonCannotDistribute { get; set; } = string.Empty;

        public override string ToString()
        {
            string status = CanDistribute ? "ELIGIBLE" : $"INELIGIBLE: {ReasonCannotDistribute}";
            return $"DividendQuote [Company: {CompanyId} '{CompanyName}', Rate: ${DividendPerShare:F2}/share, Total: ${TotalRequiredCapital:N0}, Shareholders: {EligibleShareholdersCount} | {status}]";
        }
    }
}

