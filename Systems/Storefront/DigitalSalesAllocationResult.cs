using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Immutable record representing the outcome of a digital sales allocation cycle for a game.
    /// Captures newly detected digital units, the distribution across participating storefronts,
    /// exclusivity flags, and conservation check results.
    /// </summary>
    public sealed class DigitalSalesAllocationResult
    {
        /// <summary>Unique numeric identifier of the game.</summary>
        public int GameId { get; }

        /// <summary>Newly detected digital software units from the vanilla game delta.</summary>
        public long DigitalUnitsSold { get; }

        /// <summary>Total digital units successfully allocated to registered active storefronts.</summary>
        public long TotalAllocatedUnits { get; }

        /// <summary>Digital units left unmanaged by the mod system (e.g. no active eligible store listings).</summary>
        public long UnmanagedUnits { get; }

        /// <summary>Digital retail price per unit in USD.</summary>
        public int RetailPrice { get; }

        /// <summary>Total gross digital revenue (DigitalUnitsSold * RetailPrice).</summary>
        public decimal GrossDigitalRevenue { get; }

        /// <summary>Reporting week number (weeks on market).</summary>
        public int WeekNumber { get; }

        /// <summary>In-game calendar year.</summary>
        public int Year { get; }

        /// <summary>In-game calendar month (1–12).</summary>
        public int Month { get; }

        /// <summary>Deterministic sales cycle key used for idempotency.</summary>
        public string CycleKey { get; }

        /// <summary>Whether allocation was handled by a single active exclusive distribution contract.</summary>
        public bool WasExclusive { get; }

        /// <summary>Whether two or more conflicting exclusive contracts were detected (voiding exclusive priority).</summary>
        public bool HadExclusivityConflict { get; }

        /// <summary>Whether this sales cycle was already processed previously (duplicate callback ignored).</summary>
        public bool IsDuplicate { get; }

        /// <summary>Allocated digital software units mapped by Storefront ID.</summary>
        public IReadOnlyDictionary<string, long> AllocatedUnitsByStorefront { get; }

        /// <summary>Gross digital revenue in USD mapped by Storefront ID.</summary>
        public IReadOnlyDictionary<string, decimal> GrossRevenueByStorefront { get; }

        private DigitalSalesAllocationResult(
            int gameId,
            long digitalUnitsSold,
            long totalAllocatedUnits,
            long unmanagedUnits,
            int retailPrice,
            decimal grossDigitalRevenue,
            int weekNumber,
            int year,
            int month,
            string cycleKey,
            bool wasExclusive,
            bool hadExclusivityConflict,
            bool isDuplicate,
            IDictionary<string, long> unitsByStorefront,
            IDictionary<string, decimal> revenueByStorefront)
        {
            GameId = gameId;
            DigitalUnitsSold = digitalUnitsSold;
            TotalAllocatedUnits = totalAllocatedUnits;
            UnmanagedUnits = unmanagedUnits;
            RetailPrice = retailPrice;
            GrossDigitalRevenue = grossDigitalRevenue;
            WeekNumber = weekNumber;
            Year = year;
            Month = month;
            CycleKey = cycleKey ?? string.Empty;
            WasExclusive = wasExclusive;
            HadExclusivityConflict = hadExclusivityConflict;
            IsDuplicate = isDuplicate;

            AllocatedUnitsByStorefront = new ReadOnlyDictionary<string, long>(
                unitsByStorefront ?? new Dictionary<string, long>());
            GrossRevenueByStorefront = new ReadOnlyDictionary<string, decimal>(
                revenueByStorefront ?? new Dictionary<string, decimal>());
        }

        /// <summary>Creates a result indicating the sales cycle was already processed (duplicate detection).</summary>
        public static DigitalSalesAllocationResult Duplicate(int gameId, int weekNumber, int year, int month, string cycleKey) =>
            new DigitalSalesAllocationResult(
                gameId: gameId,
                digitalUnitsSold: 0L,
                totalAllocatedUnits: 0L,
                unmanagedUnits: 0L,
                retailPrice: 0,
                grossDigitalRevenue: 0m,
                weekNumber: weekNumber,
                year: year,
                month: month,
                cycleKey: cycleKey,
                wasExclusive: false,
                hadExclusivityConflict: false,
                isDuplicate: true,
                unitsByStorefront: null,
                revenueByStorefront: null);

        /// <summary>Creates a result for an observation with zero or negative delta (no digital sales occurred).</summary>
        public static DigitalSalesAllocationResult NoSales(int gameId, int weekNumber, int year, int month, string cycleKey) =>
            new DigitalSalesAllocationResult(
                gameId: gameId,
                digitalUnitsSold: 0L,
                totalAllocatedUnits: 0L,
                unmanagedUnits: 0L,
                retailPrice: 0,
                grossDigitalRevenue: 0m,
                weekNumber: weekNumber,
                year: year,
                month: month,
                cycleKey: cycleKey,
                wasExclusive: false,
                hadExclusivityConflict: false,
                isDuplicate: false,
                unitsByStorefront: null,
                revenueByStorefront: null);

        /// <summary>Creates a result where digital sales occurred but no eligible storefront listings exist.</summary>
        public static DigitalSalesAllocationResult Unmanaged(
            int gameId,
            long digitalUnitsSold,
            int retailPrice,
            int weekNumber,
            int year,
            int month,
            string cycleKey) =>
            new DigitalSalesAllocationResult(
                gameId: gameId,
                digitalUnitsSold: digitalUnitsSold,
                totalAllocatedUnits: 0L,
                unmanagedUnits: digitalUnitsSold,
                retailPrice: retailPrice,
                grossDigitalRevenue: digitalUnitsSold * retailPrice,
                weekNumber: weekNumber,
                year: year,
                month: month,
                cycleKey: cycleKey,
                wasExclusive: false,
                hadExclusivityConflict: false,
                isDuplicate: false,
                unitsByStorefront: null,
                revenueByStorefront: null);

        /// <summary>Creates a successful allocation result with distributed storefront units.</summary>
        public static DigitalSalesAllocationResult Success(
            int gameId,
            long digitalUnitsSold,
            int retailPrice,
            int weekNumber,
            int year,
            int month,
            string cycleKey,
            bool wasExclusive,
            bool hadExclusivityConflict,
            IDictionary<string, long> unitsByStorefront,
            IDictionary<string, decimal> revenueByStorefront)
        {
            long totalAllocated = unitsByStorefront?.Values.Sum() ?? 0L;
            long unmanaged = Math.Max(0L, digitalUnitsSold - totalAllocated);

            return new DigitalSalesAllocationResult(
                gameId: gameId,
                digitalUnitsSold: digitalUnitsSold,
                totalAllocatedUnits: totalAllocated,
                unmanagedUnits: unmanaged,
                retailPrice: retailPrice,
                grossDigitalRevenue: digitalUnitsSold * retailPrice,
                weekNumber: weekNumber,
                year: year,
                month: month,
                cycleKey: cycleKey,
                wasExclusive: wasExclusive,
                hadExclusivityConflict: hadExclusivityConflict,
                isDuplicate: false,
                unitsByStorefront: unitsByStorefront,
                revenueByStorefront: revenueByStorefront);
        }

        public override string ToString() =>
            $"DigitalSalesAllocationResult [Game: {GameId}, Units: {DigitalUnitsSold}, Allocated: {TotalAllocatedUnits}, Unmanaged: {UnmanagedUnits}, Exclusive: {WasExclusive}, Dup: {IsDuplicate}]";
    }
}

