using System;
using System.Collections.Generic;
using MGT2_OverhaulMod.Core.Persistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Root persistence object for the Digital Storefronts system.
    /// Registered with <c>SaveManager</c> as <see cref="SaveKey"/> = "Storefront".
    ///
    /// Settlement sequence (financial safety)
    /// ----------------------------------------
    ///  1. Vanilla <c>SellGame()</c> completes — vanilla revenue credited to player.
    ///  2. StorefrontManager captures deltaOnline (after − before snapshot).
    ///  3. Allocation runs deterministically; commission fees are staged into
    ///     <see cref="PendingNpcCommissionFees"/>.
    ///  4. At end-of-month, staged fees are settled: player pays commissions via
    ///     <c>mS_.Pay()</c>, and the list is cleared.
    ///  If a save occurs between steps 3 and 4 the pending fees are persisted here
    ///  and settled correctly on next load.
    ///
    /// Validation
    /// ----------
    /// <see cref="Validate"/> performs referential-integrity checks across all
    /// collections; it does not modify any data.
    /// </summary>
    public sealed class StorefrontSaveData : IModSaveData
    {
        // ------------------------------------------------------------------ //
        // IModSaveData
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string SaveKey => "Storefront";

        // ------------------------------------------------------------------ //
        // Persisted properties
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Schema version for forward-compatibility detection.
        /// Current version: 1.
        /// </summary>
        public int Version { get; set; } = 1;

        /// <summary>
        /// The ID of the <see cref="StorefrontGroup"/> owned by the player.
        /// Null or empty for a fresh save (before the player launches a storefront).
        /// </summary>
        public string PlayerGroupId { get; set; } = null;

        /// <summary>All storefront groups (player and NPC) indexed by group ID.</summary>
        public Dictionary<string, StorefrontGroup> Groups { get; set; } =
            new Dictionary<string, StorefrontGroup>();

        /// <summary>All storefronts (player and NPC) indexed by storefront ID.</summary>
        public Dictionary<string, Storefront> Storefronts { get; set; } =
            new Dictionary<string, Storefront>();

        /// <summary>All server infrastructure records indexed by infrastructure ID.</summary>
        public Dictionary<string, ServerInfrastructure> Infrastructures { get; set; } =
            new Dictionary<string, ServerInfrastructure>();

        /// <summary>All distribution contracts indexed by contract ID.</summary>
        public Dictionary<string, DistributionContract> Contracts { get; set; } =
            new Dictionary<string, DistributionContract>();

        /// <summary>
        /// Commission fees staged during the current month's allocation but not yet
        /// settled (paid to NPC storefronts or deducted from player earnings).
        /// Keyed by contract ID.
        /// Cleared to zero after each successful end-of-month settlement.
        /// </summary>
        public Dictionary<string, decimal> PendingNpcCommissionFees { get; set; } =
            new Dictionary<string, decimal>();

        /// <summary>
        /// Platform commission income earned from third-party games on player storefronts staged during the current month
        /// but not yet settled (credited to player cash). Keyed by contract ID.
        /// Cleared to zero after each successful end-of-month settlement.
        /// </summary>
        public Dictionary<string, decimal> PendingPlayerCommissionIncome { get; set; } =
            new Dictionary<string, decimal>();

        /// <summary>
        /// Deterministic cycle keys of processed monthly financial settlements to guarantee
        /// idempotency and prevent duplicate monthly payouts/deductions across ticks and save/load.
        /// Format: "settlement_y{year}_m{month}".
        /// </summary>
        public HashSet<string> ProcessedSettlementCycles { get; set; } =
            new HashSet<string>();

        /// <summary>
        /// Deterministic cycle keys of processed digital sales events to guarantee
        /// idempotency and prevent duplicate sales allocations across game ticks and save/load.
        /// Format: "game_{gameId}_y{year}_m{month}_w{weekNumber}".
        /// </summary>
        public HashSet<string> ProcessedSalesCycles { get; set; } =
            new HashSet<string>();

        /// <summary>
        /// Unique IDs of games whose market release has been detected and recorded by the storefront system.
        /// </summary>
        public HashSet<int> ReleasedGameIds { get; set; } =
            new HashSet<int>();

        /// <summary>
        /// Cumulative digital units allocated to each storefront across all games. Keyed by StorefrontId.
        /// </summary>
        public Dictionary<string, long> StorefrontDigitalSalesTotals { get; set; } =
            new Dictionary<string, long>();

        /// <summary>
        /// Cumulative gross digital revenue allocated to each storefront across all games. Keyed by StorefrontId.
        /// </summary>
        public Dictionary<string, decimal> StorefrontDigitalRevenueTotals { get; set; } =
            new Dictionary<string, decimal>();

        /// <summary>
        /// Snapshot of each storefront's <c>CumulativeDigitalDownloads</c> at the END of
        /// the previous monthly growth tick. Used by <c>SimulateUserbaseGrowth</c> to compute
        /// the delta downloads for the current month.
        /// Keyed by StorefrontId.  Missing keys (new storefronts) default to 0.
        /// </summary>
        public Dictionary<string, long> LastMonthCumulativeDownloads { get; set; } =
            new Dictionary<string, long>();

        /// <summary>
        /// Deterministic cycle keys of processed storefront competition simulations to guarantee
        /// idempotency and prevent duplicate user migration across ticks and save/load.
        /// Format: "competition_y{year}_m{month}".
        /// </summary>
        public HashSet<string> ProcessedCompetitionCycles { get; set; } =
            new HashSet<string>();

        /// <summary>
        /// Cumulative users gained by each storefront through migration from competitors.
        /// Keyed by StorefrontId.
        /// </summary>
        public Dictionary<string, long> StorefrontMigrationGains { get; set; } =
            new Dictionary<string, long>();

        /// <summary>
        /// Cumulative users lost by each storefront through migration to competitors.
        /// Keyed by StorefrontId.
        /// </summary>
        public Dictionary<string, long> StorefrontMigrationLosses { get; set; } =
            new Dictionary<string, long>();

        // ------------------------------------------------------------------ //
        // IModSaveData — serialization
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public JToken SaveData()
        {
            return JToken.Parse(JsonConvert.SerializeObject(this));
        }

        /// <inheritdoc />
        public void LoadData(JToken data)
        {
            if (data == null) { ResetState(); return; }

            try
            {
                var loaded = data.ToObject<StorefrontSaveData>();
                if (loaded == null) { ResetState(); return; }

                Version = loaded.Version;
                PlayerGroupId = loaded.PlayerGroupId;
                Groups = loaded.Groups ?? new Dictionary<string, StorefrontGroup>();
                Storefronts = loaded.Storefronts ?? new Dictionary<string, Storefront>();
                Infrastructures = loaded.Infrastructures ?? new Dictionary<string, ServerInfrastructure>();
                Contracts = loaded.Contracts ?? new Dictionary<string, DistributionContract>();
                PendingNpcCommissionFees = loaded.PendingNpcCommissionFees ?? new Dictionary<string, decimal>();
                PendingPlayerCommissionIncome = loaded.PendingPlayerCommissionIncome ?? new Dictionary<string, decimal>();
                ProcessedSettlementCycles = loaded.ProcessedSettlementCycles ?? new HashSet<string>();
                ProcessedSalesCycles = loaded.ProcessedSalesCycles ?? new HashSet<string>();
                ReleasedGameIds = loaded.ReleasedGameIds ?? new HashSet<int>();
                StorefrontDigitalSalesTotals = loaded.StorefrontDigitalSalesTotals ?? new Dictionary<string, long>();
                StorefrontDigitalRevenueTotals = loaded.StorefrontDigitalRevenueTotals ?? new Dictionary<string, decimal>();
                LastMonthCumulativeDownloads = loaded.LastMonthCumulativeDownloads ?? new Dictionary<string, long>();
                ProcessedCompetitionCycles = loaded.ProcessedCompetitionCycles ?? new HashSet<string>();
                StorefrontMigrationGains = loaded.StorefrontMigrationGains ?? new Dictionary<string, long>();
                StorefrontMigrationLosses = loaded.StorefrontMigrationLosses ?? new Dictionary<string, long>();
            }
            catch
            {
                ResetState();
                throw;
            }
        }

        /// <inheritdoc />
        public void ResetState()
        {
            PlayerGroupId = null;
            Groups = new Dictionary<string, StorefrontGroup>();
            Storefronts = new Dictionary<string, Storefront>();
            Infrastructures = new Dictionary<string, ServerInfrastructure>();
            Contracts = new Dictionary<string, DistributionContract>();
            PendingNpcCommissionFees = new Dictionary<string, decimal>();
            PendingPlayerCommissionIncome = new Dictionary<string, decimal>();
            ProcessedSettlementCycles = new HashSet<string>();
            ProcessedSalesCycles = new HashSet<string>();
            ReleasedGameIds = new HashSet<int>();
            StorefrontDigitalSalesTotals = new Dictionary<string, long>();
            StorefrontDigitalRevenueTotals = new Dictionary<string, decimal>();
            LastMonthCumulativeDownloads = new Dictionary<string, long>();
            ProcessedCompetitionCycles = new HashSet<string>();
            StorefrontMigrationGains = new Dictionary<string, long>();
            StorefrontMigrationLosses = new Dictionary<string, long>();
        }

        // ------------------------------------------------------------------ //
        // Convenience serialization helpers (used by tests and diagnostics)
        // ------------------------------------------------------------------ //

        /// <summary>Serialises this instance to a JSON string (indented).</summary>
        public string Serialize() => JsonConvert.SerializeObject(this, Formatting.Indented);

        /// <summary>Rehydrates state from a JSON string previously produced by <see cref="Serialize"/>.</summary>
        public void Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("Cannot deserialize null or empty JSON.", nameof(json));

            LoadData(JToken.Parse(json));
        }

        // ------------------------------------------------------------------ //
        // Factory helpers
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Returns a clean default instance suitable for a brand-new game session.
        /// </summary>
        public static StorefrontSaveData CreateDefault() =>
            new StorefrontSaveData
            {
                Version = 1,
                PlayerGroupId = null
            };

        /// <summary>
        /// Returns a clean default instance suitable when loading a save file
        /// that pre-dates the Storefront system (legacy save compatibility).
        /// Functionally identical to <see cref="CreateDefault"/>; the distinction
        /// is semantic for future migration hooks.
        /// </summary>
        public static StorefrontSaveData CreateForLegacySave() => CreateDefault();

        // ------------------------------------------------------------------ //
        // Validation
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Performs full referential-integrity validation across all collections.
        /// Does not modify any data.
        /// </summary>
        /// <returns>A list of human-readable error messages; empty if valid.</returns>
        public List<string> Validate()
        {
            var errors = new List<string>();

            // PlayerGroupId must reference an existing group (when set).
            if (!string.IsNullOrEmpty(PlayerGroupId) && !Groups.ContainsKey(PlayerGroupId))
                errors.Add($"StorefrontSaveData: PlayerGroupId '{PlayerGroupId}' not found in Groups.");

            // Validate each group and its cross-references.
            foreach (var kv in Groups)
            {
                string gid = kv.Key;
                var group = kv.Value;
                if (group == null) { errors.Add($"StorefrontSaveData: Groups['{gid}'] is null."); continue; }
                errors.AddRange(group.Validate());

                if (!Storefronts.ContainsKey(group.PrimaryStorefrontId))
                    errors.Add($"StorefrontGroup({gid}): PrimaryStorefrontId '{group.PrimaryStorefrontId}' not found in Storefronts.");

                if (!Infrastructures.ContainsKey(group.InfrastructureId))
                    errors.Add($"StorefrontGroup({gid}): InfrastructureId '{group.InfrastructureId}' not found in Infrastructures.");

                foreach (var sid in group.SubsidiaryStorefrontIds ?? new List<string>())
                    if (!Storefronts.ContainsKey(sid))
                        errors.Add($"StorefrontGroup({gid}): SubsidiaryStorefrontId '{sid}' not found in Storefronts.");
            }

            // Validate each storefront.
            foreach (var kv in Storefronts)
            {
                string sfid = kv.Key;
                var sf = kv.Value;
                if (sf == null) { errors.Add($"StorefrontSaveData: Storefronts['{sfid}'] is null."); continue; }
                errors.AddRange(sf.Validate());

                if (!Groups.ContainsKey(sf.GroupId))
                    errors.Add($"Storefront({sfid}): GroupId '{sf.GroupId}' not found in Groups.");

                foreach (var cid in sf.ActiveDistributionContractIds ?? new List<string>())
                    if (!Contracts.ContainsKey(cid))
                        errors.Add($"Storefront({sfid}): ActiveDistributionContractId '{cid}' not found in Contracts.");
            }

            // Validate each infrastructure record.
            foreach (var kv in Infrastructures)
            {
                string iid = kv.Key;
                var infra = kv.Value;
                if (infra == null) { errors.Add($"StorefrontSaveData: Infrastructures['{iid}'] is null."); continue; }
                errors.AddRange(infra.Validate());

                if (!Groups.ContainsKey(infra.GroupId))
                    errors.Add($"ServerInfrastructure({iid}): GroupId '{infra.GroupId}' not found in Groups.");
            }

            // Validate each contract.
            foreach (var kv in Contracts)
            {
                string cid = kv.Key;
                var contract = kv.Value;
                if (contract == null) { errors.Add($"StorefrontSaveData: Contracts['{cid}'] is null."); continue; }
                errors.AddRange(contract.Validate());

                if (!Storefronts.ContainsKey(contract.StorefrontId))
                    errors.Add($"DistributionContract({cid}): StorefrontId '{contract.StorefrontId}' not found in Storefronts.");
            }

            // Pending fees must reference known contracts.
            foreach (var kv in PendingNpcCommissionFees)
            {
                string cid = kv.Key;
                decimal fee = kv.Value;
                if (!Contracts.ContainsKey(cid))
                    errors.Add($"StorefrontSaveData: PendingNpcCommissionFees key '{cid}' not found in Contracts.");
                if (fee < 0m)
                    errors.Add($"StorefrontSaveData: PendingNpcCommissionFees['{cid}'] must be >= 0; got {fee}.");
            }

            // Pending player income must reference known contracts.
            foreach (var kv in PendingPlayerCommissionIncome)
            {
                string cid = kv.Key;
                decimal income = kv.Value;
                if (!Contracts.ContainsKey(cid))
                    errors.Add($"StorefrontSaveData: PendingPlayerCommissionIncome key '{cid}' not found in Contracts.");
                if (income < 0m)
                    errors.Add($"StorefrontSaveData: PendingPlayerCommissionIncome['{cid}'] must be >= 0; got {income}.");
            }

            // Migration gains and losses must be non-negative.
            foreach (var kv in StorefrontMigrationGains)
            {
                if (kv.Value < 0)
                    errors.Add($"StorefrontSaveData: StorefrontMigrationGains['{kv.Key}'] must be >= 0; got {kv.Value}.");
            }

            foreach (var kv in StorefrontMigrationLosses)
            {
                if (kv.Value < 0)
                    errors.Add($"StorefrontSaveData: StorefrontMigrationLosses['{kv.Key}'] must be >= 0; got {kv.Value}.");
            }

            return errors;
        }
    }
}

