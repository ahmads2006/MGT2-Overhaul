using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.StockMarket.Models
{
    /// <summary>
    /// Represents an investor's complete equity portfolio containing all their stock holdings.
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class SharePortfolio
    {
        /// <summary>
        /// Unique identifier of the investor (e.g. 0 for player, or company ID for NPC/corporate investor).
        /// </summary>
        public int InvestorId { get; set; }

        /// <summary>
        /// Human-readable display name of the investor for logging and UI.
        /// </summary>
        public string InvestorName { get; set; } = string.Empty;

        /// <summary>
        /// Map of stock holdings indexed by CompanyId. Guarantees no duplicate holdings for the same company.
        /// </summary>
        public Dictionary<int, StockHolding> Holdings { get; set; } = new Dictionary<int, StockHolding>();

        /// <summary>
        /// Cumulative dividends received by this investor across all companies.
        /// </summary>
        public long TotalDividendsReceived { get; set; } = 0L;

        /// <summary>
        /// Parameterless constructor for serialization.
        /// </summary>
        public SharePortfolio()
        {
        }

        /// <summary>
        /// Creates a new portfolio for an investor.
        /// </summary>
        public SharePortfolio(int investorId, string investorName = "")
        {
            if (investorId < 0)
                throw new ArgumentOutOfRangeException(nameof(investorId), "InvestorId cannot be negative.");

            InvestorId = investorId;
            InvestorName = investorName ?? string.Empty;
        }

        /// <summary>
        /// Gets the number of shares owned in the specified company (0 if none held).
        /// </summary>
        public long GetShares(int companyId)
        {
            if (Holdings.TryGetValue(companyId, out var holding))
                return holding.Shares;
            return 0L;
        }

        /// <summary>
        /// Checks whether the portfolio holds any shares in the given company.
        /// </summary>
        public bool HasHolding(int companyId)
        {
            return Holdings.TryGetValue(companyId, out var holding) && holding.Shares > 0;
        }

        /// <summary>
        /// Retrieves the holding object for the company, or null if none exists.
        /// </summary>
        public StockHolding GetHolding(int companyId)
        {
            Holdings.TryGetValue(companyId, out var holding);
            return holding;
        }

        /// <summary>
        /// Sets the exact share count for a company holding. If shares are 0, removes the holding.
        /// Prevents negative shares.
        /// </summary>
        public void SetShares(int companyId, long shares, decimal costBasis = 0m)
        {
            if (companyId < 0)
                throw new ArgumentOutOfRangeException(nameof(companyId), "CompanyId cannot be negative.");
            if (shares < 0)
                throw new ArgumentOutOfRangeException(nameof(shares), "Shares cannot be negative.");

            if (shares == 0L)
            {
                Holdings.Remove(companyId);
                return;
            }

            if (Holdings.TryGetValue(companyId, out var existing))
            {
                existing.Shares = shares;
                if (costBasis > 0m)
                    existing.AverageCostBasis = costBasis;
            }
            else
            {
                Holdings[companyId] = new StockHolding(companyId, shares, costBasis);
            }
        }

        /// <summary>
        /// Adds shares to the company holding.
        /// </summary>
        public void AddShares(int companyId, long sharesToAdd, decimal costBasis = 0m)
        {
            if (companyId < 0)
                throw new ArgumentOutOfRangeException(nameof(companyId), "CompanyId cannot be negative.");
            if (sharesToAdd < 0)
                throw new ArgumentOutOfRangeException(nameof(sharesToAdd), "Shares to add cannot be negative.");

            if (sharesToAdd == 0L)
                return;

            if (Holdings.TryGetValue(companyId, out var existing))
            {
                checked
                {
                    if (costBasis > 0m && (existing.Shares + sharesToAdd) > 0L)
                    {
                        decimal totalCost = (existing.Shares * existing.AverageCostBasis) + (sharesToAdd * costBasis);
                        existing.AverageCostBasis = Math.Round(totalCost / (existing.Shares + sharesToAdd), 2);
                    }
                    existing.Shares += sharesToAdd;
                }
            }
            else
            {
                Holdings[companyId] = new StockHolding(companyId, sharesToAdd, costBasis);
            }
        }

        /// <summary>
        /// Removes shares from the company holding. If balance reaches 0, removes the holding.
        /// Throws InvalidOperationException if removing more shares than currently owned.
        /// </summary>
        public void RemoveShares(int companyId, long sharesToRemove)
        {
            if (companyId < 0)
                throw new ArgumentOutOfRangeException(nameof(companyId), "CompanyId cannot be negative.");
            if (sharesToRemove < 0)
                throw new ArgumentOutOfRangeException(nameof(sharesToRemove), "Shares to remove cannot be negative.");

            if (sharesToRemove == 0L)
                return;

            if (!Holdings.TryGetValue(companyId, out var existing) || existing.Shares < sharesToRemove)
            {
                long current = existing?.Shares ?? 0L;
                throw new InvalidOperationException($"Cannot remove {sharesToRemove:N0} shares for company {companyId}: current holding is only {current:N0}.");
            }

            existing.Shares -= sharesToRemove;
            if (existing.Shares == 0L)
            {
                Holdings.Remove(companyId);
            }
        }

        /// <summary>
        /// Validates that all holdings within the portfolio satisfy invariants.
        /// </summary>
        public bool IsValid(out string errorReason)
        {
            if (InvestorId < 0)
            {
                errorReason = $"Invalid InvestorId: {InvestorId} cannot be negative.";
                return false;
            }

            foreach (var kvp in Holdings)
            {
                if (kvp.Key != kvp.Value.CompanyId)
                {
                    errorReason = $"Key mismatch in portfolio {InvestorId}: key {kvp.Key} does not match holding CompanyId {kvp.Value.CompanyId}.";
                    return false;
                }

                if (!kvp.Value.IsValid(out var holdingError))
                {
                    errorReason = $"Invalid holding in portfolio {InvestorId} for company {kvp.Key}: {holdingError}";
                    return false;
                }
            }

            errorReason = null;
            return true;
        }

        /// <summary>
        /// Creates an independent deep copy of this portfolio, cloning all underlying holdings.
        /// </summary>
        public SharePortfolio Clone()
        {
            var copy = new SharePortfolio(InvestorId, InvestorName)
            {
                TotalDividendsReceived = TotalDividendsReceived
            };
            foreach (var kvp in Holdings)
            {
                copy.Holdings[kvp.Key] = kvp.Value.Clone();
            }
            return copy;
        }

        public override string ToString()
        {
            return $"SharePortfolio [Investor: {InvestorId} '{InvestorName}', Positions: {Holdings.Count}]";
        }
    }
}

