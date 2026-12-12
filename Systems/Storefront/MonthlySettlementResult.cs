using System;

namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Immutable record representing the outcome of a monthly financial settlement cycle.
    /// Details the integer monetary amounts transferred via vanilla financial APIs
    /// and the fractional residuals retained for future cycles.
    /// </summary>
    public sealed class MonthlySettlementResult
    {
        /// <summary>In-game calendar month (1–12).</summary>
        public int Month { get; }

        /// <summary>In-game calendar year.</summary>
        public int Year { get; }

        /// <summary>Deterministic settlement cycle key (e.g. "settlement_y1980_m5").</summary>
        public string CycleKey { get; }

        /// <summary>Whether this settlement cycle was already processed previously.</summary>
        public bool IsDuplicate { get; }

        /// <summary>Total integer USD paid by the player for NPC storefront commissions (Category 25).</summary>
        public long TotalNpcFeesPaid { get; }

        /// <summary>Fractional USD residuals retained in pending NPC fees for future cycles.</summary>
        public decimal ResidualNpcFeesRetained { get; }

        /// <summary>Total integer USD credited to the player from third-party games on player storefronts (Category 1).</summary>
        public long TotalPlayerIncomeEarned { get; }

        /// <summary>Fractional USD residuals retained in pending player income for future cycles.</summary>
        public decimal ResidualPlayerIncomeRetained { get; }

        private MonthlySettlementResult(
            int month,
            int year,
            string cycleKey,
            bool isDuplicate,
            long totalNpcFeesPaid,
            decimal residualNpcFeesRetained,
            long totalPlayerIncomeEarned,
            decimal residualPlayerIncomeRetained)
        {
            Month = month;
            Year = year;
            CycleKey = cycleKey ?? string.Empty;
            IsDuplicate = isDuplicate;
            TotalNpcFeesPaid = totalNpcFeesPaid;
            ResidualNpcFeesRetained = residualNpcFeesRetained;
            TotalPlayerIncomeEarned = totalPlayerIncomeEarned;
            ResidualPlayerIncomeRetained = residualPlayerIncomeRetained;
        }

        /// <summary>Creates a result indicating the settlement cycle was already processed.</summary>
        public static MonthlySettlementResult Duplicate(int month, int year, string cycleKey) =>
            new MonthlySettlementResult(
                month: month,
                year: year,
                cycleKey: cycleKey,
                isDuplicate: true,
                totalNpcFeesPaid: 0L,
                residualNpcFeesRetained: 0m,
                totalPlayerIncomeEarned: 0L,
                residualPlayerIncomeRetained: 0m);

        /// <summary>Creates a successful settlement result.</summary>
        public static MonthlySettlementResult Success(
            int month,
            int year,
            string cycleKey,
            long totalNpcFeesPaid,
            decimal residualNpcFeesRetained,
            long totalPlayerIncomeEarned,
            decimal residualPlayerIncomeRetained) =>
            new MonthlySettlementResult(
                month: month,
                year: year,
                cycleKey: cycleKey,
                isDuplicate: false,
                totalNpcFeesPaid: totalNpcFeesPaid,
                residualNpcFeesRetained: residualNpcFeesRetained,
                totalPlayerIncomeEarned: totalPlayerIncomeEarned,
                residualPlayerIncomeRetained: residualPlayerIncomeRetained);

        public override string ToString()
        {
            if (IsDuplicate)
            {
                return $"MonthlySettlementResult [Duplicate: {CycleKey}]";
            }
            return $"MonthlySettlementResult [Cycle: {CycleKey}, Paid: ${TotalNpcFeesPaid:N0} (Res: ${ResidualNpcFeesRetained:F2}), Earned: ${TotalPlayerIncomeEarned:N0} (Res: ${ResidualPlayerIncomeRetained:F2})]";
        }
    }
}

