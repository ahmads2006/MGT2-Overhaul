using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;

namespace MGT2_OverhaulMod.Systems.StockMarket.Trading
{
    /// <summary>
    /// Financial quote estimating the capital raised, fees, and eligibility for an Initial Public Offering (IPO).
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class IpoQuote
    {
        /// <summary>Target company identifier.</summary>
        public int CompanyId { get; set; }

        /// <summary>Corporate name of the company.</summary>
        public string CompanyName { get; set; } = string.Empty;

        /// <summary>Stock ticker symbol.</summary>
        public string TickerSymbol { get; set; } = string.Empty;

        /// <summary>Current listing status prior to IPO.</summary>
        public StockListingStatus CurrentListingStatus { get; set; } = StockListingStatus.Unlisted;

        /// <summary>Total authorized shares.</summary>
        public long TotalShares { get; set; }

        /// <summary>Shares already allocated to existing founding shareholders.</summary>
        public long AllocatedShares { get; set; }

        /// <summary>Float shares currently in circulation prior to IPO.</summary>
        public long CurrentFloatShares { get; set; }

        /// <summary>Authorized unissued treasury shares available for IPO issuance.</summary>
        public long UnallocatedShares { get; set; }

        /// <summary>Number of treasury shares offered in this IPO.</summary>
        public long OfferedShares { get; set; }

        /// <summary>Offering price per share in USD.</summary>
        public decimal OfferingPrice { get; set; }

        /// <summary>Gross capital raised before underwriting expenses (OfferedShares * OfferingPrice).</summary>
        public decimal GrossProceeds => OfferedShares * OfferingPrice;

        /// <summary>Investment banking and underwriting fee rate (e.g. 0.05 for 5%).</summary>
        public decimal UnderwritingFeeRate { get; set; }

        /// <summary>Total investment banking and listing fee in USD.</summary>
        public decimal UnderwritingFee { get; set; }

        /// <summary>Net corporate capital credited to company treasury (GrossProceeds - UnderwritingFee).</summary>
        public decimal NetProceeds => GrossProceeds - UnderwritingFee;

        /// <summary>Whether all pre-conditions are satisfied to execute the IPO.</summary>
        public bool CanLaunch { get; set; }

        /// <summary>Explanation if the IPO cannot be launched.</summary>
        public string ReasonCannotLaunch { get; set; } = string.Empty;

        public override string ToString()
        {
            string status = CanLaunch ? "ELIGIBLE" : $"INELIGIBLE: {ReasonCannotLaunch}";
            return $"IpoQuote [Company: {CompanyId} '{TickerSymbol}', Offering: {OfferedShares:N0} shares @ ${OfferingPrice:F2} | Gross: ${GrossProceeds:N0}, Fee: ${UnderwritingFee:N0}, Net: ${NetProceeds:N0} | {status}]";
        }
    }
}

