using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Persisted distribution contract between a game developer and a storefront.
    ///
    /// Exclusivity contract conflict policy
    /// -------------------------------------
    /// If two or more active exclusive contracts exist for the same <see cref="GameId"/>
    /// simultaneously, the system detects the conflict, logs a diagnostic warning, and
    /// does NOT apply exclusive priority to any of the conflicting contracts.
    /// Non-exclusive listings for that game proceed normally during conflict resolution.
    ///
    /// The <see cref="IsExclusivityWindowActive"/> method is a derived runtime check and
    /// is NOT persisted.
    /// </summary>
    public sealed class DistributionContract
    {
        // ------------------------------------------------------------------ //
        // Persisted properties
        // ------------------------------------------------------------------ //

        /// <summary>Stable unique identifier (UUID string).</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// Identifier of the game this contract covers.
        /// Corresponds to the vanilla game ID from Assembly-CSharp.
        /// </summary>
        public int GameId { get; set; } = 0;

        /// <summary>The storefront on which the game is listed.</summary>
        public string StorefrontId { get; set; } = string.Empty;

        /// <summary>The developer (owner) of the game. Corresponds to a vanilla developer ID.</summary>
        public int DeveloperId { get; set; } = 0;

        /// <summary>
        /// The commission rate the storefront charges on each sale.
        /// Must be in [0, 0.70] (0 % – 70 %).
        /// </summary>
        public float AgreedCommissionRate { get; set; } = 0.30f;

        /// <summary>Lifecycle status of this listing.</summary>
        public ContractListingStatus ListingStatus { get; set; } = ContractListingStatus.Active;

        /// <summary>Whether this contract grants exclusivity to this storefront for the game.</summary>
        public bool IsExclusiveContract { get; set; } = false;

        /// <summary>
        /// In-game year the exclusivity window ends (inclusive).
        /// Ignored if <see cref="IsExclusiveContract"/> is false.
        /// Must be >= <see cref="SignedYear"/> when exclusivity is active.
        /// </summary>
        public int ExclusivityEndYear { get; set; } = 0;

        /// <summary>
        /// In-game month the exclusivity window ends (1–12, inclusive).
        /// Ignored if <see cref="IsExclusiveContract"/> is false.
        /// </summary>
        public int ExclusivityEndMonth { get; set; } = 1;

        /// <summary>
        /// Upfront advance paid to the developer in exchange for exclusivity rights.
        /// 0 if the contract is not exclusive.
        /// Must be >= 0.
        /// </summary>
        public decimal UpfrontExclusivityAdvance { get; set; } = 0m;

        /// <summary>In-game year the contract was signed. Must be >= 1976.</summary>
        public int SignedYear { get; set; } = 1976;

        /// <summary>In-game month the contract was signed (1–12).</summary>
        public int SignedMonth { get; set; } = 1;

        // ------------------------------------------------------------------ //
        // Derived runtime method (NOT persisted)
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Returns <c>true</c> when the exclusivity window is currently active for the
        /// given in-game date.
        ///
        /// Rules:
        ///  - Returns <c>false</c> if <see cref="IsExclusiveContract"/> is false.
        ///  - Returns <c>false</c> if <see cref="ListingStatus"/> is not <see cref="ContractListingStatus.Active"/>.
        ///  - Returns <c>true</c> only when (year, month) &lt;= (ExclusivityEndYear, ExclusivityEndMonth).
        /// </summary>
        /// <param name="year">Current in-game year.</param>
        /// <param name="month">Current in-game month (1–12).</param>
        public bool IsExclusivityWindowActive(int year, int month)
        {
            if (!IsExclusiveContract) return false;
            if (ListingStatus != ContractListingStatus.Active) return false;

            // Compare as a composite ordinal: year * 12 + month
            int current = year * 12 + month;
            int end = ExclusivityEndYear * 12 + ExclusivityEndMonth;
            return current <= end;
        }

        // ------------------------------------------------------------------ //
        // Validation
        // ------------------------------------------------------------------ //

        /// <summary>Returns a list of human-readable validation errors; empty if valid.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            string ctx = $"DistributionContract({Id ?? "<null>"})";

            if (string.IsNullOrWhiteSpace(Id))
                errors.Add($"{ctx}: Id must not be null or empty.");

            if (string.IsNullOrWhiteSpace(StorefrontId))
                errors.Add($"{ctx}: StorefrontId must not be null or empty.");

            if (AgreedCommissionRate < 0f || AgreedCommissionRate > 0.70f)
                errors.Add($"{ctx}: AgreedCommissionRate must be in [0, 0.70]; got {AgreedCommissionRate}.");

            if (SignedYear < 1976)
                errors.Add($"{ctx}: SignedYear must be >= 1976; got {SignedYear}.");

            if (SignedMonth < 1 || SignedMonth > 12)
                errors.Add($"{ctx}: SignedMonth must be in [1, 12]; got {SignedMonth}.");

            if (UpfrontExclusivityAdvance < 0m)
                errors.Add($"{ctx}: UpfrontExclusivityAdvance must be >= 0.");

            if (IsExclusiveContract)
            {
                if (ExclusivityEndMonth < 1 || ExclusivityEndMonth > 12)
                    errors.Add($"{ctx}: ExclusivityEndMonth must be in [1, 12]; got {ExclusivityEndMonth}.");

                int signedOrdinal = SignedYear * 12 + SignedMonth;
                int endOrdinal = ExclusivityEndYear * 12 + ExclusivityEndMonth;
                if (endOrdinal < signedOrdinal)
                    errors.Add($"{ctx}: Exclusivity end date ({ExclusivityEndYear}-{ExclusivityEndMonth:D2}) must be >= signed date ({SignedYear}-{SignedMonth:D2}).");
            }

            return errors;
        }

        /// <inheritdoc />
        public override string ToString() =>
            $"DistributionContract(Id={Id}, GameId={GameId}, StorefrontId={StorefrontId}, Status={ListingStatus}, Exclusive={IsExclusiveContract})";
    }
}

