using System;

namespace MGT2_OverhaulMod.Systems.StockMarket.Models
{
    /// <summary>
    /// Represents an investor's equity position in a specific stock company.
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class StockHolding
    {
        /// <summary>
        /// Identifier of the company in which shares are held (matches in-game company ID).
        /// </summary>
        public int CompanyId { get; set; }

        /// <summary>
        /// Number of shares owned in this position. Must always be non-negative.
        /// </summary>
        public long Shares { get; set; }

        /// <summary>
        /// Optional average execution price per share (cost basis) in dollars.
        /// </summary>
        public decimal AverageCostBasis { get; set; }

        /// <summary>
        /// Parameterless constructor for serialization.
        /// </summary>
        public StockHolding()
        {
        }

        /// <summary>
        /// Creates a new stock holding position.
        /// </summary>
        public StockHolding(int companyId, long shares, decimal averageCostBasis = 0m)
        {
            if (companyId < 0)
                throw new ArgumentOutOfRangeException(nameof(companyId), "CompanyId cannot be negative.");
            if (shares < 0)
                throw new ArgumentOutOfRangeException(nameof(shares), "Shares cannot be negative.");

            CompanyId = companyId;
            Shares = shares;
            AverageCostBasis = Math.Max(0m, averageCostBasis);
        }

        /// <summary>
        /// Validates holding invariants.
        /// </summary>
        public bool IsValid(out string errorReason)
        {
            if (CompanyId < 0)
            {
                errorReason = $"Invalid CompanyId: {CompanyId} cannot be negative.";
                return false;
            }

            if (Shares < 0)
            {
                errorReason = $"Invalid share count: {Shares} cannot be negative.";
                return false;
            }

            errorReason = null;
            return true;
        }

        /// <summary>
        /// Creates an independent deep copy of this stock holding.
        /// </summary>
        public StockHolding Clone()
        {
            return new StockHolding(CompanyId, Shares, AverageCostBasis);
        }

        public override string ToString()
        {
            return $"StockHolding [Company: {CompanyId}, Shares: {Shares:N0}, CostBasis: ${AverageCostBasis:F2}]";
        }
    }
}

