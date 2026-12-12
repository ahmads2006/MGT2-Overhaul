using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Persisted user-base snapshot for a single <see cref="RegionalMarket"/>.
    /// All counts represent the state at the end of the most recent monthly tick.
    /// </summary>
    public sealed class StorefrontUserbase
    {
        // ------------------------------------------------------------------ //
        // Persisted properties
        // ------------------------------------------------------------------ //

        /// <summary>The market region this user-base snapshot covers.</summary>
        public RegionalMarket Region { get; set; } = RegionalMarket.Global;

        /// <summary>
        /// Total accounts that have ever registered on this storefront in the region.
        /// Must be >= 0.
        /// </summary>
        public long RegisteredUsers { get; set; } = 0L;

        /// <summary>
        /// Monthly-active users (MAU) in the region.
        /// Must be in [0, <see cref="RegisteredUsers"/>].
        /// </summary>
        public long ActiveUsers { get; set; } = 0L;

        /// <summary>
        /// User loyalty score in [0, 1].
        /// 0 = fully disloyal (likely to migrate), 1 = fully loyal.
        /// </summary>
        public float Loyalty { get; set; } = 0.5f;

        /// <summary>
        /// Cumulative digital downloads attributed to this storefront in this region
        /// since the storefront was founded.  Must be >= 0.
        /// </summary>
        public long CumulativeDigitalDownloads { get; set; } = 0L;

        // ------------------------------------------------------------------ //
        // Validation
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Validates all constraints.
        /// </summary>
        /// <returns>A list of human-readable error messages; empty if valid.</returns>
        public List<string> Validate()
        {
            var errors = new List<string>();

            if (RegisteredUsers < 0)
                errors.Add($"StorefrontUserbase({Region}): RegisteredUsers must be >= 0.");

            if (ActiveUsers < 0)
                errors.Add($"StorefrontUserbase({Region}): ActiveUsers must be >= 0.");

            if (ActiveUsers > RegisteredUsers)
                errors.Add($"StorefrontUserbase({Region}): ActiveUsers ({ActiveUsers}) cannot exceed RegisteredUsers ({RegisteredUsers}).");

            if (Loyalty < 0f || Loyalty > 1f)
                errors.Add($"StorefrontUserbase({Region}): Loyalty must be in [0, 1]; got {Loyalty}.");

            if (CumulativeDigitalDownloads < 0)
                errors.Add($"StorefrontUserbase({Region}): CumulativeDigitalDownloads must be >= 0.");

            return errors;
        }

        /// <inheritdoc />
        public override string ToString() =>
            $"StorefrontUserbase(Region={Region}, Registered={RegisteredUsers}, Active={ActiveUsers}, Loyalty={Loyalty:F2})";
    }
}

