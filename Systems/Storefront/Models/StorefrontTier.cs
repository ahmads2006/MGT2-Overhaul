using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Static, read-only registry of storefront tier definitions.
    /// Tier definitions are NOT persisted — they are hard-coded configuration
    /// loaded once at startup.  Save data stores only the <see cref="TierLevel"/>
    /// integer; the full definition is resolved at runtime via <see cref="Get"/>.
    /// </summary>
    public sealed class StorefrontTier
    {
        // ------------------------------------------------------------------ //
        // Static registry
        // ------------------------------------------------------------------ //

        private static readonly Dictionary<int, StorefrontTier> _registry =
            new Dictionary<int, StorefrontTier>();

        /// <summary>All registered tier definitions, keyed by <see cref="Level"/>.</summary>
        public static IReadOnlyDictionary<int, StorefrontTier> All =>
            new ReadOnlyDictionary<int, StorefrontTier>(_registry);

        static StorefrontTier()
        {
            Register(new StorefrontTier(
                level: 1,
                name: "Indie Launcher",
                monthlyMaintenanceCost: 500m,
                compressionEfficiency: 0.60f,
                attractivenessBonus: 0.00f));

            Register(new StorefrontTier(
                level: 2,
                name: "Regional Platform",
                monthlyMaintenanceCost: 2_500m,
                compressionEfficiency: 0.70f,
                attractivenessBonus: 0.05f));

            Register(new StorefrontTier(
                level: 3,
                name: "Global Marketplace",
                monthlyMaintenanceCost: 10_000m,
                compressionEfficiency: 0.80f,
                attractivenessBonus: 0.15f));

            Register(new StorefrontTier(
                level: 4,
                name: "Digital Distribution Leader",
                monthlyMaintenanceCost: 50_000m,
                compressionEfficiency: 0.90f,
                attractivenessBonus: 0.30f));

            Register(new StorefrontTier(
                level: 5,
                name: "Dominant Platform",
                monthlyMaintenanceCost: 200_000m,
                compressionEfficiency: 1.00f,
                attractivenessBonus: 0.50f));
        }

        private static void Register(StorefrontTier tier)
        {
            if (tier == null) throw new ArgumentNullException(nameof(tier));
            _registry[tier.Level] = tier;
        }

        /// <summary>
        /// Returns the <see cref="StorefrontTier"/> for the specified level.
        /// If <paramref name="level"/> is not a known tier, returns Tier 1 as a
        /// safe fallback — the raw integer is preserved in
        /// <see cref="Storefront.TierLevel"/> and is NOT overwritten.
        /// </summary>
        /// <param name="level">The tier level integer to resolve.</param>
        /// <returns>The matching tier, or Tier 1 if unknown.</returns>
        public static StorefrontTier Get(int level)
        {
            if (_registry.TryGetValue(level, out var tier))
                return tier;

            // Unknown tier — fall back to Tier 1 without modifying the stored value.
            return _registry[1];
        }

        // ------------------------------------------------------------------ //
        // Instance properties
        // ------------------------------------------------------------------ //

        /// <summary>Stable numeric identifier for this tier (1–5, extensible).</summary>
        public int Level { get; }

        /// <summary>Human-readable display name shown in the UI.</summary>
        public string Name { get; }

        /// <summary>
        /// Fixed monthly maintenance cost in USD that applies regardless of
        /// server infrastructure or hosting contracts.
        /// </summary>
        public decimal MonthlyMaintenanceCost { get; }

        /// <summary>
        /// CDN compression efficiency factor (0–1).  Higher values reduce the
        /// effective GB of monthly transfer consumed per download.
        /// </summary>
        public float CompressionEfficiency { get; }

        /// <summary>
        /// Flat attractiveness bonus added to the storefront's weighted score
        /// during digital-sales allocation (0 = no bonus, 0.5 = +50 pp).
        /// </summary>
        public float AttractivenessBonus { get; }

        // ------------------------------------------------------------------ //
        // Constructor (private — instantiation only via static registry)
        // ------------------------------------------------------------------ //

        private StorefrontTier(
            int level,
            string name,
            decimal monthlyMaintenanceCost,
            float compressionEfficiency,
            float attractivenessBonus)
        {
            if (level < 1) throw new ArgumentOutOfRangeException(nameof(level), "Level must be >= 1.");
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name must not be empty.", nameof(name));
            if (monthlyMaintenanceCost < 0m)
                throw new ArgumentOutOfRangeException(nameof(monthlyMaintenanceCost), "Monthly maintenance cost must be >= 0.");
            if (compressionEfficiency < 0f || compressionEfficiency > 1f)
                throw new ArgumentOutOfRangeException(nameof(compressionEfficiency), "Compression efficiency must be in [0, 1].");
            if (attractivenessBonus < 0f)
                throw new ArgumentOutOfRangeException(nameof(attractivenessBonus), "Attractiveness bonus must be >= 0.");

            Level = level;
            Name = name;
            MonthlyMaintenanceCost = monthlyMaintenanceCost;
            CompressionEfficiency = compressionEfficiency;
            AttractivenessBonus = attractivenessBonus;
        }

        /// <inheritdoc />
        public override string ToString() =>
            $"StorefrontTier(Level={Level}, Name={Name})";
    }
}

