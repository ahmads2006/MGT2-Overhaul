using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Read-only record returned by <see cref="StorefrontManager.SimulateUserbaseGrowth"/>
    /// describing what changed for every storefront that was updated in this tick.
    /// </summary>
    public sealed class UserbaseGrowthResult
    {
        // ------------------------------------------------------------------ //
        // Per-storefront snapshot
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Immutable description of a single storefront's user-base change
        /// during one monthly growth tick.
        /// </summary>
        public sealed class StorefrontGrowthEntry
        {
            /// <summary>Storefront ID that was updated.</summary>
            public string StorefrontId { get; }

            /// <summary>Registered users before the tick.</summary>
            public long RegisteredBefore { get; }

            /// <summary>Registered users after the tick.</summary>
            public long RegisteredAfter { get; }

            /// <summary>Active users before the tick.</summary>
            public long ActiveBefore { get; }

            /// <summary>Active users after the tick.</summary>
            public long ActiveAfter { get; }

            /// <summary>Net change in registered users (can be negative for churn).</summary>
            public long RegistrationDelta => RegisteredAfter - RegisteredBefore;

            /// <summary>Net change in active users (can be negative for churn).</summary>
            public long ActiveDelta => ActiveAfter - ActiveBefore;

            internal StorefrontGrowthEntry(
                string storefrontId,
                long registeredBefore,
                long registeredAfter,
                long activeBefore,
                long activeAfter)
            {
                StorefrontId = storefrontId;
                RegisteredBefore = registeredBefore;
                RegisteredAfter = registeredAfter;
                ActiveBefore = activeBefore;
                ActiveAfter = activeAfter;
            }
        }

        // ------------------------------------------------------------------ //
        // Result fields
        // ------------------------------------------------------------------ //

        /// <summary>In-game month this tick was run for.</summary>
        public int Month { get; }

        /// <summary>In-game year this tick was run for.</summary>
        public int Year { get; }

        /// <summary>
        /// Per-storefront entries for every active storefront that was processed.
        /// </summary>
        public IReadOnlyList<StorefrontGrowthEntry> Entries { get; }

        /// <summary>Whether the tick was skipped (e.g. no active storefronts).</summary>
        public bool WasSkipped { get; }

        private UserbaseGrowthResult(
            int month,
            int year,
            IReadOnlyList<StorefrontGrowthEntry> entries,
            bool wasSkipped)
        {
            Month = month;
            Year = year;
            Entries = entries;
            WasSkipped = wasSkipped;
        }

        // ------------------------------------------------------------------ //
        // Factory methods
        // ------------------------------------------------------------------ //

        internal static UserbaseGrowthResult Skipped(int month, int year) =>
            new UserbaseGrowthResult(month, year, new List<StorefrontGrowthEntry>().AsReadOnly(), wasSkipped: true);

        internal static UserbaseGrowthResult Complete(
            int month,
            int year,
            List<StorefrontGrowthEntry> entries) =>
            new UserbaseGrowthResult(month, year, entries.AsReadOnly(), wasSkipped: false);
    }
}

