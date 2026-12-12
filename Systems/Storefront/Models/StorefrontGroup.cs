using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Groups a primary storefront, its subsidiaries, and shared server infrastructure
    /// under a single ownership entity.
    ///
    /// Ownership rules
    /// ---------------
    ///  - Exactly one primary storefront (referenced by <see cref="PrimaryStorefrontId"/>).
    ///  - Zero or more subsidiary storefronts listed in <see cref="SubsidiaryStorefrontIds"/>.
    ///  - One shared <see cref="ServerInfrastructure"/> (referenced by <see cref="InfrastructureId"/>).
    /// </summary>
    public sealed class StorefrontGroup
    {
        // ------------------------------------------------------------------ //
        // Persisted properties
        // ------------------------------------------------------------------ //

        /// <summary>Stable unique identifier (UUID string).</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// Vanilla developer ID of the player who owns this group.
        /// Corresponds to the developer ID assigned by Assembly-CSharp.
        /// </summary>
        public int OwnerDeveloperId { get; set; } = 0;

        /// <summary>
        /// The ID of the primary <see cref="Storefront"/> in this group.
        /// Must not be null or empty.
        /// </summary>
        public string PrimaryStorefrontId { get; set; } = string.Empty;

        /// <summary>
        /// IDs of subsidiary <see cref="Storefront"/> instances belonging to this group.
        /// May be empty if no subsidiaries have been created yet.
        /// </summary>
        public List<string> SubsidiaryStorefrontIds { get; set; } =
            new List<string>();

        /// <summary>
        /// ID of the <see cref="ServerInfrastructure"/> shared by all storefronts
        /// in this group.  Must not be null or empty.
        /// </summary>
        public string InfrastructureId { get; set; } = string.Empty;

        // ------------------------------------------------------------------ //
        // Validation
        // ------------------------------------------------------------------ //

        /// <summary>Returns a list of human-readable validation errors; empty if valid.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            string ctx = $"StorefrontGroup({Id ?? "<null>"})";

            if (string.IsNullOrWhiteSpace(Id))
                errors.Add($"{ctx}: Id must not be null or empty.");

            if (string.IsNullOrWhiteSpace(PrimaryStorefrontId))
                errors.Add($"{ctx}: PrimaryStorefrontId must not be null or empty.");

            if (string.IsNullOrWhiteSpace(InfrastructureId))
                errors.Add($"{ctx}: InfrastructureId must not be null or empty.");

            if (SubsidiaryStorefrontIds == null)
                errors.Add($"{ctx}: SubsidiaryStorefrontIds must not be null.");
            else
            {
                // Subsidiaries must not duplicate the primary storefront.
                if (SubsidiaryStorefrontIds.Contains(PrimaryStorefrontId))
                    errors.Add($"{ctx}: SubsidiaryStorefrontIds must not contain PrimaryStorefrontId ({PrimaryStorefrontId}).");

                // No duplicate IDs within the subsidiary list.
                var seen = new HashSet<string>();
                foreach (var sid in SubsidiaryStorefrontIds)
                {
                    if (string.IsNullOrWhiteSpace(sid))
                        errors.Add($"{ctx}: SubsidiaryStorefrontIds contains a null or empty entry.");
                    else if (!seen.Add(sid))
                        errors.Add($"{ctx}: SubsidiaryStorefrontIds contains duplicate entry '{sid}'.");
                }
            }

            return errors;
        }

        /// <inheritdoc />
        public override string ToString() =>
            $"StorefrontGroup(Id={Id}, Owner={OwnerDeveloperId}, Primary={PrimaryStorefrontId}, Subsidiaries={SubsidiaryStorefrontIds?.Count ?? 0})";
    }
}

