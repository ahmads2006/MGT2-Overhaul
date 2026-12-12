using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// A single digital storefront — either player-owned (primary or subsidiary)
    /// or an NPC competitor.
    ///
    /// Tier association
    /// ----------------
    /// <see cref="TierLevel"/> is persisted as a plain int.  The full tier
    /// definition is resolved at runtime by calling <see cref="GetTier"/>, which
    /// delegates to <see cref="StorefrontTier.Get(int)"/>.  If the stored level
    /// does not map to a known tier the raw integer is preserved and Tier 1 is
    /// returned as a safe fallback — the persisted value is never silently
    /// overwritten.
    /// </summary>
    public sealed class Storefront
    {
        // ------------------------------------------------------------------ //
        // Persisted properties
        // ------------------------------------------------------------------ //

        /// <summary>Stable unique identifier (UUID string).</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>The <see cref="StorefrontGroup"/> this storefront belongs to.</summary>
        public string GroupId { get; set; } = string.Empty;

        /// <summary>Player-facing display name of the storefront.</summary>
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>Ownership category of the storefront.</summary>
        public StorefrontType Type { get; set; } = StorefrontType.PlayerPrimary;

        /// <summary>
        /// Persisted tier level integer.  Resolve the full definition via
        /// <see cref="GetTier"/>; do not read <see cref="StorefrontTier"/>
        /// properties directly from this field.
        /// </summary>
        public int TierLevel { get; set; } = 1;

        /// <summary>In-game year this storefront was founded. Must be >= 1976.</summary>
        public int FoundedYear { get; set; } = 1976;

        /// <summary>In-game month this storefront was founded (1–12).</summary>
        public int FoundedMonth { get; set; } = 1;

        /// <summary>
        /// Commission rate charged to developers on each sale.
        /// Must be in [0, 0.70] (0 % – 70 %).
        /// </summary>
        public float CommissionRate { get; set; } = 0.30f;

        /// <summary>
        /// Overall storefront reputation score in [0, 100].
        /// Influences user acquisition, loyalty, and allocation attractiveness.
        /// </summary>
        public float Reputation { get; set; } = 50f;

        /// <summary>Whether the storefront is currently open for business.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// Per-region user-base snapshots.  Keyed by <see cref="RegionalMarket"/> integer value
        /// for JSON serialisation compatibility.
        /// </summary>
        public Dictionary<int, StorefrontUserbase> RegionalUsers { get; set; } =
            new Dictionary<int, StorefrontUserbase>();

        /// <summary>
        /// IDs of currently active <see cref="DistributionContract"/> records
        /// associated with this storefront.
        /// </summary>
        public List<string> ActiveDistributionContractIds { get; set; } =
            new List<string>();

        // ------------------------------------------------------------------ //
        // Derived runtime helpers (NOT persisted)
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Resolves the <see cref="StorefrontTier"/> definition for the current
        /// <see cref="TierLevel"/>.  Falls back to Tier 1 if the level is unknown.
        /// </summary>
        public StorefrontTier GetTier() => StorefrontTier.Get(TierLevel);

        // ------------------------------------------------------------------ //
        // Validation
        // ------------------------------------------------------------------ //

        /// <summary>Returns a list of human-readable validation errors; empty if valid.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            string ctx = $"Storefront({Id ?? "<null>"})";

            if (string.IsNullOrWhiteSpace(Id))
                errors.Add($"{ctx}: Id must not be null or empty.");

            if (string.IsNullOrWhiteSpace(GroupId))
                errors.Add($"{ctx}: GroupId must not be null or empty.");

            if (string.IsNullOrWhiteSpace(DisplayName))
                errors.Add($"{ctx}: DisplayName must not be null or empty.");

            if (CommissionRate < 0f || CommissionRate > 0.70f)
                errors.Add($"{ctx}: CommissionRate must be in [0, 0.70]; got {CommissionRate}.");

            if (Reputation < 0f || Reputation > 100f)
                errors.Add($"{ctx}: Reputation must be in [0, 100]; got {Reputation}.");

            if (FoundedYear < 1976)
                errors.Add($"{ctx}: FoundedYear must be >= 1976; got {FoundedYear}.");

            if (FoundedMonth < 1 || FoundedMonth > 12)
                errors.Add($"{ctx}: FoundedMonth must be in [1, 12]; got {FoundedMonth}.");

            if (RegionalUsers == null)
                errors.Add($"{ctx}: RegionalUsers must not be null.");
            else
                foreach (var kv in RegionalUsers)
                {
                    if (kv.Value == null)
                        errors.Add($"{ctx}: RegionalUsers[{kv.Key}] must not be null.");
                    else
                        errors.AddRange(kv.Value.Validate());
                }

            if (ActiveDistributionContractIds == null)
                errors.Add($"{ctx}: ActiveDistributionContractIds must not be null.");

            return errors;
        }

        /// <inheritdoc />
        public override string ToString() =>
            $"Storefront(Id={Id}, Name={DisplayName}, Tier={TierLevel}, Active={IsActive}, Rep={Reputation:F1})";
    }
}

