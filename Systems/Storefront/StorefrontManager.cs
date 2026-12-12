using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.Storefront.Models;
using Newtonsoft.Json.Linq;
using static MGT2_OverhaulMod.Systems.Storefront.DigitalSalesAllocationResult;
using static MGT2_OverhaulMod.Systems.Storefront.UserbaseGrowthResult;
using static MGT2_OverhaulMod.Systems.Storefront.VanillaProgressionService;

namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Central manager for the Digital Storefronts system.
    /// Implements <see cref="IModSystem"/> for lifecycle coordination and
    /// <see cref="IModSaveData"/> for isolated sidecar persistence.
    ///
    /// Responsibilities:
    ///  - Maintains the authoritative <see cref="StorefrontSaveData"/> domain state.
    ///  - Provides atomic, validated operations for player groups, primary storefronts,
    ///    subsidiaries, shared infrastructure, and distribution contracts.
    ///  - Ensures strict referential integrity across all entities.
    ///  - Rejects invalid operations with descriptive results without partially mutating state.
    ///  - Preserves persistent state across save/load/new-game transitions.
    /// </summary>
    public class StorefrontManager : IModSystem, IModSaveData, IStorefrontGameplayService
    {
        private readonly object _lock = new object();
        private readonly List<IDisposable> _eventSubscriptions = new List<IDisposable>();
        private StorefrontSaveData _data = StorefrontSaveData.CreateDefault();
        private bool _isInitialized;

        // ------------------------------------------------------------------ //
        // IModSystem Properties
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string Id => "Storefront.Manager";

        /// <inheritdoc />
        public string Name => "Digital Storefronts Manager";

        /// <inheritdoc />
        public int Priority => 0;

        // ------------------------------------------------------------------ //
        // IModSaveData Properties
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string SaveKey => "Storefront";

        // ------------------------------------------------------------------ //
        // State Accessors
        // ------------------------------------------------------------------ //

        /// <summary>Whether <see cref="Initialize"/> has completed.</summary>
        public bool IsInitialized
        {
            get { lock (_lock) { return _isInitialized; } }
        }

        /// <summary>
        /// ID of the player's <see cref="StorefrontGroup"/>, or null if not yet founded.
        /// </summary>
        public string PlayerGroupId
        {
            get { lock (_lock) { return _data.PlayerGroupId; } }
        }

        /// <summary>
        /// Returns a snapshot of the raw save data model for testing or read-only inspection.
        /// </summary>
        public StorefrontSaveData RawData
        {
            get { lock (_lock) { return _data; } }
        }

        /// <summary>
        /// Service abstraction for interacting with vanilla financial ledger and player identity.
        /// Defaults to <see cref="VanillaFinancialService"/>. Can be substituted for unit testing.
        /// </summary>
        public IFinancialService FinancialService { get; set; } = new VanillaFinancialService();

        /// <summary>
        /// Service abstraction for querying in-game milestone unlocks and progression dates.
        /// Defaults to <see cref="VanillaProgressionService"/>. Can be substituted for unit testing.
        /// </summary>
        public IProgressionService ProgressionService { get; set; } = new VanillaProgressionService();

        /// <summary>
        /// When enabled, low-level manager operations (<see cref="CreatePlayerGroup"/> and
        /// <see cref="CreateSubsidiaryStorefront"/>) strictly enforce in-game progression rules
        /// (rejecting pre-2003 founding dates). Disabled by default on the low-level manager API
        /// for backwards compatibility with existing domain test suites.
        /// Note: Gameplay service methods (<see cref="FoundPlayerStorefront"/>, etc.) always
        /// enforce progression regardless of this flag.
        /// </summary>
        public bool EnforceProgression { get; set; } = false;

        /// <summary>
        /// Resolves the vanilla developer ID belonging to the human player.
        /// Checks the active player group first, falling back to <see cref="FinancialService"/>.
        /// </summary>
        public int GetPlayerDeveloperId()
        {
            lock (_lock)
            {
                if (!string.IsNullOrEmpty(_data.PlayerGroupId) &&
                    _data.Groups.TryGetValue(_data.PlayerGroupId, out var group) &&
                    group != null)
                {
                    return group.OwnerDeveloperId;
                }
                return FinancialService?.GetPlayerDeveloperId() ?? 1;
            }
        }

        /// <summary>Returns the current staged NPC commission fee for a contract in USD.</summary>
        public decimal GetPendingNpcFee(string contractId)
        {
            lock (_lock)
            {
                if (string.IsNullOrEmpty(contractId)) return 0m;
                return _data.PendingNpcCommissionFees.TryGetValue(contractId, out var fee) ? fee : 0m;
            }
        }

        /// <summary>Returns the total sum of all staged NPC commission fees in USD.</summary>
        public decimal GetTotalPendingNpcFees()
        {
            lock (_lock)
            {
                return _data.PendingNpcCommissionFees.Values.Sum();
            }
        }

        /// <summary>Returns the current staged player commission income for a contract in USD.</summary>
        public decimal GetPendingPlayerIncome(string contractId)
        {
            lock (_lock)
            {
                if (string.IsNullOrEmpty(contractId)) return 0m;
                return _data.PendingPlayerCommissionIncome.TryGetValue(contractId, out var income) ? income : 0m;
            }
        }

        /// <summary>Returns the total sum of all staged player commission income in USD.</summary>
        public decimal GetTotalPendingPlayerIncome()
        {
            lock (_lock)
            {
                return _data.PendingPlayerCommissionIncome.Values.Sum();
            }
        }

        /// <summary>Checks whether a monthly financial settlement cycle has already been processed.</summary>
        public bool IsSettlementCycleProcessed(string cycleKey)
        {
            lock (_lock)
            {
                if (string.IsNullOrEmpty(cycleKey)) return false;
                return _data.ProcessedSettlementCycles.Contains(cycleKey);
            }
        }

        // ------------------------------------------------------------------ //
        // Operations: Player Group & Primary Storefront
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Atomically creates the player's storefront group along with its shared infrastructure
        /// and initial primary storefront.
        /// </summary>
        /// <param name="groupId">Desired group ID (defaults to "group_player" if null/empty).</param>
        /// <param name="ownerDeveloperId">The player's vanilla developer ID.</param>
        /// <param name="primaryStorefrontId">Desired primary storefront ID (defaults to "store_player_primary" if null/empty).</param>
        /// <param name="primaryDisplayName">Display name for the primary storefront.</param>
        /// <param name="foundedYear">Founding in-game year (must be >= 1976).</param>
        /// <param name="foundedMonth">Founding in-game month (1–12).</param>
        /// <param name="commissionRate">Platform commission rate (0.0 to 0.70; default 0.30).</param>
        /// <param name="infrastructureId">Optional custom infrastructure ID (defaults to "infra_group_player" if null/empty).</param>
        /// <returns>A result containing the created group, or a failure message with state unmodified.</returns>
        public StorefrontOperationResult<StorefrontGroup> CreatePlayerGroup(
            string groupId,
            int ownerDeveloperId,
            string primaryStorefrontId,
            string primaryDisplayName,
            int foundedYear,
            int foundedMonth,
            float commissionRate = 0.30f,
            string infrastructureId = null)
        {
            lock (_lock)
            {
                if (!string.IsNullOrEmpty(_data.PlayerGroupId) && _data.Groups.ContainsKey(_data.PlayerGroupId))
                {
                    string err = $"Cannot create player group: player already owns group '{_data.PlayerGroupId}'.";
                    Plugin.Log?.LogWarning($"[StorefrontManager] {err}");
                    return StorefrontOperationResult<StorefrontGroup>.Fail(err);
                }

                string gid = string.IsNullOrWhiteSpace(groupId) ? "group_player" : groupId.Trim();
                string sfid = string.IsNullOrWhiteSpace(primaryStorefrontId) ? "store_player_primary" : primaryStorefrontId.Trim();
                string infraid = string.IsNullOrWhiteSpace(infrastructureId) ? $"infra_{gid}" : infrastructureId.Trim();

                if (string.IsNullOrWhiteSpace(primaryDisplayName))
                {
                    return StorefrontOperationResult<StorefrontGroup>.Fail("Primary storefront DisplayName must not be empty.");
                }

                if (EnforceProgression && ProgressionService != null && !ProgressionService.IsDigitalStorefrontUnlocked(foundedYear, foundedMonth))
                {
                    string err = $"Cannot create player group: digital storefront features are locked until the digital era (February {VanillaProgressionService.DigitalEraUnlockYear} / unlock #{VanillaProgressionService.DigitalEraVanillaUnlockId}).";
                    Plugin.Log?.LogWarning($"[StorefrontManager] {err}");
                    return StorefrontOperationResult<StorefrontGroup>.Fail(err);
                }

                if (_data.Groups.ContainsKey(gid))
                    return StorefrontOperationResult<StorefrontGroup>.Fail($"Group with ID '{gid}' already exists.");

                if (_data.Storefronts.ContainsKey(sfid))
                    return StorefrontOperationResult<StorefrontGroup>.Fail($"Storefront with ID '{sfid}' already exists.");

                if (_data.Infrastructures.ContainsKey(infraid))
                    return StorefrontOperationResult<StorefrontGroup>.Fail($"Infrastructure with ID '{infraid}' already exists.");

                // Build candidate instances
                var infra = new ServerInfrastructure
                {
                    Id = infraid,
                    GroupId = gid,
                    TargetBandwidthMarginPercent = 0.20f,
                    OwnedServers = new List<ServerInstance>(),
                    ActiveHostingContracts = new List<HostingContract>()
                };

                var primarySf = new Models.Storefront
                {
                    Id = sfid,
                    GroupId = gid,
                    DisplayName = primaryDisplayName.Trim(),
                    Type = StorefrontType.PlayerPrimary,
                    TierLevel = 1,
                    FoundedYear = foundedYear,
                    FoundedMonth = foundedMonth,
                    CommissionRate = commissionRate,
                    Reputation = 50f,
                    IsActive = true,
                    RegionalUsers = new Dictionary<int, StorefrontUserbase>
                    {
                        [(int)RegionalMarket.Global] = new StorefrontUserbase
                        {
                            Region = RegionalMarket.Global,
                            RegisteredUsers = 0,
                            ActiveUsers = 0,
                            Loyalty = 0.5f,
                            CumulativeDigitalDownloads = 0
                        }
                    },
                    ActiveDistributionContractIds = new List<string>()
                };

                var group = new StorefrontGroup
                {
                    Id = gid,
                    OwnerDeveloperId = ownerDeveloperId,
                    PrimaryStorefrontId = sfid,
                    SubsidiaryStorefrontIds = new List<string>(),
                    InfrastructureId = infraid
                };

                // Validate each candidate
                var errors = new List<string>();
                errors.AddRange(infra.Validate());
                errors.AddRange(primarySf.Validate());
                errors.AddRange(group.Validate());

                if (errors.Count > 0)
                {
                    string err = $"Failed to create player group: {string.Join("; ", errors)}";
                    Plugin.Log?.LogWarning($"[StorefrontManager] {err}");
                    return StorefrontOperationResult<StorefrontGroup>.Fail(err);
                }

                // Apply changes atomically
                _data.Infrastructures[infraid] = infra;
                _data.Storefronts[sfid] = primarySf;
                _data.Groups[gid] = group;
                _data.PlayerGroupId = gid;

                // Full referential integrity verification
                var integrityErrors = _data.Validate();
                if (integrityErrors.Count > 0)
                {
                    // Rollback
                    _data.Infrastructures.Remove(infraid);
                    _data.Storefronts.Remove(sfid);
                    _data.Groups.Remove(gid);
                    _data.PlayerGroupId = null;

                    string err = $"Integrity check failed during player group creation: {string.Join("; ", integrityErrors)}";
                    Plugin.Log?.LogError($"[StorefrontManager] {err}");
                    return StorefrontOperationResult<StorefrontGroup>.Fail(err);
                }

                Plugin.Log?.LogInfo($"[StorefrontManager] Created player group '{gid}' with primary storefront '{sfid}' ({primaryDisplayName}).");
                return StorefrontOperationResult<StorefrontGroup>.Ok(group);
            }
        }

        // ------------------------------------------------------------------ //
        // Operations: Subsidiary Storefronts
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Creates a subsidiary storefront associated with an existing group.
        /// </summary>
        /// <param name="groupId">The ID of the parent group.</param>
        /// <param name="storefrontId">Unique ID for the subsidiary.</param>
        /// <param name="displayName">Display name for the subsidiary.</param>
        /// <param name="foundedYear">Founding year (must be >= 1976).</param>
        /// <param name="foundedMonth">Founding month (1–12).</param>
        /// <param name="commissionRate">Platform commission rate (0.0 to 0.70; default 0.30).</param>
        /// <param name="tierLevel">Initial tier level (defaults to Tier 1).</param>
        /// <returns>A result containing the subsidiary storefront, or a failure message with state unmodified.</returns>
        public StorefrontOperationResult<Models.Storefront> CreateSubsidiaryStorefront(
            string groupId,
            string storefrontId,
            string displayName,
            int foundedYear,
            int foundedMonth,
            float commissionRate = 0.30f,
            int tierLevel = 1)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(groupId))
                    return StorefrontOperationResult<Models.Storefront>.Fail("GroupId must not be null or empty.");

                if (!_data.Groups.TryGetValue(groupId, out var group))
                    return StorefrontOperationResult<Models.Storefront>.Fail($"Group '{groupId}' not found.");

                if (string.IsNullOrWhiteSpace(storefrontId))
                    return StorefrontOperationResult<Models.Storefront>.Fail("StorefrontId must not be null or empty.");

                string sfid = storefrontId.Trim();

                if (string.IsNullOrWhiteSpace(displayName))
                    return StorefrontOperationResult<Models.Storefront>.Fail("DisplayName must not be null or empty.");

                if (EnforceProgression && ProgressionService != null && !ProgressionService.IsDigitalStorefrontUnlocked(foundedYear, foundedMonth))
                {
                    string err = $"Cannot create subsidiary storefront: digital storefront features are locked until the digital era (February {VanillaProgressionService.DigitalEraUnlockYear} / unlock #{VanillaProgressionService.DigitalEraVanillaUnlockId}).";
                    Plugin.Log?.LogWarning($"[StorefrontManager] {err}");
                    return StorefrontOperationResult<Models.Storefront>.Fail(err);
                }

                if (_data.Storefronts.ContainsKey(sfid))
                    return StorefrontOperationResult<Models.Storefront>.Fail($"Storefront with ID '{sfid}' already exists.");

                if (string.Equals(group.PrimaryStorefrontId, sfid, StringComparison.OrdinalIgnoreCase))
                    return StorefrontOperationResult<Models.Storefront>.Fail($"Storefront ID '{sfid}' conflicts with group's PrimaryStorefrontId.");

                if (group.SubsidiaryStorefrontIds.Contains(sfid))
                    return StorefrontOperationResult<Models.Storefront>.Fail($"Group '{groupId}' already contains subsidiary '{sfid}'.");

                var subSf = new Models.Storefront
                {
                    Id = sfid,
                    GroupId = groupId,
                    DisplayName = displayName.Trim(),
                    Type = StorefrontType.PlayerSubsidiary,
                    TierLevel = tierLevel,
                    FoundedYear = foundedYear,
                    FoundedMonth = foundedMonth,
                    CommissionRate = commissionRate,
                    Reputation = 50f,
                    IsActive = true,
                    RegionalUsers = new Dictionary<int, StorefrontUserbase>
                    {
                        [(int)RegionalMarket.Global] = new StorefrontUserbase
                        {
                            Region = RegionalMarket.Global,
                            RegisteredUsers = 0,
                            ActiveUsers = 0,
                            Loyalty = 0.5f,
                            CumulativeDigitalDownloads = 0
                        }
                    },
                    ActiveDistributionContractIds = new List<string>()
                };

                var errors = subSf.Validate();
                if (errors.Count > 0)
                    return StorefrontOperationResult<Models.Storefront>.Fail($"Validation failed for subsidiary: {string.Join("; ", errors)}");

                // Apply mutation
                _data.Storefronts[sfid] = subSf;
                group.SubsidiaryStorefrontIds.Add(sfid);

                // Verify integrity
                var integrityErrors = _data.Validate();
                if (integrityErrors.Count > 0)
                {
                    // Rollback
                    _data.Storefronts.Remove(sfid);
                    group.SubsidiaryStorefrontIds.Remove(sfid);
                    return StorefrontOperationResult<Models.Storefront>.Fail($"Integrity validation failed: {string.Join("; ", integrityErrors)}");
                }

                Plugin.Log?.LogInfo($"[StorefrontManager] Created subsidiary storefront '{sfid}' ({displayName}) under group '{groupId}'.");
                return StorefrontOperationResult<Models.Storefront>.Ok(subSf);
            }
        }

        // ------------------------------------------------------------------ //
        // Operations: NPC Storefronts
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Registers an NPC-controlled storefront entity (group, primary storefront, and infrastructure)
        /// when explicitly requested via API.
        /// </summary>
        public StorefrontOperationResult<StorefrontGroup> RegisterNpcStorefront(
            string groupId,
            int developerId,
            string primaryStorefrontId,
            string displayName,
            int foundedYear,
            int foundedMonth,
            float commissionRate = 0.30f,
            string infrastructureId = null)
        {
            lock (_lock)
            {
                string gid = string.IsNullOrWhiteSpace(groupId) ? $"group_npc_{developerId}" : groupId.Trim();
                string sfid = string.IsNullOrWhiteSpace(primaryStorefrontId) ? $"store_npc_{developerId}" : primaryStorefrontId.Trim();
                string infraid = string.IsNullOrWhiteSpace(infrastructureId) ? $"infra_npc_{developerId}" : infrastructureId.Trim();

                if (string.IsNullOrWhiteSpace(displayName))
                    return StorefrontOperationResult<StorefrontGroup>.Fail("DisplayName must not be empty.");

                if (_data.Groups.ContainsKey(gid))
                    return StorefrontOperationResult<StorefrontGroup>.Fail($"Group '{gid}' already exists.");

                if (_data.Storefronts.ContainsKey(sfid))
                    return StorefrontOperationResult<StorefrontGroup>.Fail($"Storefront '{sfid}' already exists.");

                if (_data.Infrastructures.ContainsKey(infraid))
                    return StorefrontOperationResult<StorefrontGroup>.Fail($"Infrastructure '{infraid}' already exists.");

                var infra = new ServerInfrastructure
                {
                    Id = infraid,
                    GroupId = gid,
                    TargetBandwidthMarginPercent = 0.20f,
                    OwnedServers = new List<ServerInstance>(),
                    ActiveHostingContracts = new List<HostingContract>()
                };

                var primarySf = new Models.Storefront
                {
                    Id = sfid,
                    GroupId = gid,
                    DisplayName = displayName.Trim(),
                    Type = StorefrontType.NpcCompetitor,
                    TierLevel = 2,
                    FoundedYear = foundedYear,
                    FoundedMonth = foundedMonth,
                    CommissionRate = commissionRate,
                    Reputation = 60f,
                    IsActive = true,
                    RegionalUsers = new Dictionary<int, StorefrontUserbase>
                    {
                        [(int)RegionalMarket.Global] = new StorefrontUserbase
                        {
                            Region = RegionalMarket.Global,
                            RegisteredUsers = 10_000L,
                            ActiveUsers = 5_000L,
                            Loyalty = 0.6f,
                            CumulativeDigitalDownloads = 1_000L
                        }
                    },
                    ActiveDistributionContractIds = new List<string>()
                };

                var group = new StorefrontGroup
                {
                    Id = gid,
                    OwnerDeveloperId = developerId,
                    PrimaryStorefrontId = sfid,
                    SubsidiaryStorefrontIds = new List<string>(),
                    InfrastructureId = infraid
                };

                var errors = new List<string>();
                errors.AddRange(infra.Validate());
                errors.AddRange(primarySf.Validate());
                errors.AddRange(group.Validate());

                if (errors.Count > 0)
                    return StorefrontOperationResult<StorefrontGroup>.Fail($"Validation failed for NPC storefront: {string.Join("; ", errors)}");

                _data.Infrastructures[infraid] = infra;
                _data.Storefronts[sfid] = primarySf;
                _data.Groups[gid] = group;

                var integrityErrors = _data.Validate();
                if (integrityErrors.Count > 0)
                {
                    _data.Infrastructures.Remove(infraid);
                    _data.Storefronts.Remove(sfid);
                    _data.Groups.Remove(gid);
                    return StorefrontOperationResult<StorefrontGroup>.Fail($"Integrity check failed: {string.Join("; ", integrityErrors)}");
                }

                Plugin.Log?.LogInfo($"[StorefrontManager] Registered NPC storefront '{sfid}' ({displayName}) for developer {developerId}.");
                return StorefrontOperationResult<StorefrontGroup>.Ok(group);
            }
        }

        // ------------------------------------------------------------------ //
        // Operations: Infrastructure Management
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Adds a physical server instance to an existing group's infrastructure.
        /// </summary>
        public StorefrontOperationResult AddServerInstance(string infrastructureId, ServerInstance server)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(infrastructureId))
                    return StorefrontOperationResult.Fail("InfrastructureId must not be null or empty.");

                if (!_data.Infrastructures.TryGetValue(infrastructureId, out var infra))
                    return StorefrontOperationResult.Fail($"Infrastructure '{infrastructureId}' not found.");

                if (server == null)
                    return StorefrontOperationResult.Fail("ServerInstance cannot be null.");

                var errors = server.Validate();
                if (errors.Count > 0)
                    return StorefrontOperationResult.Fail($"ServerInstance validation failed: {string.Join("; ", errors)}");

                if (infra.OwnedServers.Any(s => string.Equals(s.Id, server.Id, StringComparison.OrdinalIgnoreCase)))
                    return StorefrontOperationResult.Fail($"Server with ID '{server.Id}' already exists in infrastructure '{infrastructureId}'.");

                infra.OwnedServers.Add(server);
                Plugin.Log?.LogInfo($"[StorefrontManager] Added server '{server.Id}' ({server.Tier}, {server.MaxConcurrentBandwidthCapacity} Mbps) to infra '{infrastructureId}'.");
                return StorefrontOperationResult.Ok();
            }
        }

        /// <summary>
        /// Adds an active cloud hosting contract to an existing group's infrastructure.
        /// </summary>
        public StorefrontOperationResult AddHostingContract(string infrastructureId, HostingContract contract)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(infrastructureId))
                    return StorefrontOperationResult.Fail("InfrastructureId must not be null or empty.");

                if (!_data.Infrastructures.TryGetValue(infrastructureId, out var infra))
                    return StorefrontOperationResult.Fail($"Infrastructure '{infrastructureId}' not found.");

                if (contract == null)
                    return StorefrontOperationResult.Fail("HostingContract cannot be null.");

                var errors = contract.Validate();
                if (errors.Count > 0)
                    return StorefrontOperationResult.Fail($"HostingContract validation failed: {string.Join("; ", errors)}");

                if (infra.ActiveHostingContracts.Any(c => string.Equals(c.Id, contract.Id, StringComparison.OrdinalIgnoreCase)))
                    return StorefrontOperationResult.Fail($"HostingContract with ID '{contract.Id}' already exists in infrastructure '{infrastructureId}'.");

                infra.ActiveHostingContracts.Add(contract);
                Plugin.Log?.LogInfo($"[StorefrontManager] Added hosting contract '{contract.Id}' ({contract.ProviderTier}, {contract.BandwidthCommitment} Mbps) to infra '{infrastructureId}'.");
                return StorefrontOperationResult.Ok();
            }
        }

        // ------------------------------------------------------------------ //
        // Operations: Distribution Contracts
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Registers a distribution contract between a game and a storefront.
        /// </summary>
        public StorefrontOperationResult<DistributionContract> RegisterContract(DistributionContract contract)
        {
            lock (_lock)
            {
                if (contract == null)
                    return StorefrontOperationResult<DistributionContract>.Fail("DistributionContract cannot be null.");

                if (string.IsNullOrWhiteSpace(contract.Id))
                    return StorefrontOperationResult<DistributionContract>.Fail("Contract Id must not be empty.");

                if (_data.Contracts.ContainsKey(contract.Id))
                    return StorefrontOperationResult<DistributionContract>.Fail($"Contract with ID '{contract.Id}' already exists.");

                if (!_data.Storefronts.TryGetValue(contract.StorefrontId, out var storefront))
                    return StorefrontOperationResult<DistributionContract>.Fail($"Storefront '{contract.StorefrontId}' not found.");

                var errors = contract.Validate();
                if (errors.Count > 0)
                    return StorefrontOperationResult<DistributionContract>.Fail($"Contract validation failed: {string.Join("; ", errors)}");

                _data.Contracts[contract.Id] = contract;

                if (contract.ListingStatus == ContractListingStatus.Active &&
                    !storefront.ActiveDistributionContractIds.Contains(contract.Id))
                {
                    storefront.ActiveDistributionContractIds.Add(contract.Id);
                }

                var integrityErrors = _data.Validate();
                if (integrityErrors.Count > 0)
                {
                    _data.Contracts.Remove(contract.Id);
                    storefront.ActiveDistributionContractIds.Remove(contract.Id);
                    return StorefrontOperationResult<DistributionContract>.Fail($"Integrity check failed: {string.Join("; ", integrityErrors)}");
                }

                Plugin.Log?.LogInfo($"[StorefrontManager] Registered contract '{contract.Id}' for Game {contract.GameId} on Storefront '{contract.StorefrontId}'.");
                return StorefrontOperationResult<DistributionContract>.Ok(contract);
            }
        }

        // ------------------------------------------------------------------ //
        // Operations: Activation & Deactivation
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Activates or deactivates a storefront.
        /// </summary>
        public StorefrontOperationResult SetStorefrontActive(string storefrontId, bool isActive)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(storefrontId))
                    return StorefrontOperationResult.Fail("StorefrontId must not be null or empty.");

                if (!_data.Storefronts.TryGetValue(storefrontId, out var sf))
                    return StorefrontOperationResult.Fail($"Storefront '{storefrontId}' not found.");

                sf.IsActive = isActive;

                // Sync download baseline upon deactivation/activation to prevent historical downloads from being re-counted
                if (sf.RegionalUsers != null && sf.RegionalUsers.TryGetValue((int)RegionalMarket.Global, out var ub) && ub != null)
                {
                    _data.LastMonthCumulativeDownloads[storefrontId] = ub.CumulativeDigitalDownloads;
                }

                Plugin.Log?.LogInfo($"[StorefrontManager] Storefront '{storefrontId}' set IsActive = {isActive}.");
                return StorefrontOperationResult.Ok();
            }
        }

        // ------------------------------------------------------------------ //
        // Operations: Platform Tier Upgrades & Contract Termination
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Atomically upgrades the platform tier of the specified storefront.
        /// Validates storefront existence, valid target tier (1–5), and enforces that the target
        /// tier is strictly greater than the current tier.
        /// </summary>
        public StorefrontOperationResult<Models.Storefront> UpgradeStorefrontTier(
            string storefrontId,
            int targetTierLevel)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(storefrontId))
                    return StorefrontOperationResult<Models.Storefront>.Fail("Storefront ID must not be empty.");

                if (!_data.Storefronts.TryGetValue(storefrontId, out var sf) || sf == null)
                    return StorefrontOperationResult<Models.Storefront>.Fail($"Storefront with ID '{storefrontId}' does not exist.");

                if (!StorefrontTier.All.ContainsKey(targetTierLevel))
                    return StorefrontOperationResult<Models.Storefront>.Fail($"Invalid tier level '{targetTierLevel}'. Tier must be between 1 and 5.");

                if (targetTierLevel <= sf.TierLevel)
                    return StorefrontOperationResult<Models.Storefront>.Fail($"Target tier level ({targetTierLevel}) must be strictly higher than current tier ({sf.TierLevel}).");

                int previousTier = sf.TierLevel;
                sf.TierLevel = targetTierLevel;

                Plugin.Log?.LogInfo($"[StorefrontManager] Upgraded storefront '{sf.Id}' ({sf.DisplayName}) tier: {previousTier} → {targetTierLevel} ({sf.GetTier().Name}).");
                return StorefrontOperationResult<Models.Storefront>.Ok(sf);
            }
        }

        /// <summary>
        /// Terminates and removes an active distribution contract.
        /// Removes the contract record from the domain model and disassociates it from the storefront.
        /// </summary>
        public StorefrontOperationResult TerminateContract(string contractId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(contractId))
                    return StorefrontOperationResult.Fail("Contract ID must not be empty.");

                if (!_data.Contracts.TryGetValue(contractId, out var contract) || contract == null)
                    return StorefrontOperationResult.Fail($"Contract with ID '{contractId}' does not exist.");

                _data.Contracts.Remove(contractId);

                if (_data.Storefronts.TryGetValue(contract.StorefrontId, out var sf) && sf != null)
                {
                    sf.ActiveDistributionContractIds?.Remove(contractId);
                }

                _data.PendingNpcCommissionFees.Remove(contractId);
                _data.PendingPlayerCommissionIncome.Remove(contractId);

                Plugin.Log?.LogInfo($"[StorefrontManager] Terminated distribution contract '{contractId}' for Game {contract.GameId} on Storefront '{contract.StorefrontId}'.");
                return StorefrontOperationResult.Ok();
            }
        }

        // ------------------------------------------------------------------ //
        // Query & Retrieval Methods
        // ------------------------------------------------------------------ //

        /// <summary>Gets a storefront group by its unique ID, or null if not found.</summary>
        public StorefrontGroup GetGroup(string id)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(id)) return null;
                _data.Groups.TryGetValue(id, out var g);
                return g;
            }
        }

        /// <summary>Gets a storefront by its unique ID, or null if not found.</summary>
        public Models.Storefront GetStorefront(string id)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(id)) return null;
                _data.Storefronts.TryGetValue(id, out var sf);
                return sf;
            }
        }

        /// <summary>Gets a server infrastructure record by its unique ID, or null if not found.</summary>
        public ServerInfrastructure GetInfrastructure(string id)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(id)) return null;
                _data.Infrastructures.TryGetValue(id, out var infra);
                return infra;
            }
        }

        /// <summary>Gets a distribution contract by its unique ID, or null if not found.</summary>
        public DistributionContract GetContract(string id)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(id)) return null;
                _data.Contracts.TryGetValue(id, out var c);
                return c;
            }
        }

        /// <summary>Gets the player's storefront group, or null if not created.</summary>
        public StorefrontGroup GetPlayerGroup()
        {
            lock (_lock)
            {
                if (string.IsNullOrEmpty(_data.PlayerGroupId)) return null;
                _data.Groups.TryGetValue(_data.PlayerGroupId, out var g);
                return g;
            }
        }

        /// <summary>Gets the player's primary storefront, or null if not created.</summary>
        public Models.Storefront GetPlayerPrimaryStorefront()
        {
            lock (_lock)
            {
                var group = GetPlayerGroup();
                if (group == null || string.IsNullOrEmpty(group.PrimaryStorefrontId)) return null;
                _data.Storefronts.TryGetValue(group.PrimaryStorefrontId, out var sf);
                return sf;
            }
        }

        /// <summary>Gets all subsidiary storefronts belonging to the specified group.</summary>
        public IReadOnlyList<Models.Storefront> GetSubsidiaries(string groupId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(groupId) || !_data.Groups.TryGetValue(groupId, out var group))
                    return new List<Models.Storefront>().AsReadOnly();

                var list = new List<Models.Storefront>();
                foreach (var sid in group.SubsidiaryStorefrontIds)
                {
                    if (_data.Storefronts.TryGetValue(sid, out var sf))
                        list.Add(sf);
                }
                return list.AsReadOnly();
            }
        }

        /// <summary>Returns a read-only list of all registered storefronts.</summary>
        public IReadOnlyList<Models.Storefront> GetAllStorefronts()
        {
            lock (_lock)
            {
                return _data.Storefronts.Values.ToList().AsReadOnly();
            }
        }

        /// <summary>Returns a read-only list of all registered groups.</summary>
        public IReadOnlyList<StorefrontGroup> GetAllGroups()
        {
            lock (_lock)
            {
                return _data.Groups.Values.ToList().AsReadOnly();
            }
        }

        /// <summary>Returns all currently active storefronts.</summary>
        public IReadOnlyList<Models.Storefront> GetAllActiveStorefronts()
        {
            lock (_lock)
            {
                return _data.Storefronts.Values.Where(s => s.IsActive).ToList().AsReadOnly();
            }
        }

        /// <summary>Returns all distribution contracts listed for the given storefront ID.</summary>
        public IReadOnlyList<DistributionContract> GetContractsForStorefront(string storefrontId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(storefrontId)) return new List<DistributionContract>().AsReadOnly();
                return _data.Contracts.Values.Where(c => string.Equals(c.StorefrontId, storefrontId, StringComparison.OrdinalIgnoreCase)).ToList().AsReadOnly();
            }
        }

        /// <summary>Returns all distribution contracts for the given game ID.</summary>
        public IReadOnlyList<DistributionContract> GetContractsForGame(int gameId)
        {
            lock (_lock)
            {
                return _data.Contracts.Values.Where(c => c.GameId == gameId).ToList().AsReadOnly();
            }
        }

        /// <summary>Checks whether a group with the given ID exists.</summary>
        public bool HasGroup(string id)
        {
            lock (_lock)
            {
                return !string.IsNullOrWhiteSpace(id) && _data.Groups.ContainsKey(id);
            }
        }

        /// <summary>Checks whether a storefront with the given ID exists.</summary>
        public bool HasStorefront(string id)
        {
            lock (_lock)
            {
                return !string.IsNullOrWhiteSpace(id) && _data.Storefronts.ContainsKey(id);
            }
        }

        /// <summary>Returns the cumulative digital units allocated to the specified storefront.</summary>
        public long GetDigitalSalesTotal(string storefrontId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(storefrontId)) return 0L;
                _data.StorefrontDigitalSalesTotals.TryGetValue(storefrontId, out var total);
                return total;
            }
        }

        /// <summary>Returns the cumulative gross digital revenue allocated to the specified storefront in USD.</summary>
        public decimal GetDigitalRevenueTotal(string storefrontId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(storefrontId)) return 0m;
                _data.StorefrontDigitalRevenueTotals.TryGetValue(storefrontId, out var total);
                return total;
            }
        }

        /// <summary>Checks whether a release event has been registered for the specified game ID.</summary>
        public bool IsGameReleased(int gameId)
        {
            lock (_lock)
            {
                return _data.ReleasedGameIds.Contains(gameId);
            }
        }

        /// <summary>Checks whether a digital sales reporting cycle has already been processed.</summary>
        public bool IsCycleProcessed(string cycleKey)
        {
            lock (_lock)
            {
                return !string.IsNullOrWhiteSpace(cycleKey) && _data.ProcessedSalesCycles.Contains(cycleKey);
            }
        }

        /// <summary>Returns the cumulative users gained by a storefront through competitor migration.</summary>
        public long GetMigrationGains(string storefrontId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(storefrontId)) return 0L;
                return _data.StorefrontMigrationGains.TryGetValue(storefrontId, out long val) ? val : 0L;
            }
        }

        /// <summary>Returns the cumulative users lost by a storefront through competitor migration.</summary>
        public long GetMigrationLosses(string storefrontId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(storefrontId)) return 0L;
                return _data.StorefrontMigrationLosses.TryGetValue(storefrontId, out long val) ? val : 0L;
            }
        }

        /// <summary>Returns the net cumulative user migration balance (gains - losses) for a storefront.</summary>
        public long GetNetMigration(string storefrontId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(storefrontId)) return 0L;
                long gains = _data.StorefrontMigrationGains.TryGetValue(storefrontId, out long g) ? g : 0L;
                long losses = _data.StorefrontMigrationLosses.TryGetValue(storefrontId, out long l) ? l : 0L;
                return gains - losses;
            }
        }

        /// <summary>Checks whether a monthly competition cycle has already been processed.</summary>
        public bool IsCompetitionCycleProcessed(string cycleKey)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(cycleKey)) return false;
                return _data.ProcessedCompetitionCycles.Contains(cycleKey);
            }
        }

        // ------------------------------------------------------------------ //
        // Digital Sales Allocation & Release Integration
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Handles a <see cref="GameReleasedEvent"/>, registering the game ID for deduplicated tracking.
        /// </summary>
        public void OnGameReleased(GameReleasedEvent evt)
        {
            if (evt == null) return;
            lock (_lock)
            {
                if (_data.ReleasedGameIds.Contains(evt.GameId))
                {
                    Plugin.Log?.LogDebug($"[StorefrontManager] Ignoring duplicate release event for Game {evt.GameId}.");
                    return;
                }

                _data.ReleasedGameIds.Add(evt.GameId);
                Plugin.Log?.LogInfo($"[StorefrontManager] Observed release of Game {evt.GameId} ('{evt.GameTitle}', Dev: {evt.DeveloperId}, Pub: {evt.PublisherId}).");
            }
        }

        /// <summary>
        /// Handles a <see cref="DigitalSalesRecordedEvent"/> by triggering deterministic sales allocation.
        /// </summary>
        public void OnDigitalSalesRecorded(DigitalSalesRecordedEvent evt)
        {
            if (evt == null) return;
            AllocateDigitalSales(
                evt.GameId,
                evt.DigitalUnitsSold,
                evt.RetailPrice,
                evt.WeekNumber,
                evt.Year,
                evt.Month);
        }

        /// <summary>
        /// Allocates newly detected vanilla digital sales units across eligible active storefronts
        /// using the approved Largest Remainder Method (Hamilton-Hare) with stable ordinal tie-breaking.
        /// Guarantees idempotency and strict mathematical conservation:
        /// TotalAllocatedDigitalUnits &lt;= NewlyDetectedVanillaDigitalUnits.
        /// </summary>
        public DigitalSalesAllocationResult AllocateDigitalSales(
            int gameId,
            long digitalUnitsSold,
            int retailPrice,
            int weekNumber,
            int year,
            int month)
        {
            lock (_lock)
            {
                string cycleKey = $"game_{gameId}_y{year}_m{month}_w{weekNumber}";

                if (digitalUnitsSold <= 0L)
                {
                    return DigitalSalesAllocationResult.NoSales(gameId, weekNumber, year, month, cycleKey);
                }

                if (_data.ProcessedSalesCycles.Contains(cycleKey))
                {
                    Plugin.Log?.LogWarning($"[StorefrontManager] Duplicate digital sales cycle detected for {cycleKey}. Skipping allocation.");
                    return DigitalSalesAllocationResult.Duplicate(gameId, weekNumber, year, month, cycleKey);
                }

                // 1. Gather active listings on active storefronts
                var activeContracts = _data.Contracts.Values
                    .Where(c => c.GameId == gameId && c.ListingStatus == ContractListingStatus.Active)
                    .ToList();

                var eligibleListings = new List<(DistributionContract Contract, Models.Storefront Storefront)>();
                var seenStorefrontIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var c in activeContracts)
                {
                    if (_data.Storefronts.TryGetValue(c.StorefrontId, out var sf) && sf.IsActive)
                    {
                        if (seenStorefrontIds.Add(sf.Id))
                        {
                            eligibleListings.Add((c, sf));
                        }
                    }
                }

                if (eligibleListings.Count == 0)
                {
                    _data.ProcessedSalesCycles.Add(cycleKey);
                    Plugin.Log?.LogInfo($"[StorefrontManager] Digital sales for Game {gameId} ({digitalUnitsSold:N0} units) remain unmanaged (no eligible storefronts).");
                    return DigitalSalesAllocationResult.Unmanaged(gameId, digitalUnitsSold, retailPrice, weekNumber, year, month, cycleKey);
                }

                // 2. Check for active exclusive contracts
                var exclusiveListings = eligibleListings
                    .Where(item => item.Contract.IsExclusivityWindowActive(year, month))
                    .ToList();

                bool wasExclusive = false;
                bool hadExclusivityConflict = false;
                var allocatedUnitsByStorefront = new Dictionary<string, long>();
                var revenueByStorefront = new Dictionary<string, decimal>();

                if (exclusiveListings.Count == 1)
                {
                    // Case A: Single valid exclusive contract
                    var exclusiveItem = exclusiveListings[0];
                    wasExclusive = true;
                    allocatedUnitsByStorefront[exclusiveItem.Storefront.Id] = digitalUnitsSold;
                    revenueByStorefront[exclusiveItem.Storefront.Id] = digitalUnitsSold * retailPrice;
                    Plugin.Log?.LogInfo($"[StorefrontManager] Exclusive allocation: 100% of Game {gameId} digital sales ({digitalUnitsSold:N0} units) -> '{exclusiveItem.Storefront.Id}'.");
                }
                else
                {
                    if (exclusiveListings.Count >= 2)
                    {
                        // Case B: Conflicting exclusive contracts
                        hadExclusivityConflict = true;
                        Plugin.Log?.LogWarning($"[StorefrontManager] Conflicting exclusive contracts detected for Game {gameId} across {exclusiveListings.Count} storefronts. Voiding exclusive priority and applying standard non-exclusive allocation.");
                    }

                    // Case C / Non-exclusive weighted allocation
                    var weights = new Dictionary<string, float>();
                    float totalWeight = 0f;

                    foreach (var item in eligibleListings)
                    {
                        var sf = item.Storefront;
                        var tier = sf.GetTier();

                        // Approved formula: Weight = ActiveUsers * (0.5 + 0.5 * Reputation/100) * TierAttractiveness
                        long activeUsers = 0L;
                        if (sf.RegionalUsers != null)
                        {
                            if (sf.RegionalUsers.TryGetValue((int)RegionalMarket.Global, out var globalUb) && globalUb != null)
                            {
                                activeUsers = globalUb.ActiveUsers;
                            }
                            else
                            {
                                activeUsers = sf.RegionalUsers.Values.Sum(u => u?.ActiveUsers ?? 0L);
                            }
                        }

                        double repFactor = 0.5 + 0.5 * (Math.Max(0.0, Math.Min(100.0, sf.Reputation)) / 100.0);
                        double tierFactor = 1.0 + tier.AttractivenessBonus;
                        double w = activeUsers * repFactor * tierFactor;

                        weights[sf.Id] = (float)w;
                        totalWeight += (float)w;
                    }

                    // Fallback to equal weights if all weights are zero
                    if (totalWeight <= 0f)
                    {
                        Plugin.Log?.LogInfo($"[StorefrontManager] Total allocation weight for Game {gameId} is 0. Applying equal-weight fallback.");
                        totalWeight = 0f;
                        foreach (var item in eligibleListings)
                        {
                            weights[item.Storefront.Id] = 1f;
                            totalWeight += 1f;
                        }
                    }

                    // Largest Remainder Method (Hamilton-Hare)
                    var floorAllocations = new Dictionary<string, long>();
                    var remainders = new List<(string StorefrontId, double Remainder)>();
                    long allocatedFloorSum = 0L;

                    foreach (var item in eligibleListings)
                    {
                        string sfId = item.Storefront.Id;
                        double exactQuota = (double)digitalUnitsSold * (weights[sfId] / totalWeight);
                        long floorVal = (long)Math.Floor(exactQuota);
                        double remainder = exactQuota - floorVal;

                        floorAllocations[sfId] = floorVal;
                        allocatedFloorSum += floorVal;
                        remainders.Add((sfId, remainder));
                    }

                    long remainderUnits = digitalUnitsSold - allocatedFloorSum;

                    // Sort remainders descending; tie-break deterministically using stable Storefront.Id ordinal ascending
                    remainders.Sort((a, b) =>
                    {
                        int cmp = b.Remainder.CompareTo(a.Remainder);
                        if (cmp != 0) return cmp;
                        return string.Compare(a.StorefrontId, b.StorefrontId, StringComparison.Ordinal);
                    });

                    for (int i = 0; i < remainderUnits; i++)
                    {
                        string sfId = remainders[i].StorefrontId;
                        floorAllocations[sfId] += 1L;
                    }

                    foreach (var kvp in floorAllocations)
                    {
                        allocatedUnitsByStorefront[kvp.Key] = kvp.Value;
                        revenueByStorefront[kvp.Key] = kvp.Value * retailPrice;
                    }
                }

                // 3. Mathematical conservation verification: TotalAllocated == digitalUnitsSold
                long totalAllocated = allocatedUnitsByStorefront.Values.Sum();
                if (totalAllocated != digitalUnitsSold)
                {
                    Plugin.Log?.LogError($"[StorefrontManager] Conservation invariant violation! Allocated {totalAllocated} != expected {digitalUnitsSold}.");
                }

                // 4. Update persistent statistics and stage financial commissions
                var contractByStorefront = eligibleListings.ToDictionary(item => item.Storefront.Id, item => item.Contract);
                int playerDevId = GetPlayerDeveloperId();

                foreach (var kvp in allocatedUnitsByStorefront)
                {
                    string sfId = kvp.Key;
                    long units = kvp.Value;
                    decimal rev = revenueByStorefront[sfId];

                    if (_data.Storefronts.TryGetValue(sfId, out var sf))
                    {
                        if (sf.RegionalUsers.TryGetValue((int)RegionalMarket.Global, out var ub))
                        {
                            ub.CumulativeDigitalDownloads += units;
                        }
                    }

                    _data.StorefrontDigitalSalesTotals[sfId] =
                        (_data.StorefrontDigitalSalesTotals.TryGetValue(sfId, out var prevUnits) ? prevUnits : 0L) + units;

                    _data.StorefrontDigitalRevenueTotals[sfId] =
                        (_data.StorefrontDigitalRevenueTotals.TryGetValue(sfId, out var prevRev) ? prevRev : 0m) + rev;

                    // 4b. Financial commission staging
                    if (units > 0L && contractByStorefront.TryGetValue(sfId, out var contract))
                    {
                        bool isPlayerGame = (contract.DeveloperId == playerDevId);
                        bool isPlayerStorefront = sf != null && (sf.Type == StorefrontType.PlayerPrimary || sf.Type == StorefrontType.PlayerSubsidiary || sf.GroupId == _data.PlayerGroupId);

                        if (isPlayerGame && !isPlayerStorefront)
                        {
                            // Case B: Player game on NPC storefront -> Player owes commission to NPC store
                            decimal commission = units * retailPrice * (decimal)contract.AgreedCommissionRate;
                            if (commission > 0m)
                            {
                                _data.PendingNpcCommissionFees[contract.Id] =
                                    (_data.PendingNpcCommissionFees.TryGetValue(contract.Id, out var prevFee) ? prevFee : 0m) + commission;

                                Plugin.Log?.LogInfo($"[StorefrontManager] Financial Case B: Staged NPC commission fee for contract {contract.Id} (${commission:F2}). Units: {units}, Store: '{sfId}'.");
                            }
                        }
                        else if (!isPlayerGame && isPlayerStorefront)
                        {
                            // Case C: NPC game on Player storefront -> Player earns platform commission
                            decimal commission = units * retailPrice * (decimal)contract.AgreedCommissionRate;
                            if (commission > 0m)
                            {
                                _data.PendingPlayerCommissionIncome[contract.Id] =
                                    (_data.PendingPlayerCommissionIncome.TryGetValue(contract.Id, out var prevInc) ? prevInc : 0m) + commission;

                                Plugin.Log?.LogInfo($"[StorefrontManager] Financial Case C: Staged Player commission income for contract {contract.Id} (${commission:F2}). Units: {units}, Store: '{sfId}'.");
                            }
                        }
                        // Case A: (isPlayerGame && isPlayerStorefront) -> 0 mutations, no commission
                    }
                }

                // 5. Mark cycle as processed to guarantee idempotency
                _data.ProcessedSalesCycles.Add(cycleKey);

                Plugin.Log?.LogInfo($"[StorefrontManager] Allocated {totalAllocated:N0} digital units for Game {gameId} (Wk {weekNumber}, {year}/{month:D2}) across {allocatedUnitsByStorefront.Count} storefronts.");

                return DigitalSalesAllocationResult.Success(
                    gameId,
                    digitalUnitsSold,
                    retailPrice,
                    weekNumber,
                    year,
                    month,
                    cycleKey,
                    wasExclusive,
                    hadExclusivityConflict,
                    allocatedUnitsByStorefront,
                    revenueByStorefront);
            }
        }

        // ------------------------------------------------------------------ //
        // Userbase Growth Simulation
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Calculates the era-based global digital-market share fraction for a given year.
        /// Returns a value in [0, 1]:
        ///   1980–1994  → 0 % digital (physical-only era)
        ///   1995–2004  → linear ramp 0 → 0.20 (digital emergence)
        ///   2005–2014  → linear ramp 0.20 → 0.80 (digital rise)
        ///   2015+      → 0.95 plateau (digital dominance)
        /// </summary>
        internal static float GetEraDigitalMarketShare(int year)
        {
            if (year < 1995) return 0f;
            if (year <= 2004)
                return 0.20f * (year - 1994) / 10f;          // 0.0 → 0.20 over 10 years
            if (year <= 2014)
                return 0.20f + 0.60f * (year - 2004) / 10f;  // 0.20 → 0.80 over 10 years
            return 0.95f;
        }

        /// <summary>
        /// Executes one monthly userbase growth tick for all active storefronts.
        ///
        /// Growth formula (applied to the Global region):
        ///   AcquisitionScore = clamp(0.40 + 0.30 * Reputation/100 + 0.30 * TierAttractivenessBonus, 0, 1)
        ///
        ///   In pre-digital era (EraMarketShare == 0), no digital registrations occur.
        ///   In digital era (EraMarketShare > 0):
        ///     DownloadRegistrations = floor(DigitalDownloadsThisMonth * AcquisitionScore * ConversionRate)
        ///     ConversionRate = 0.10 (10 % of downloads convert to new accounts)
        ///     BootstrapRegistrations = (RegisteredUsers == 0) ? max(1, floor(BaseBootstrapUsers * EraMarketShare * AcquisitionScore)) : 0
        ///     NewRegistrations = DownloadRegistrations + BootstrapRegistrations
        ///
        ///   MonthlyChurnRegistered = floor(RegisteredUsers * ChurnRate)
        ///   ChurnRate = clamp(0.005 * (1 - Loyalty), 0, 0.02)
        ///
        ///   RegisteredUsers_new = max(0, RegisteredUsers + NewRegistrations - MonthlyChurnRegistered)
        ///
        ///   EngagementRate = clamp(0.40 + 0.30 * Loyalty + 0.10 * Reputation/100, 0, 1)
        ///   ActiveUsers_new = clamp(floor(RegisteredUsers_new * EngagementRate), (RegisteredUsers_new > 0 ? 1 : 0), RegisteredUsers_new)
        /// </summary>
        public UserbaseGrowthResult SimulateUserbaseGrowth(int month, int year)
        {
            lock (_lock)
            {
                // Always sync download baselines for inactive storefronts to ensure
                // historical downloads are never re-counted as new delta if later reactivated.
                foreach (var sf in _data.Storefronts.Values)
                {
                    if (!sf.IsActive && sf.RegionalUsers != null &&
                        sf.RegionalUsers.TryGetValue((int)RegionalMarket.Global, out var ubInactive) && ubInactive != null)
                    {
                        _data.LastMonthCumulativeDownloads[sf.Id] = ubInactive.CumulativeDigitalDownloads;
                    }
                }

                var activeStorefronts = _data.Storefronts.Values
                    .Where(sf => sf.IsActive)
                    .ToList();

                if (activeStorefronts.Count == 0)
                    return UserbaseGrowthResult.Skipped(month, year);

                float eraShare = GetEraDigitalMarketShare(year);
                var entries = new List<UserbaseGrowthResult.StorefrontGrowthEntry>();

                foreach (var sf in activeStorefronts)
                {
                    if (sf.RegionalUsers == null) continue;

                    if (!sf.RegionalUsers.TryGetValue((int)RegionalMarket.Global, out var ub) || ub == null)
                        continue;

                    long registeredBefore = ub.RegisteredUsers;
                    long activeBefore = ub.ActiveUsers;

                    // ── Downloads this month ──────────────────────────────────
                    long cumulativeNow = ub.CumulativeDigitalDownloads;

                    _data.LastMonthCumulativeDownloads.TryGetValue(sf.Id, out long cumulativePrev);
                    long downloadsThisMonth = Math.Max(0L, cumulativeNow - cumulativePrev);

                    // ── Tier attractiveness factor (0..1.5 range) ─────────────
                    var tier = sf.GetTier();
                    double tierFactor = 1.0 + tier.AttractivenessBonus;

                    // ── Reputation in [0,1] ───────────────────────────────────
                    double repNorm = Math.Max(0.0, Math.Min(100.0, sf.Reputation)) / 100.0;

                    // ── Acquisition composite score [0, 1] ───────────────────
                    // Designed for extensibility: future pricing, service quality, and catalog factors can plug in here.
                    double acquisitionScore = 0.40 + 0.30 * repNorm + 0.30 * (tierFactor - 1.0);
                    acquisitionScore = Math.Max(0.0, Math.Min(1.0, acquisitionScore));

                    long newRegistrations = 0L;

                    if (eraShare > 0f)
                    {
                        // 1. Download-driven conversion (10% of downloads become registered users)
                        // Note: downloadsThisMonth originates from vanilla digital sales which already reflect
                        // the game's digital sales curve. We do NOT multiply by eraShare again to avoid double-reduction.
                        const double conversionRate = 0.10;
                        long downloadRegistrations = (long)Math.Floor(
                            downloadsThisMonth * acquisitionScore * conversionRate);

                        // 2. Deterministic bootstrap for newly created storefronts with zero existing registered users
                        long bootstrapRegistrations = 0L;
                        if (ub.RegisteredUsers == 0L)
                        {
                            const long BaseBootstrapUsers = 50L;
                            bootstrapRegistrations = (long)Math.Max(1L, Math.Floor(BaseBootstrapUsers * eraShare * acquisitionScore));
                        }

                        newRegistrations = downloadRegistrations + bootstrapRegistrations;
                    }

                    // ── Churn on registered users ─────────────────────────────
                    double churnRate = Math.Max(0.0, Math.Min(0.02, 0.005 * (1.0 - ub.Loyalty)));
                    long churn = (long)Math.Floor(ub.RegisteredUsers * churnRate);

                    long registeredAfter = Math.Max(0L, ub.RegisteredUsers + newRegistrations - churn);

                    // ── Engagement → active users ─────────────────────────────
                    double engagementRate = 0.40 + 0.30 * ub.Loyalty + 0.10 * repNorm;
                    engagementRate = Math.Max(0.0, Math.Min(1.0, engagementRate));

                    long activeAfter = (long)Math.Floor(registeredAfter * engagementRate);
                    // Ensure that a storefront with registered users has at least 1 active user to participate in allocation
                    if (registeredAfter > 0L && activeAfter == 0L)
                    {
                        activeAfter = 1L;
                    }
                    activeAfter = Math.Max(0L, Math.Min(registeredAfter, activeAfter));

                    // ── Apply ─────────────────────────────────────────────────
                    ub.RegisteredUsers = registeredAfter;
                    ub.ActiveUsers = activeAfter;

                    // Snapshot this month's cumulative downloads for next month's delta
                    _data.LastMonthCumulativeDownloads[sf.Id] = cumulativeNow;

                    if (registeredAfter != registeredBefore || activeAfter != activeBefore)
                    {
                        Plugin.Log?.LogInfo(
                            $"[StorefrontManager] Userbase Growth '{sf.Id}' ({sf.DisplayName}) " +
                            $"Year={year} Month={month}: " +
                            $"Registered {registeredBefore:N0}→{registeredAfter:N0} " +
                            $"(+{newRegistrations:N0} new, -{churn:N0} churn), " +
                            $"Active {activeBefore:N0}→{activeAfter:N0}.");
                    }

                    entries.Add(new UserbaseGrowthResult.StorefrontGrowthEntry(
                        sf.Id,
                        registeredBefore,
                        registeredAfter,
                        activeBefore,
                        activeAfter));
                }

                return UserbaseGrowthResult.Complete(month, year, entries);
            }
        }

        // ------------------------------------------------------------------ //
        // Storefront Competition Simulation
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Calculates the market attractiveness score of a storefront.
        /// Considers reputation and tier attractiveness bonus:
        ///   Attractiveness = (0.50 + 0.50 * Reputation / 100) * (1.0 + TierAttractivenessBonus)
        /// Inactive storefronts have an attractiveness of 0.0.
        /// </summary>
        public static double CalculateAttractiveness(Models.Storefront sf)
        {
            if (sf == null || !sf.IsActive)
                return 0.0;

            double repNorm = Math.Max(0.0, Math.Min(100.0, sf.Reputation)) / 100.0;
            var tier = sf.GetTier();
            double tierFactor = 1.0 + (tier?.AttractivenessBonus ?? 0f);
            return (0.50 + 0.50 * repNorm) * tierFactor;
        }

        /// <summary>
        /// Executes one monthly competition tick simulating user migration between storefronts.
        ///
        /// Competition Rules:
        /// 1. Regional Isolation: Storefronts compete strictly within the same <see cref="RegionalMarket"/>.
        /// 2. Attractiveness:
        ///      Active:   Attractiveness = (0.50 + 0.50 * Reputation / 100) * (1.0 + TierAttractivenessBonus)
        ///      Inactive: Attractiveness = 0.0 (cannot attract new users)
        /// 3. Inactive Stores:
        ///      If active competitors exist in the region, inactive stores lose users gradually:
        ///        InactiveMigrationRate = 0.05 + 0.05 * (1.0 - Loyalty)
        ///      Migrants are distributed to active competitors proportional to their attractiveness.
        /// 4. Active Competition:
        ///      Active stores with registered users and Loyalty &lt; 1.0 lose users to competitors with strictly higher attractiveness:
        ///        OutflowRate = 0.05 * (1.0 - Loyalty) * (MaxAttractivenessGap / 1.0)
        ///      Outflow is distributed to more attractive competitors proportional to their attractiveness advantage.
        /// 5. No Eligible Competitors:
        ///      If no active competitor exists in the region, no users migrate.
        /// 6. Conservation:
        ///      Users gained by targets exactly equal users lost by sources (net delta sum = 0).
        /// 7. ActiveUsers Synchronization:
        ///      After migration, ActiveUsers is recalculated via standard engagement:
        ///        EngagementRate = clamp(0.40 + 0.30 * Loyalty + 0.10 * Reputation / 100, 0, 1)
        ///        ActiveUsers = clamp(floor(RegisteredUsers * EngagementRate), (RegisteredUsers &gt; 0 ? 1 : 0), RegisteredUsers)
        /// 8. Idempotency:
        ///      Cycle key "competition_y{year}_m{month}" guarantees migration executes at most once per month.
        /// </summary>
        /// <param name="month">In-game calendar month (1–12).</param>
        /// <param name="year">In-game calendar year.</param>
        /// <returns>A detailed <see cref="StorefrontCompetitionResult"/> record.</returns>
        public StorefrontCompetitionResult SimulateStorefrontCompetition(int month, int year)
        {
            lock (_lock)
            {
                string cycleKey = $"competition_y{year}_m{month}";

                if (_data.ProcessedCompetitionCycles.Contains(cycleKey))
                {
                    Plugin.Log?.LogWarning($"[StorefrontManager] Competition cycle '{cycleKey}' has already been processed. Skipping duplicate simulation.");
                    return StorefrontCompetitionResult.Duplicate(month, year, cycleKey);
                }

                // Collect all regions present across all storefronts
                var allRegions = new HashSet<int>();
                foreach (var sf in _data.Storefronts.Values)
                {
                    if (sf.RegionalUsers != null)
                    {
                        foreach (var r in sf.RegionalUsers.Keys)
                            allRegions.Add(r);
                    }
                }

                if (allRegions.Count == 0)
                {
                    _data.ProcessedCompetitionCycles.Add(cycleKey);
                    return StorefrontCompetitionResult.Skipped(month, year, cycleKey);
                }

                var allEntries = new List<StorefrontCompetitionResult.StorefrontMigrationEntry>();
                var allTransfers = new List<StorefrontCompetitionResult.MigrationTransfer>();

                // Sort regions for deterministic order of execution
                var sortedRegions = allRegions.OrderBy(r => r).ToList();

                foreach (int regionInt in sortedRegions)
                {
                    var regionEnum = (RegionalMarket)regionInt;

                    // All storefronts that have a userbase in this regional market
                    var regionalStores = _data.Storefronts.Values
                        .Where(sf => sf.RegionalUsers != null && sf.RegionalUsers.ContainsKey(regionInt))
                        .OrderBy(sf => sf.Id, StringComparer.Ordinal)
                        .ToList();

                    if (regionalStores.Count == 0)
                        continue;

                    var activeStores = regionalStores.Where(sf => sf.IsActive).ToList();
                    var inactiveStores = regionalStores.Where(sf => !sf.IsActive).ToList();

                    // Rule 5: If no active competitors exist in this region, users cannot migrate
                    if (activeStores.Count == 0)
                    {
                        foreach (var sf in regionalStores)
                        {
                            var ub = sf.RegionalUsers[regionInt];
                            allEntries.Add(new StorefrontCompetitionResult.StorefrontMigrationEntry(
                                sf.Id,
                                regionEnum,
                                ub.RegisteredUsers,
                                ub.RegisteredUsers,
                                0L,
                                0L,
                                ub.ActiveUsers,
                                ub.ActiveUsers,
                                0.0,
                                sf.IsActive));
                        }
                        continue;
                    }

                    // Precompute attractiveness for active stores
                    var attractiveness = new Dictionary<string, double>();
                    foreach (var sf in activeStores)
                    {
                        attractiveness[sf.Id] = CalculateAttractiveness(sf);
                    }

                    // Track changes for this region
                    var userDeltas = new Dictionary<string, long>();
                    var migratedIn = new Dictionary<string, long>();
                    var migratedOut = new Dictionary<string, long>();
                    foreach (var sf in regionalStores)
                    {
                        userDeltas[sf.Id] = 0L;
                        migratedIn[sf.Id] = 0L;
                        migratedOut[sf.Id] = 0L;
                    }

                    // ── Inactive storefront user migration (Rule 4) ────────────────
                    foreach (var sf in inactiveStores)
                    {
                        var ub = sf.RegionalUsers[regionInt];
                        if (ub == null || ub.RegisteredUsers <= 0L)
                            continue;

                        double loyalty = Math.Max(0.0, Math.Min(1.0, ub.Loyalty));
                        double inactiveRate = 0.05 + 0.05 * (1.0 - loyalty);
                        long totalLeaving = (long)Math.Floor(ub.RegisteredUsers * inactiveRate);
                        if (totalLeaving == 0L && ub.RegisteredUsers > 0L)
                            totalLeaving = Math.Min(ub.RegisteredUsers, 1L);
                        totalLeaving = Math.Min(totalLeaving, ub.RegisteredUsers);

                        if (totalLeaving <= 0L)
                            continue;

                        // Distribute to active competitors weighted by attractiveness
                        double totalA = activeStores.Sum(s => attractiveness[s.Id]);
                        var activeWeights = new Dictionary<string, double>();
                        foreach (var s in activeStores)
                        {
                            activeWeights[s.Id] = (totalA > 0.0) ? (attractiveness[s.Id] / totalA) : (1.0 / activeStores.Count);
                        }

                        var distribution = DistributeDeterministically(
                            totalLeaving,
                            activeStores.Select(s => s.Id).ToList(),
                            activeWeights);

                        foreach (var kv in distribution)
                        {
                            string targetId = kv.Key;
                            long count = kv.Value;
                            if (count <= 0L) continue;

                            userDeltas[sf.Id] -= count;
                            migratedOut[sf.Id] += count;

                            userDeltas[targetId] += count;
                            migratedIn[targetId] += count;

                            allTransfers.Add(new StorefrontCompetitionResult.MigrationTransfer(
                                sf.Id,
                                targetId,
                                regionEnum,
                                count));
                        }
                    }

                    // ── Active storefronts competition (Rules 1, 2, 5) ─────────────
                    if (activeStores.Count >= 2)
                    {
                        foreach (var sf in activeStores)
                        {
                            var ub = sf.RegionalUsers[regionInt];
                            if (ub == null || ub.RegisteredUsers <= 0L)
                                continue;

                            // Users with 100% loyalty never leave active stores
                            if (ub.Loyalty >= 1.0f)
                                continue;

                            double myA = attractiveness[sf.Id];
                            var betterCompetitors = activeStores
                                .Where(s => attractiveness[s.Id] > myA)
                                .OrderBy(s => s.Id, StringComparer.Ordinal)
                                .ToList();

                            if (betterCompetitors.Count == 0)
                                continue;

                            double maxGap = betterCompetitors.Max(s => attractiveness[s.Id] - myA);
                            double gapNorm = Math.Max(0.0, Math.Min(1.0, maxGap));
                            double loyalty = Math.Max(0.0, Math.Min(1.0, ub.Loyalty));

                            const double BaseActiveRate = 0.05;
                            double outflowRate = BaseActiveRate * (1.0 - loyalty) * gapNorm;
                            long totalOutflow = (long)Math.Floor(ub.RegisteredUsers * outflowRate);
                            totalOutflow = Math.Min(totalOutflow, ub.RegisteredUsers);

                            if (totalOutflow <= 0L)
                                continue;

                            double totalAdvantage = betterCompetitors.Sum(s => attractiveness[s.Id] - myA);
                            var competitorWeights = new Dictionary<string, double>();
                            foreach (var s in betterCompetitors)
                            {
                                competitorWeights[s.Id] = (attractiveness[s.Id] - myA) / totalAdvantage;
                            }

                            var activeDistribution = DistributeDeterministically(
                                totalOutflow,
                                betterCompetitors.Select(s => s.Id).ToList(),
                                competitorWeights);

                            foreach (var kv in activeDistribution)
                            {
                                string targetId = kv.Key;
                                long count = kv.Value;
                                if (count <= 0L) continue;

                                userDeltas[sf.Id] -= count;
                                migratedOut[sf.Id] += count;

                                userDeltas[targetId] += count;
                                migratedIn[targetId] += count;

                                allTransfers.Add(new StorefrontCompetitionResult.MigrationTransfer(
                                    sf.Id,
                                    targetId,
                                    regionEnum,
                                    count));
                            }
                        }
                    }

                    // ── Apply changes to userbase & sync ActiveUsers ────────────────
                    foreach (var sf in regionalStores)
                    {
                        var ub = sf.RegionalUsers[regionInt];
                        long registeredBefore = ub.RegisteredUsers;
                        long activeBefore = ub.ActiveUsers;

                        long delta = userDeltas[sf.Id];
                        long registeredAfter = Math.Max(0L, registeredBefore + delta);
                        ub.RegisteredUsers = registeredAfter;

                        // Recalculate engagement rate & active users
                        double repNorm = Math.Max(0.0, Math.Min(100.0, sf.Reputation)) / 100.0;
                        double engagementRate = 0.40 + 0.30 * ub.Loyalty + 0.10 * repNorm;
                        engagementRate = Math.Max(0.0, Math.Min(1.0, engagementRate));

                        long activeAfter = (long)Math.Floor(registeredAfter * engagementRate);
                        if (registeredAfter > 0L && activeAfter == 0L)
                            activeAfter = 1L;
                        activeAfter = Math.Max(0L, Math.Min(registeredAfter, activeAfter));
                        ub.ActiveUsers = activeAfter;

                        // Update cumulative persistence tracking
                        long mIn = migratedIn[sf.Id];
                        long mOut = migratedOut[sf.Id];
                        if (mIn > 0L)
                        {
                            _data.StorefrontMigrationGains[sf.Id] =
                                _data.StorefrontMigrationGains.TryGetValue(sf.Id, out long currG) ? currG + mIn : mIn;
                        }
                        if (mOut > 0L)
                        {
                            _data.StorefrontMigrationLosses[sf.Id] =
                                _data.StorefrontMigrationLosses.TryGetValue(sf.Id, out long currL) ? currL + mOut : mOut;
                        }

                        double storeA = sf.IsActive && attractiveness.TryGetValue(sf.Id, out double aVal) ? aVal : 0.0;
                        allEntries.Add(new StorefrontCompetitionResult.StorefrontMigrationEntry(
                            sf.Id,
                            regionEnum,
                            registeredBefore,
                            registeredAfter,
                            mIn,
                            mOut,
                            activeBefore,
                            activeAfter,
                            storeA,
                            sf.IsActive));
                    }
                }

                _data.ProcessedCompetitionCycles.Add(cycleKey);

                if (allTransfers.Count > 0)
                {
                    Plugin.Log?.LogInfo(
                        $"[StorefrontManager] Competition Year={year} Month={month}: " +
                        $"{allTransfers.Count} transfer(s) executed, {allTransfers.Sum(t => t.UsersMigrated):N0} total users migrated across {sortedRegions.Count} region(s).");
                }

                return StorefrontCompetitionResult.Complete(month, year, cycleKey, allEntries, allTransfers);
            }
        }

        /// <summary>
        /// Deterministically allocates integer users among candidate storefronts using the Largest Remainder Method (Hamilton-Hare).
        /// </summary>
        private static Dictionary<string, long> DistributeDeterministically(
            long totalAmount,
            List<string> candidateIds,
            Dictionary<string, double> weights)
        {
            var result = new Dictionary<string, long>();
            if (candidateIds == null || candidateIds.Count == 0 || totalAmount <= 0L)
                return result;

            foreach (var id in candidateIds)
                result[id] = 0L;

            var remainders = new List<(string Id, double Remainder)>();
            long allocatedFloorSum = 0L;

            foreach (var id in candidateIds)
            {
                double w = weights != null && weights.TryGetValue(id, out double weightVal) ? weightVal : 0.0;
                double exact = totalAmount * w;
                long floorVal = (long)Math.Floor(exact);
                double rem = exact - floorVal;

                result[id] = floorVal;
                allocatedFloorSum += floorVal;
                remainders.Add((id, rem));
            }

            long leftover = totalAmount - allocatedFloorSum;
            if (leftover > 0L)
            {
                remainders.Sort((a, b) =>
                {
                    int cmp = b.Remainder.CompareTo(a.Remainder);
                    if (cmp != 0) return cmp;
                    return string.Compare(a.Id, b.Id, StringComparison.Ordinal);
                });

                for (int i = 0; i < leftover && i < remainders.Count; i++)
                {
                    result[remainders[i].Id] += 1L;
                }
            }

            return result;
        }

        // ------------------------------------------------------------------ //
        // IModSystem Lifecycle Implementation
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public void Initialize()
        {
            Initialize(Plugin.ModManager?.Events);
        }

        /// <summary>
        /// Explicit initialization overload accepting a custom or mock <see cref="EventBus"/>.
        /// </summary>
        public void Initialize(EventBus eventBus)
        {
            lock (_lock)
            {
                if (_isInitialized)
                {
                    Plugin.Log?.LogWarning("[StorefrontManager] Initialize called but StorefrontManager is already initialized. Skipping.");
                    return;
                }

                _isInitialized = true;

                if (eventBus != null)
                {
                    _eventSubscriptions.Add(eventBus.Subscribe<GameReleasedEvent>(OnGameReleased));
                    _eventSubscriptions.Add(eventBus.Subscribe<DigitalSalesRecordedEvent>(OnDigitalSalesRecorded));
                    Plugin.Log?.LogInfo("[StorefrontManager] Subscribed to GameReleasedEvent and DigitalSalesRecordedEvent.");
                }

                Plugin.Log?.LogInfo("[StorefrontManager] Initialized StorefrontManager successfully.");
            }
        }

        /// <inheritdoc />
        public void OnNewGame()
        {
            lock (_lock)
            {
                _data.ResetState();
                Plugin.Log?.LogInfo("[StorefrontManager] OnNewGame: Reset storefront state to clean baseline.");
            }
        }

        /// <inheritdoc />
        public void OnSaveLoaded()
        {
            lock (_lock)
            {
                var errors = _data.Validate();
                if (errors.Count > 0)
                {
                    Plugin.Log?.LogWarning($"[StorefrontManager] OnSaveLoaded: Integrity validation reported {errors.Count} issues: {string.Join("; ", errors)}");
                }

                Plugin.Log?.LogInfo($"[StorefrontManager] OnSaveLoaded: Restored {_data.Storefronts.Count} storefronts across {_data.Groups.Count} groups.");
            }
        }

        /// <inheritdoc />
        public void OnDayPassed(int day, int month, int year)
        {
            // Daily tick hook — reserved for future simulations
        }

        /// <summary>
        /// Executes the monthly financial settlement for staged storefront commissions.
        /// Debits the player for NPC store commissions via vanilla <c>Pay(amount, 25)</c>
        /// and credits the player for third-party games on player storefronts via vanilla <c>Earn(amount, 1)</c>.
        /// Retains sub-dollar fractional residuals in the pending dictionaries so no fractional cents are lost.
        /// Guarantees idempotency via deterministic cycle key <c>settlement_y{year}_m{month}</c>.
        /// </summary>
        /// <param name="month">In-game calendar month (1–12).</param>
        /// <param name="year">In-game calendar year.</param>
        /// <returns>A detailed <see cref="MonthlySettlementResult"/> record.</returns>
        public MonthlySettlementResult SettleMonthlyCommissions(int month, int year)
        {
            lock (_lock)
            {
                string cycleKey = $"settlement_y{year}_m{month}";

                if (_data.ProcessedSettlementCycles.Contains(cycleKey))
                {
                    Plugin.Log?.LogWarning($"[StorefrontManager] Monthly settlement for {cycleKey} has already been processed. Skipping duplicate settlement.");
                    return MonthlySettlementResult.Duplicate(month, year, cycleKey);
                }

                long totalNpcFeesToPay = 0L;
                var updatedPendingNpcFees = new Dictionary<string, decimal>();

                foreach (var kvp in _data.PendingNpcCommissionFees)
                {
                    string contractId = kvp.Key;
                    decimal pending = kvp.Value;
                    if (pending <= 0m) continue;

                    long payableInteger = (long)Math.Floor(pending);
                    decimal residual = pending - payableInteger;

                    totalNpcFeesToPay += payableInteger;

                    if (residual > 0m)
                    {
                        updatedPendingNpcFees[contractId] = residual;
                    }
                }

                long totalPlayerIncomeToEarn = 0L;
                var updatedPendingPlayerIncome = new Dictionary<string, decimal>();

                foreach (var kvp in _data.PendingPlayerCommissionIncome)
                {
                    string contractId = kvp.Key;
                    decimal pending = kvp.Value;
                    if (pending <= 0m) continue;

                    long earnableInteger = (long)Math.Floor(pending);
                    decimal residual = pending - earnableInteger;

                    totalPlayerIncomeToEarn += earnableInteger;

                    if (residual > 0m)
                    {
                        updatedPendingPlayerIncome[contractId] = residual;
                    }
                }

                // Call FinancialService (Category 25 for Expenses, Category 1 for Income)
                if (totalNpcFeesToPay > 0L)
                {
                    FinancialService?.Pay(totalNpcFeesToPay, 25);
                    Plugin.Log?.LogInfo($"[StorefrontManager] SettleMonthlyCommissions: Paid ${totalNpcFeesToPay:N0} in NPC storefront commission fees (Category 25).");
                }

                if (totalPlayerIncomeToEarn > 0L)
                {
                    FinancialService?.Earn(totalPlayerIncomeToEarn, 1);
                    Plugin.Log?.LogInfo($"[StorefrontManager] SettleMonthlyCommissions: Earned ${totalPlayerIncomeToEarn:N0} in player storefront commission income (Category 1).");
                }

                // Commit updated pending dictionaries and mark cycle key
                _data.PendingNpcCommissionFees = updatedPendingNpcFees;
                _data.PendingPlayerCommissionIncome = updatedPendingPlayerIncome;
                _data.ProcessedSettlementCycles.Add(cycleKey);

                decimal retainedNpcResidual = updatedPendingNpcFees.Values.Sum();
                decimal retainedPlayerResidual = updatedPendingPlayerIncome.Values.Sum();

                Plugin.Log?.LogInfo($"[StorefrontManager] Completed monthly settlement for {cycleKey}. Paid: ${totalNpcFeesToPay:N0} (Retained: ${retainedNpcResidual:F2}), Earned: ${totalPlayerIncomeToEarn:N0} (Retained: ${retainedPlayerResidual:F2}).");

                return MonthlySettlementResult.Success(
                    month,
                    year,
                    cycleKey,
                    totalNpcFeesToPay,
                    retainedNpcResidual,
                    totalPlayerIncomeToEarn,
                    retainedPlayerResidual);
            }
        }

        /// <inheritdoc />
        public void OnMonthPassed(int month, int year)
        {
            SimulateUserbaseGrowth(month, year);
            SimulateStorefrontCompetition(month, year);
            SettleMonthlyCommissions(month, year);
        }

        /// <inheritdoc />
        public void OnSave()
        {
            lock (_lock)
            {
                var errors = _data.Validate();
                if (errors.Count > 0)
                {
                    Plugin.Log?.LogWarning($"[StorefrontManager] OnSave: Validation anomaly detected: {string.Join("; ", errors)}");
                }
            }
        }

        /// <inheritdoc />
        public void OnShutdown()
        {
            lock (_lock)
            {
                foreach (var sub in _eventSubscriptions)
                {
                    try { sub.Dispose(); } catch { }
                }
                _eventSubscriptions.Clear();

                _isInitialized = false;
                Plugin.Log?.LogInfo("[StorefrontManager] OnShutdown: Cleaned up StorefrontManager.");
            }
        }

        // ------------------------------------------------------------------ //
        // IModSaveData Persistence Implementation
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public JToken SaveData()
        {
            lock (_lock)
            {
                return _data.SaveData();
            }
        }

        /// <inheritdoc />
        public void LoadData(JToken data)
        {
            lock (_lock)
            {
                _data.LoadData(data);
            }
        }

        /// <inheritdoc />
        public void ResetState()
        {
            lock (_lock)
            {
                _data.ResetState();
            }
        }

        // ------------------------------------------------------------------ //
        // IStorefrontGameplayService Implementation (Gameplay Layer)
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public bool IsDigitalStorefrontUnlocked()
        {
            return ProgressionService?.IsDigitalStorefrontUnlocked() ?? false;
        }

        /// <inheritdoc />
        public bool CanFoundPlayerStorefront(out string reason)
        {
            lock (_lock)
            {
                if (!IsDigitalStorefrontUnlocked())
                {
                    reason = $"Digital storefront features are locked until the digital era (February {VanillaProgressionService.DigitalEraUnlockYear} / unlock #{VanillaProgressionService.DigitalEraVanillaUnlockId}).";
                    return false;
                }

                if (!string.IsNullOrEmpty(_data.PlayerGroupId) && _data.Groups.ContainsKey(_data.PlayerGroupId))
                {
                    reason = $"Cannot found primary storefront: player already owns group '{_data.PlayerGroupId}'.";
                    return false;
                }

                reason = null;
                return true;
            }
        }

        /// <inheritdoc />
        public StorefrontOperationResult<StorefrontGroup> FoundPlayerStorefront(
            string displayName,
            float commissionRate = 0.30f,
            int? foundedYear = null,
            int? foundedMonth = null,
            string customStorefrontId = null)
        {
            lock (_lock)
            {
                if (!CanFoundPlayerStorefront(out string reason))
                {
                    return StorefrontOperationResult<StorefrontGroup>.Fail(reason);
                }

                int year = foundedYear ?? ProgressionService?.GetCurrentYear() ?? VanillaProgressionService.DigitalEraUnlockYear;
                int month = foundedMonth ?? ProgressionService?.GetCurrentMonth() ?? VanillaProgressionService.DigitalEraUnlockMonth;
                int devId = GetPlayerDeveloperId();

                string gid = "group_player";
                string sfid = string.IsNullOrWhiteSpace(customStorefrontId) ? "store_player_primary" : customStorefrontId.Trim();

                return CreatePlayerGroup(gid, devId, sfid, displayName, year, month, commissionRate);
            }
        }

        /// <inheritdoc />
        public bool CanCreateSubsidiary(out string reason)
        {
            lock (_lock)
            {
                if (!IsDigitalStorefrontUnlocked())
                {
                    reason = $"Digital storefront features are locked until the digital era (February {VanillaProgressionService.DigitalEraUnlockYear} / unlock #{VanillaProgressionService.DigitalEraVanillaUnlockId}).";
                    return false;
                }

                if (string.IsNullOrEmpty(_data.PlayerGroupId) || !_data.Groups.ContainsKey(_data.PlayerGroupId))
                {
                    reason = "Cannot create subsidiary: player does not own a primary storefront group yet.";
                    return false;
                }

                reason = null;
                return true;
            }
        }

        /// <inheritdoc />
        public StorefrontOperationResult<Models.Storefront> CreatePlayerSubsidiary(
            string displayName,
            float commissionRate = 0.30f,
            int tierLevel = 1,
            int? foundedYear = null,
            int? foundedMonth = null,
            string customStorefrontId = null)
        {
            lock (_lock)
            {
                if (!CanCreateSubsidiary(out string reason))
                {
                    return StorefrontOperationResult<Models.Storefront>.Fail(reason);
                }

                int year = foundedYear ?? ProgressionService?.GetCurrentYear() ?? VanillaProgressionService.DigitalEraUnlockYear;
                int month = foundedMonth ?? ProgressionService?.GetCurrentMonth() ?? VanillaProgressionService.DigitalEraUnlockMonth;

                int existingSubs = GetSubsidiaries(_data.PlayerGroupId).Count;
                string subSfId = string.IsNullOrWhiteSpace(customStorefrontId)
                    ? $"store_player_sub_{existingSubs + 1}"
                    : customStorefrontId.Trim();

                return CreateSubsidiaryStorefront(_data.PlayerGroupId, subSfId, displayName, year, month, commissionRate, tierLevel);
            }
        }

        /// <inheritdoc />
        public StorefrontOperationResult<Models.Storefront> UpgradePlayerStorefrontTier(
            string storefrontId,
            int targetTierLevel)
        {
            lock (_lock)
            {
                if (!IsPlayerOwnedStorefront(storefrontId))
                {
                    return StorefrontOperationResult<Models.Storefront>.Fail(
                        $"Cannot upgrade storefront: '{storefrontId}' is not owned by the player.");
                }

                if (!IsDigitalStorefrontUnlocked())
                {
                    return StorefrontOperationResult<Models.Storefront>.Fail(
                        "Digital storefront features are locked.");
                }

                return UpgradeStorefrontTier(storefrontId, targetTierLevel);
            }
        }

        /// <inheritdoc />
        public StorefrontOperationResult SetPlayerStorefrontActive(
            string storefrontId,
            bool isActive)
        {
            lock (_lock)
            {
                if (!IsPlayerOwnedStorefront(storefrontId))
                {
                    return StorefrontOperationResult.Fail(
                        $"Cannot modify storefront: '{storefrontId}' is not owned by the player.");
                }

                return SetStorefrontActive(storefrontId, isActive);
            }
        }

        /// <inheritdoc />
        public StorefrontOperationResult<DistributionContract> SignPlayerContract(
            int gameId,
            string storefrontId,
            bool isExclusive = false,
            float commissionDiscount = 0f,
            int? signedYear = null,
            int? signedMonth = null,
            string customContractId = null)
        {
            lock (_lock)
            {
                if (!IsDigitalStorefrontUnlocked())
                {
                    return StorefrontOperationResult<DistributionContract>.Fail(
                        "Digital storefront features are locked.");
                }

                if (string.IsNullOrWhiteSpace(storefrontId) || !_data.Storefronts.TryGetValue(storefrontId, out var sf) || sf == null)
                {
                    return StorefrontOperationResult<DistributionContract>.Fail(
                        $"Storefront with ID '{storefrontId}' does not exist.");
                }

                int year = signedYear ?? ProgressionService?.GetCurrentYear() ?? VanillaProgressionService.DigitalEraUnlockYear;
                int month = signedMonth ?? ProgressionService?.GetCurrentMonth() ?? VanillaProgressionService.DigitalEraUnlockMonth;
                string cid = string.IsNullOrWhiteSpace(customContractId)
                    ? $"contract_{gameId}_{storefrontId}_{year}"
                    : customContractId.Trim();

                float agreedRate = Math.Max(0f, Math.Min(0.70f, sf.CommissionRate - commissionDiscount));

                var contract = new DistributionContract
                {
                    Id = cid,
                    GameId = gameId,
                    StorefrontId = storefrontId,
                    DeveloperId = GetPlayerDeveloperId(),
                    AgreedCommissionRate = agreedRate,
                    SignedYear = year,
                    SignedMonth = month,
                    IsExclusiveContract = isExclusive,
                    ExclusivityEndYear = isExclusive ? year + 1 : 0,
                    ExclusivityEndMonth = isExclusive ? month : 1,
                    ListingStatus = ContractListingStatus.Active
                };

                return RegisterContract(contract);
            }
        }

        /// <inheritdoc />
        public StorefrontOperationResult TerminatePlayerContract(string contractId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(contractId) || !_data.Contracts.TryGetValue(contractId, out var contract) || contract == null)
                {
                    return StorefrontOperationResult.Fail($"Contract with ID '{contractId}' does not exist.");
                }

                bool ownsStore = IsPlayerOwnedStorefront(contract.StorefrontId);
                if (!ownsStore)
                {
                    return StorefrontOperationResult.Fail(
                        $"Cannot terminate contract '{contractId}': contract is not on a player-owned storefront.");
                }

                return TerminateContract(contractId);
            }
        }

        /// <inheritdoc />
        public bool IsPlayerOwnedStorefront(string storefrontId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(storefrontId))
                    return false;

                if (!_data.Storefronts.TryGetValue(storefrontId, out var sf) || sf == null)
                    return false;

                if (string.IsNullOrEmpty(_data.PlayerGroupId))
                    return false;

                return string.Equals(sf.GroupId, _data.PlayerGroupId, StringComparison.Ordinal)
                    && sf.Type != StorefrontType.NpcCompetitor;
            }
        }

        /// <inheritdoc />
        public bool IsPlayerOwnedGroup(string groupId)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(groupId))
                    return false;

                return string.Equals(_data.PlayerGroupId, groupId, StringComparison.Ordinal);
            }
        }
    }
}
