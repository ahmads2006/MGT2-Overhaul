using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MGT2_OverhaulMod.Systems.StockMarket.Dividends
{
    /// <summary>
    /// Details the outcome of a processed corporate dividend distribution.
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class DividendDistributionResult
    {
        /// <summary>Whether the dividend distribution completed successfully.</summary>
        public bool Success { get; }

        /// <summary>Diagnostic error reason if Success is false.</summary>
        public string ErrorMessage { get; }

        /// <summary>Identifier of the distributing company.</summary>
        public int CompanyId { get; }

        /// <summary>Effective dividend payout rate per qualifying share in USD.</summary>
        public decimal DividendPerShare { get; }

        /// <summary>Total capital deducted from company treasury and paid out to shareholders.</summary>
        public long TotalDistributed { get; }

        /// <summary>Remaining treasury cash balance after distribution.</summary>
        public long RemainingTreasuryCash { get; }

        /// <summary>Number of shareholders who received dividend payments.</summary>
        public int ShareholdersPaidCount { get; }

        /// <summary>Calendar year of distribution.</summary>
        public int Year { get; }

        /// <summary>Calendar month (1-12) of distribution.</summary>
        public int Month { get; }

        /// <summary>Deterministic idempotency cycle key recorded in save data.</summary>
        public string CycleKey { get; }

        /// <summary>Per-investor dividend payout amounts.</summary>
        public IReadOnlyDictionary<int, long> InvestorPayouts { get; }

        private DividendDistributionResult(
            bool success,
            string errorMessage,
            int companyId,
            decimal dividendPerShare,
            long totalDistributed,
            long remainingTreasuryCash,
            int shareholdersPaidCount,
            int year,
            int month,
            string cycleKey,
            IReadOnlyDictionary<int, long> investorPayouts)
        {
            Success = success;
            ErrorMessage = errorMessage ?? string.Empty;
            CompanyId = companyId;
            DividendPerShare = dividendPerShare;
            TotalDistributed = totalDistributed;
            RemainingTreasuryCash = remainingTreasuryCash;
            ShareholdersPaidCount = shareholdersPaidCount;
            Year = year;
            Month = month;
            CycleKey = cycleKey ?? string.Empty;
            var payoutSnapshot = new Dictionary<int, long>();
            if (investorPayouts != null)
            {
                foreach (var payout in investorPayouts)
                    payoutSnapshot.Add(payout.Key, payout.Value);
            }
            InvestorPayouts = new ReadOnlyDictionary<int, long>(payoutSnapshot);
        }

        public static DividendDistributionResult Ok(
            int companyId,
            decimal dividendPerShare,
            long totalDistributed,
            long remainingTreasuryCash,
            int shareholdersPaidCount,
            int year,
            int month,
            string cycleKey,
            IReadOnlyDictionary<int, long> investorPayouts)
        {
            return new DividendDistributionResult(
                true,
                null,
                companyId,
                dividendPerShare,
                totalDistributed,
                remainingTreasuryCash,
                shareholdersPaidCount,
                year,
                month,
                cycleKey,
                investorPayouts);
        }

        public static DividendDistributionResult Fail(string errorReason)
        {
            return new DividendDistributionResult(
                false,
                errorReason,
                0,
                0m,
                0L,
                0L,
                0,
                0,
                0,
                null,
                null);
        }

        public override string ToString()
        {
            if (!Success)
                return $"DividendDistributionResult [FAILED: {ErrorMessage}]";

            return $"DividendDistributionResult [SUCCESS: Company {CompanyId}, Distributed ${TotalDistributed:N0} (${DividendPerShare:F2}/share) to {ShareholdersPaidCount} holders, Treasury remaining: ${RemainingTreasuryCash:N0} ({Year}/{Month:D2})]";
        }
    }
}
