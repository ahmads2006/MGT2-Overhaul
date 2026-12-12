using System.Collections.Generic;
using MGT2_OverhaulMod.Systems.Storefront.Models;

namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Read-only record returned by <see cref="StorefrontManager.SimulateStorefrontCompetition"/>
    /// describing user migrations between storefronts during one monthly competition tick.
    /// </summary>
    public sealed class StorefrontCompetitionResult
    {
        // ------------------------------------------------------------------ //
        // Nested records
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Immutable snapshot of a single storefront's userbase migration in a specific region.
        /// </summary>
        public sealed class StorefrontMigrationEntry
        {
            /// <summary>Storefront ID that was evaluated.</summary>
            public string StorefrontId { get; }

            /// <summary>The regional market in which this migration occurred.</summary>
            public RegionalMarket Region { get; }

            /// <summary>Registered users before the migration tick.</summary>
            public long RegisteredBefore { get; }

            /// <summary>Registered users after the migration tick.</summary>
            public long RegisteredAfter { get; }

            /// <summary>Total users gained by migrating from other storefronts.</summary>
            public long MigratedIn { get; }

            /// <summary>Total users lost by migrating to other storefronts.</summary>
            public long MigratedOut { get; }

            /// <summary>Net change in registered users due to migration (MigratedIn - MigratedOut).</summary>
            public long NetMigration => RegisteredAfter - RegisteredBefore;

            /// <summary>Active users before the migration tick.</summary>
            public long ActiveBefore { get; }

            /// <summary>Active users after the migration tick.</summary>
            public long ActiveAfter { get; }

            /// <summary>Calculated attractiveness score of this storefront.</summary>
            public double Attractiveness { get; }

            /// <summary>Whether this storefront was active at the time of competition.</summary>
            public bool IsActive { get; }

            internal StorefrontMigrationEntry(
                string storefrontId,
                RegionalMarket region,
                long registeredBefore,
                long registeredAfter,
                long migratedIn,
                long migratedOut,
                long activeBefore,
                long activeAfter,
                double attractiveness,
                bool isActive)
            {
                StorefrontId = storefrontId;
                Region = region;
                RegisteredBefore = registeredBefore;
                RegisteredAfter = registeredAfter;
                MigratedIn = migratedIn;
                MigratedOut = migratedOut;
                ActiveBefore = activeBefore;
                ActiveAfter = activeAfter;
                Attractiveness = attractiveness;
                IsActive = isActive;
            }
        }

        /// <summary>
        /// Immutable record of a specific user migration flow from a source storefront to a target storefront.
        /// </summary>
        public sealed class MigrationTransfer
        {
            /// <summary>Storefront ID that lost users.</summary>
            public string SourceStorefrontId { get; }

            /// <summary>Storefront ID that gained users.</summary>
            public string TargetStorefrontId { get; }

            /// <summary>The regional market in which this transfer occurred.</summary>
            public RegionalMarket Region { get; }

            /// <summary>Number of users transferred.</summary>
            public long UsersMigrated { get; }

            internal MigrationTransfer(
                string sourceStorefrontId,
                string targetStorefrontId,
                RegionalMarket region,
                long usersMigrated)
            {
                SourceStorefrontId = sourceStorefrontId;
                TargetStorefrontId = targetStorefrontId;
                Region = region;
                UsersMigrated = usersMigrated;
            }
        }

        // ------------------------------------------------------------------ //
        // Result properties
        // ------------------------------------------------------------------ //

        /// <summary>In-game month this competition tick was run for.</summary>
        public int Month { get; }

        /// <summary>In-game year this competition tick was run for.</summary>
        public int Year { get; }

        /// <summary>Deterministic cycle key for idempotency tracking.</summary>
        public string CycleKey { get; }

        /// <summary>Whether this simulation was skipped because it was already executed this cycle.</summary>
        public bool IsDuplicate { get; }

        /// <summary>Whether the simulation was skipped (e.g. no competing storefronts).</summary>
        public bool WasSkipped { get; }

        /// <summary>Total users who migrated between storefronts across all regions in this tick.</summary>
        public long TotalUsersMigrated { get; }

        /// <summary>Per-storefront snapshots for all evaluated storefronts.</summary>
        public IReadOnlyList<StorefrontMigrationEntry> Entries { get; }

        /// <summary>Detailed list of all migration transfers executed during this tick.</summary>
        public IReadOnlyList<MigrationTransfer> Transfers { get; }

        private StorefrontCompetitionResult(
            int month,
            int year,
            string cycleKey,
            bool isDuplicate,
            bool wasSkipped,
            long totalUsersMigrated,
            IReadOnlyList<StorefrontMigrationEntry> entries,
            IReadOnlyList<MigrationTransfer> transfers)
        {
            Month = month;
            Year = year;
            CycleKey = cycleKey;
            IsDuplicate = isDuplicate;
            WasSkipped = wasSkipped;
            TotalUsersMigrated = totalUsersMigrated;
            Entries = entries;
            Transfers = transfers;
        }

        // ------------------------------------------------------------------ //
        // Factory methods
        // ------------------------------------------------------------------ //

        internal static StorefrontCompetitionResult Duplicate(int month, int year, string cycleKey) =>
            new StorefrontCompetitionResult(
                month,
                year,
                cycleKey,
                isDuplicate: true,
                wasSkipped: true,
                totalUsersMigrated: 0L,
                entries: new List<StorefrontMigrationEntry>().AsReadOnly(),
                transfers: new List<MigrationTransfer>().AsReadOnly());

        internal static StorefrontCompetitionResult Skipped(int month, int year, string cycleKey) =>
            new StorefrontCompetitionResult(
                month,
                year,
                cycleKey,
                isDuplicate: false,
                wasSkipped: true,
                totalUsersMigrated: 0L,
                entries: new List<StorefrontMigrationEntry>().AsReadOnly(),
                transfers: new List<MigrationTransfer>().AsReadOnly());

        internal static StorefrontCompetitionResult Complete(
            int month,
            int year,
            string cycleKey,
            List<StorefrontMigrationEntry> entries,
            List<MigrationTransfer> transfers)
        {
            long totalMigrated = 0L;
            if (transfers != null)
            {
                foreach (var t in transfers)
                    totalMigrated += t.UsersMigrated;
            }

            return new StorefrontCompetitionResult(
                month,
                year,
                cycleKey,
                isDuplicate: false,
                wasSkipped: false,
                totalUsersMigrated: totalMigrated,
                entries: entries.AsReadOnly(),
                transfers: transfers.AsReadOnly());
        }
    }
}

