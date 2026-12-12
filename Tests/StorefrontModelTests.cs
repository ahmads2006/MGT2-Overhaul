using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.Storefront.Models;
using Newtonsoft.Json;

namespace MGT2_OverhaulMod.Tests
{
    /// <summary>
    /// Unit tests for Phase 3 Step 3: Digital Storefront data models, enums,
    /// tier registry, validation rules, and JSON round-trip serialisation.
    /// </summary>
    public static class StorefrontModelTests
    {
        private static TestRunner.TestContext _ctx;

        public static void Run(TestRunner.TestContext ctx)
        {
            _ctx = ctx;
            Console.WriteLine("--- Running Storefront Model Tests ---");

            RunEnumTests();
            RunStorefrontTierTests();
            RunStorefrontUserbaseTests();
            RunServerInstanceTests();
            RunHostingContractTests();
            RunServerInfrastructureTests();
            RunDistributionContractTests();
            RunStorefrontTests();
            RunStorefrontGroupTests();
            RunStorefrontSaveDataTests();
            RunJsonRoundTripTests();
        }

        // ================================================================== //
        // Enum sanity checks
        // ================================================================== //

        private static void RunEnumTests()
        {
            _ctx.Assert((int)StorefrontType.PlayerPrimary == 0,   "Enum: StorefrontType.PlayerPrimary == 0");
            _ctx.Assert((int)StorefrontType.PlayerSubsidiary == 1, "Enum: StorefrontType.PlayerSubsidiary == 1");
            _ctx.Assert((int)StorefrontType.NpcCompetitor == 2,   "Enum: StorefrontType.NpcCompetitor == 2");

            _ctx.Assert((int)RegionalMarket.Global == 0,       "Enum: RegionalMarket.Global == 0");
            _ctx.Assert((int)RegionalMarket.NorthAmerica == 1, "Enum: RegionalMarket.NorthAmerica == 1");
            _ctx.Assert((int)RegionalMarket.Europe == 2,       "Enum: RegionalMarket.Europe == 2");
            _ctx.Assert((int)RegionalMarket.Asia == 3,         "Enum: RegionalMarket.Asia == 3");

            _ctx.Assert((int)ServerTier.RackUnit == 0,       "Enum: ServerTier.RackUnit == 0");
            _ctx.Assert((int)ServerTier.BladeServer == 1,    "Enum: ServerTier.BladeServer == 1");
            _ctx.Assert((int)ServerTier.DataCenterUnit == 2, "Enum: ServerTier.DataCenterUnit == 2");

            _ctx.Assert((int)HostingProviderTier.BudgetCloud == 0,     "Enum: HostingProviderTier.BudgetCloud == 0");
            _ctx.Assert((int)HostingProviderTier.StandardTier == 1,    "Enum: HostingProviderTier.StandardTier == 1");
            _ctx.Assert((int)HostingProviderTier.EnterpriseCloud == 2, "Enum: HostingProviderTier.EnterpriseCloud == 2");

            _ctx.Assert((int)ContractListingStatus.Active == 0,     "Enum: ContractListingStatus.Active == 0");
            _ctx.Assert((int)ContractListingStatus.Delisted == 1,   "Enum: ContractListingStatus.Delisted == 1");
            _ctx.Assert((int)ContractListingStatus.Terminated == 2, "Enum: ContractListingStatus.Terminated == 2");
        }

        // ================================================================== //
        // StorefrontTier registry
        // ================================================================== //

        private static void RunStorefrontTierTests()
        {
            // Registry contains 5 tiers
            _ctx.Assert(StorefrontTier.All.Count == 5,
                "StorefrontTier: Registry contains exactly 5 tiers");

            // All expected levels present
            for (int l = 1; l <= 5; l++)
                _ctx.Assert(StorefrontTier.All.ContainsKey(l),
                    $"StorefrontTier: Level {l} is registered");

            // Tier 1 properties
            var t1 = StorefrontTier.Get(1);
            _ctx.Assert(t1.Level == 1,                  "StorefrontTier: T1 Level == 1");
            _ctx.Assert(!string.IsNullOrEmpty(t1.Name), "StorefrontTier: T1 Name is set");
            _ctx.Assert(t1.MonthlyMaintenanceCost > 0,  "StorefrontTier: T1 MaintenanceCost > 0");
            _ctx.Assert(t1.CompressionEfficiency > 0f && t1.CompressionEfficiency <= 1f,
                "StorefrontTier: T1 CompressionEfficiency in (0, 1]");
            _ctx.Assert(t1.AttractivenessBonus >= 0f,   "StorefrontTier: T1 AttractivenessBonus >= 0");

            // Tier 5 should be best-in-class
            var t5 = StorefrontTier.Get(5);
            _ctx.Assert(t5.CompressionEfficiency >= StorefrontTier.Get(1).CompressionEfficiency,
                "StorefrontTier: T5 CompressionEfficiency >= T1");
            _ctx.Assert(t5.AttractivenessBonus >= StorefrontTier.Get(1).AttractivenessBonus,
                "StorefrontTier: T5 AttractivenessBonus >= T1");
            _ctx.Assert(t5.MonthlyMaintenanceCost >= StorefrontTier.Get(1).MonthlyMaintenanceCost,
                "StorefrontTier: T5 MaintenanceCost >= T1");

            // Unknown tier falls back to Tier 1; raw int is NOT modified
            var fallback = StorefrontTier.Get(99);
            _ctx.Assert(fallback.Level == 1, "StorefrontTier: Unknown level 99 falls back to Tier 1");

            var fallback0 = StorefrontTier.Get(0);
            _ctx.Assert(fallback0.Level == 1, "StorefrontTier: Level 0 falls back to Tier 1");

            var fallbackNeg = StorefrontTier.Get(-5);
            _ctx.Assert(fallbackNeg.Level == 1, "StorefrontTier: Negative level falls back to Tier 1");
        }

        // ================================================================== //
        // StorefrontUserbase
        // ================================================================== //

        private static void RunStorefrontUserbaseTests()
        {
            var ub = new StorefrontUserbase();

            // Defaults
            _ctx.Assert(ub.Region == RegionalMarket.Global,  "Userbase: Default Region == Global");
            _ctx.Assert(ub.RegisteredUsers == 0,             "Userbase: Default RegisteredUsers == 0");
            _ctx.Assert(ub.ActiveUsers == 0,                 "Userbase: Default ActiveUsers == 0");
            _ctx.Assert(ub.Loyalty == 0.5f,                  "Userbase: Default Loyalty == 0.5");
            _ctx.Assert(ub.CumulativeDigitalDownloads == 0,  "Userbase: Default CumulativeDigitalDownloads == 0");

            // Valid state
            ub.RegisteredUsers = 1000;
            ub.ActiveUsers = 500;
            ub.Loyalty = 0.7f;
            ub.CumulativeDigitalDownloads = 200;
            _ctx.Assert(ub.Validate().Count == 0, "Userbase: Valid instance has no errors");

            // ActiveUsers > RegisteredUsers
            ub.ActiveUsers = 1001;
            _ctx.Assert(ub.Validate().Any(e => e.Contains("ActiveUsers")),
                "Userbase: Reject ActiveUsers > RegisteredUsers");
            ub.ActiveUsers = 500;

            // Negative RegisteredUsers
            ub.RegisteredUsers = -1;
            _ctx.Assert(ub.Validate().Any(e => e.Contains("RegisteredUsers")),
                "Userbase: Reject negative RegisteredUsers");
            ub.RegisteredUsers = 1000;

            // Loyalty out of range
            ub.Loyalty = 1.01f;
            _ctx.Assert(ub.Validate().Any(e => e.Contains("Loyalty")),
                "Userbase: Reject Loyalty > 1");
            ub.Loyalty = -0.01f;
            _ctx.Assert(ub.Validate().Any(e => e.Contains("Loyalty")),
                "Userbase: Reject Loyalty < 0");
            ub.Loyalty = 0.5f;

            // Negative downloads
            ub.CumulativeDigitalDownloads = -1;
            _ctx.Assert(ub.Validate().Any(e => e.Contains("CumulativeDigitalDownloads")),
                "Userbase: Reject negative CumulativeDigitalDownloads");
        }

        // ================================================================== //
        // ServerInstance
        // ================================================================== //

        private static void RunServerInstanceTests()
        {
            var s = new ServerInstance
            {
                Id = Guid.NewGuid().ToString(),
                Tier = ServerTier.BladeServer,
                AssignedRegion = RegionalMarket.Europe,
                PurchaseYear = 1990,
                PurchaseMonth = 6,
                PurchaseCost = 50_000m,
                MonthlyPowerAndMaintenanceCost = 500m,
                MaxConcurrentBandwidthCapacity = 1000f,
                Health = 0.9f
            };

            // Valid
            _ctx.Assert(s.Validate().Count == 0, "ServerInstance: Valid instance has no errors");

            // Effective bandwidth
            float expected = 1000f * 0.9f;
            _ctx.Assert(Math.Abs(s.EffectiveBandwidthMbps - expected) < 0.001f,
                "ServerInstance: EffectiveBandwidthMbps = Capacity * Health");

            // Health == 0 → zero effective bandwidth
            s.Health = 0f;
            _ctx.Assert(s.EffectiveBandwidthMbps == 0f,
                "ServerInstance: Health=0 yields zero effective bandwidth");
            s.Health = 0.9f;

            // Empty Id
            s.Id = "";
            _ctx.Assert(s.Validate().Any(e => e.Contains("Id")),
                "ServerInstance: Reject empty Id");
            s.Id = Guid.NewGuid().ToString();

            // Year before 1976
            s.PurchaseYear = 1975;
            _ctx.Assert(s.Validate().Any(e => e.Contains("PurchaseYear")),
                "ServerInstance: Reject PurchaseYear < 1976");
            s.PurchaseYear = 1990;

            // Invalid month
            s.PurchaseMonth = 0;
            _ctx.Assert(s.Validate().Any(e => e.Contains("PurchaseMonth")),
                "ServerInstance: Reject PurchaseMonth == 0");
            s.PurchaseMonth = 13;
            _ctx.Assert(s.Validate().Any(e => e.Contains("PurchaseMonth")),
                "ServerInstance: Reject PurchaseMonth == 13");
            s.PurchaseMonth = 6;

            // Negative cost
            s.PurchaseCost = -1m;
            _ctx.Assert(s.Validate().Any(e => e.Contains("PurchaseCost")),
                "ServerInstance: Reject negative PurchaseCost");
            s.PurchaseCost = 50_000m;

            // Zero or negative bandwidth capacity
            s.MaxConcurrentBandwidthCapacity = 0f;
            _ctx.Assert(s.Validate().Any(e => e.Contains("MaxConcurrentBandwidthCapacity")),
                "ServerInstance: Reject MaxConcurrentBandwidthCapacity <= 0");
            s.MaxConcurrentBandwidthCapacity = 1000f;

            // Health out of range
            s.Health = 1.01f;
            _ctx.Assert(s.Validate().Any(e => e.Contains("Health")),
                "ServerInstance: Reject Health > 1");
            s.Health = -0.01f;
            _ctx.Assert(s.Validate().Any(e => e.Contains("Health")),
                "ServerInstance: Reject Health < 0");
        }

        // ================================================================== //
        // HostingContract
        // ================================================================== //

        private static void RunHostingContractTests()
        {
            var c = new HostingContract
            {
                Id = Guid.NewGuid().ToString(),
                ProviderTier = HostingProviderTier.StandardTier,
                Region = RegionalMarket.NorthAmerica,
                BandwidthCommitment = 500f,
                MonthlyTransferAllowanceGb = 10_000f,
                BaseMonthlyFee = 2_000m,
                OverageCostPerGigabyte = 0.05m,
                StartYear = 1995,
                StartMonth = 3,
                DurationMonths = 12
            };

            _ctx.Assert(c.Validate().Count == 0, "HostingContract: Valid instance has no errors");

            // Overage calculation
            decimal noOverage = c.CalculateOverageFee(5_000f);
            _ctx.Assert(noOverage == 0m, "HostingContract: No overage fee within allowance");

            decimal withOverage = c.CalculateOverageFee(11_000f);
            decimal expected = (decimal)(11_000f - c.MonthlyTransferAllowanceGb) * c.OverageCostPerGigabyte;
            _ctx.Assert(withOverage == expected,
                $"HostingContract: Overage fee correct (expected {expected}, got {withOverage})");

            // Validation failures
            c.BandwidthCommitment = 0f;
            _ctx.Assert(c.Validate().Any(e => e.Contains("BandwidthCommitment")),
                "HostingContract: Reject BandwidthCommitment <= 0");
            c.BandwidthCommitment = 500f;

            c.BaseMonthlyFee = -1m;
            _ctx.Assert(c.Validate().Any(e => e.Contains("BaseMonthlyFee")),
                "HostingContract: Reject negative BaseMonthlyFee");
            c.BaseMonthlyFee = 2_000m;

            c.DurationMonths = 0;
            _ctx.Assert(c.Validate().Any(e => e.Contains("DurationMonths")),
                "HostingContract: Reject DurationMonths < 1");
            c.DurationMonths = 12;

            c.StartYear = 1975;
            _ctx.Assert(c.Validate().Any(e => e.Contains("StartYear")),
                "HostingContract: Reject StartYear < 1976");
        }

        // ================================================================== //
        // ServerInfrastructure
        // ================================================================== //

        private static void RunServerInfrastructureTests()
        {
            var server = new ServerInstance
            {
                Id = Guid.NewGuid().ToString(),
                PurchaseYear = 1995, PurchaseMonth = 1,
                PurchaseCost = 10_000m,
                MonthlyPowerAndMaintenanceCost = 200m,
                MaxConcurrentBandwidthCapacity = 600f,
                Health = 1.0f
            };

            var contract = new HostingContract
            {
                Id = Guid.NewGuid().ToString(),
                BandwidthCommitment = 400f,
                MonthlyTransferAllowanceGb = 5_000f,
                BaseMonthlyFee = 500m,
                OverageCostPerGigabyte = 0.10m,
                StartYear = 1995, StartMonth = 1,
                DurationMonths = 6
            };

            var infra = new ServerInfrastructure
            {
                Id = Guid.NewGuid().ToString(),
                GroupId = Guid.NewGuid().ToString(),
                TargetBandwidthMarginPercent = 0.20f,
                OwnedServers = new List<ServerInstance> { server },
                ActiveHostingContracts = new List<HostingContract> { contract }
            };

            _ctx.Assert(infra.Validate().Count == 0, "ServerInfrastructure: Valid instance has no errors");

            // Bandwidth aggregation
            _ctx.Assert(Math.Abs(infra.TotalOwnedServerBandwidthMbps - 600f) < 0.001f,
                "ServerInfrastructure: TotalOwnedServerBandwidthMbps == 600");
            _ctx.Assert(Math.Abs(infra.TotalHostedBandwidthMbps - 400f) < 0.001f,
                "ServerInfrastructure: TotalHostedBandwidthMbps == 400");
            _ctx.Assert(Math.Abs(infra.TotalAvailableBandwidthMbps - 1000f) < 0.001f,
                "ServerInfrastructure: TotalAvailableBandwidthMbps == 1000");
            _ctx.Assert(Math.Abs(infra.TotalMonthlyTransferAllowanceGb - 5_000f) < 0.001f,
                "ServerInfrastructure: TotalMonthlyTransferAllowanceGb == 5000");

            // Empty infra is still valid
            var empty = new ServerInfrastructure
            {
                Id = Guid.NewGuid().ToString(),
                GroupId = Guid.NewGuid().ToString()
            };
            _ctx.Assert(empty.Validate().Count == 0, "ServerInfrastructure: Empty lists are valid");
            _ctx.Assert(empty.TotalAvailableBandwidthMbps == 0f,
                "ServerInfrastructure: Empty infra has zero bandwidth");

            // Invalid margin
            infra.TargetBandwidthMarginPercent = 1.5f;
            _ctx.Assert(infra.Validate().Any(e => e.Contains("TargetBandwidthMarginPercent")),
                "ServerInfrastructure: Reject TargetBandwidthMarginPercent > 1");
        }

        // ================================================================== //
        // DistributionContract
        // ================================================================== //

        private static void RunDistributionContractTests()
        {
            var c = new DistributionContract
            {
                Id = Guid.NewGuid().ToString(),
                GameId = 42,
                StorefrontId = Guid.NewGuid().ToString(),
                DeveloperId = 1,
                AgreedCommissionRate = 0.30f,
                ListingStatus = ContractListingStatus.Active,
                IsExclusiveContract = true,
                ExclusivityEndYear = 2000,
                ExclusivityEndMonth = 6,
                UpfrontExclusivityAdvance = 500_000m,
                SignedYear = 1998,
                SignedMonth = 1
            };

            _ctx.Assert(c.Validate().Count == 0, "DistributionContract: Valid exclusive contract has no errors");

            // IsExclusivityWindowActive — before expiry
            _ctx.Assert(c.IsExclusivityWindowActive(1999, 12),
                "DistributionContract: Exclusivity active before end date");
            // At exact end date
            _ctx.Assert(c.IsExclusivityWindowActive(2000, 6),
                "DistributionContract: Exclusivity active on exact end month");
            // After expiry
            _ctx.Assert(!c.IsExclusivityWindowActive(2000, 7),
                "DistributionContract: Exclusivity expired after end date");

            // Non-exclusive contract returns false
            c.IsExclusiveContract = false;
            _ctx.Assert(!c.IsExclusivityWindowActive(1999, 1),
                "DistributionContract: Non-exclusive contract always returns false for exclusivity");
            c.IsExclusiveContract = true;

            // Delisted contract exclusivity window inactive
            c.ListingStatus = ContractListingStatus.Delisted;
            _ctx.Assert(!c.IsExclusivityWindowActive(1999, 12),
                "DistributionContract: Delisted contract exclusivity inactive");
            c.ListingStatus = ContractListingStatus.Active;

            // Commission rate boundaries
            c.AgreedCommissionRate = 0.70f;
            _ctx.Assert(c.Validate().Count == 0, "DistributionContract: CommissionRate == 0.70 is valid");
            c.AgreedCommissionRate = 0.71f;
            _ctx.Assert(c.Validate().Any(e => e.Contains("AgreedCommissionRate")),
                "DistributionContract: Reject CommissionRate > 0.70");
            c.AgreedCommissionRate = -0.01f;
            _ctx.Assert(c.Validate().Any(e => e.Contains("AgreedCommissionRate")),
                "DistributionContract: Reject CommissionRate < 0");
            c.AgreedCommissionRate = 0.30f;

            // Exclusivity end year before signed year
            c.ExclusivityEndYear = 1997;
            _ctx.Assert(c.Validate().Any(e => e.Contains("Exclusivity end date")),
                "DistributionContract: Reject ExclusivityEndYear < SignedYear");
            c.ExclusivityEndYear = 2000;

            // Exclusivity end date with same year but earlier month (e.g. Dec 2025 signed, Mar 2025 end)
            c.SignedYear = 2025;
            c.SignedMonth = 12;
            c.ExclusivityEndYear = 2025;
            c.ExclusivityEndMonth = 3;
            _ctx.Assert(c.Validate().Any(e => e.Contains("Exclusivity end date")),
                "DistributionContract: Reject ExclusivityEndMonth < SignedMonth in same year");

            // Exclusivity end date same year and same month is valid
            c.ExclusivityEndMonth = 12;
            _ctx.Assert(c.Validate().Count == 0,
                "DistributionContract: ExclusivityEndMonth == SignedMonth in same year is valid");

            // Reset back
            c.SignedYear = 1998;
            c.SignedMonth = 1;
            c.ExclusivityEndYear = 2000;
            c.ExclusivityEndMonth = 6;

            // SignedYear before 1976
            c.SignedYear = 1975;
            _ctx.Assert(c.Validate().Any(e => e.Contains("SignedYear")),
                "DistributionContract: Reject SignedYear < 1976");
        }

        // ================================================================== //
        // Storefront
        // ================================================================== //

        private static void RunStorefrontTests()
        {
            var sf = new Storefront
            {
                Id = Guid.NewGuid().ToString(),
                GroupId = Guid.NewGuid().ToString(),
                DisplayName = "GameVault",
                Type = StorefrontType.PlayerPrimary,
                TierLevel = 3,
                FoundedYear = 1992,
                FoundedMonth = 4,
                CommissionRate = 0.25f,
                Reputation = 65f,
                IsActive = true
            };

            _ctx.Assert(sf.Validate().Count == 0, "Storefront: Valid instance has no errors");

            // Tier resolution
            var tier = sf.GetTier();
            _ctx.Assert(tier.Level == 3, "Storefront: GetTier() resolves to Tier 3");

            // Unknown tier preserved — raw int stays 99, falls back to Tier 1
            sf.TierLevel = 99;
            var fallback = sf.GetTier();
            _ctx.Assert(fallback.Level == 1, "Storefront: GetTier() falls back to Tier 1 for TierLevel=99");
            _ctx.Assert(sf.TierLevel == 99, "Storefront: Raw TierLevel preserved as 99 (not overwritten)");
            sf.TierLevel = 3;

            // CommissionRate boundaries
            sf.CommissionRate = 0.70f;
            _ctx.Assert(sf.Validate().Count == 0, "Storefront: CommissionRate == 0.70 is valid");
            sf.CommissionRate = 0.71f;
            _ctx.Assert(sf.Validate().Any(e => e.Contains("CommissionRate")),
                "Storefront: Reject CommissionRate > 0.70");
            sf.CommissionRate = -0.01f;
            _ctx.Assert(sf.Validate().Any(e => e.Contains("CommissionRate")),
                "Storefront: Reject CommissionRate < 0");
            sf.CommissionRate = 0.25f;

            // Reputation boundaries
            sf.Reputation = 0f;
            _ctx.Assert(sf.Validate().Count == 0, "Storefront: Reputation == 0 is valid");
            sf.Reputation = 100f;
            _ctx.Assert(sf.Validate().Count == 0, "Storefront: Reputation == 100 is valid");
            sf.Reputation = 100.1f;
            _ctx.Assert(sf.Validate().Any(e => e.Contains("Reputation")),
                "Storefront: Reject Reputation > 100");
            sf.Reputation = -0.1f;
            _ctx.Assert(sf.Validate().Any(e => e.Contains("Reputation")),
                "Storefront: Reject Reputation < 0");
            sf.Reputation = 65f;

            // FoundedYear < 1976
            sf.FoundedYear = 1975;
            _ctx.Assert(sf.Validate().Any(e => e.Contains("FoundedYear")),
                "Storefront: Reject FoundedYear < 1976");
            sf.FoundedYear = 1992;

            // Empty DisplayName
            sf.DisplayName = "";
            _ctx.Assert(sf.Validate().Any(e => e.Contains("DisplayName")),
                "Storefront: Reject empty DisplayName");
            sf.DisplayName = "GameVault";
        }

        // ================================================================== //
        // StorefrontGroup
        // ================================================================== //

        private static void RunStorefrontGroupTests()
        {
            string primaryId = Guid.NewGuid().ToString();
            string subId1    = Guid.NewGuid().ToString();
            string subId2    = Guid.NewGuid().ToString();

            var group = new StorefrontGroup
            {
                Id = Guid.NewGuid().ToString(),
                OwnerDeveloperId = 1,
                PrimaryStorefrontId = primaryId,
                SubsidiaryStorefrontIds = new List<string> { subId1, subId2 },
                InfrastructureId = Guid.NewGuid().ToString()
            };

            _ctx.Assert(group.Validate().Count == 0, "StorefrontGroup: Valid instance has no errors");

            // Primary ID duplicated in subsidiaries
            group.SubsidiaryStorefrontIds.Add(primaryId);
            _ctx.Assert(group.Validate().Any(e => e.Contains("SubsidiaryStorefrontIds")),
                "StorefrontGroup: Reject primary ID duplicated in SubsidiaryStorefrontIds");
            group.SubsidiaryStorefrontIds.Remove(primaryId);

            // Duplicate subsidiary IDs
            group.SubsidiaryStorefrontIds.Add(subId1);
            _ctx.Assert(group.Validate().Any(e => e.Contains("duplicate")),
                "StorefrontGroup: Reject duplicate subsidiary IDs");
            group.SubsidiaryStorefrontIds = new List<string> { subId1, subId2 };

            // Empty PrimaryStorefrontId
            group.PrimaryStorefrontId = "";
            _ctx.Assert(group.Validate().Any(e => e.Contains("PrimaryStorefrontId")),
                "StorefrontGroup: Reject empty PrimaryStorefrontId");
            group.PrimaryStorefrontId = primaryId;

            // Empty InfrastructureId
            group.InfrastructureId = "";
            _ctx.Assert(group.Validate().Any(e => e.Contains("InfrastructureId")),
                "StorefrontGroup: Reject empty InfrastructureId");
        }

        // ================================================================== //
        // StorefrontSaveData
        // ================================================================== //

        private static void RunStorefrontSaveDataTests()
        {
            // CreateDefault
            var def = StorefrontSaveData.CreateDefault();
            _ctx.Assert(def.Version == 1,                        "StorefrontSaveData: CreateDefault Version == 1");
            _ctx.Assert(def.PlayerGroupId == null,               "StorefrontSaveData: CreateDefault PlayerGroupId is null");
            _ctx.Assert(def.Groups.Count == 0,                   "StorefrontSaveData: CreateDefault Groups is empty");
            _ctx.Assert(def.Storefronts.Count == 0,              "StorefrontSaveData: CreateDefault Storefronts is empty");
            _ctx.Assert(def.Infrastructures.Count == 0,          "StorefrontSaveData: CreateDefault Infrastructures is empty");
            _ctx.Assert(def.Contracts.Count == 0,                "StorefrontSaveData: CreateDefault Contracts is empty");
            _ctx.Assert(def.PendingNpcCommissionFees.Count == 0, "StorefrontSaveData: CreateDefault PendingFees is empty");

            // CreateForLegacySave
            var legacy = StorefrontSaveData.CreateForLegacySave();
            _ctx.Assert(legacy.Version == 1, "StorefrontSaveData: CreateForLegacySave Version == 1");

            // ResetState
            var data = BuildValidSaveData();
            _ctx.Assert(data.Validate().Count == 0, "StorefrontSaveData: Fully wired instance is valid");
            data.ResetState();
            _ctx.Assert(data.PlayerGroupId == null,    "StorefrontSaveData: ResetState clears PlayerGroupId");
            _ctx.Assert(data.Groups.Count == 0,        "StorefrontSaveData: ResetState clears Groups");
            _ctx.Assert(data.Storefronts.Count == 0,   "StorefrontSaveData: ResetState clears Storefronts");
            _ctx.Assert(data.Infrastructures.Count == 0, "StorefrontSaveData: ResetState clears Infrastructures");
            _ctx.Assert(data.Contracts.Count == 0,     "StorefrontSaveData: ResetState clears Contracts");
            _ctx.Assert(data.PendingNpcCommissionFees.Count == 0, "StorefrontSaveData: ResetState clears PendingFees");

            // Referential integrity: dangling PlayerGroupId
            var broken = BuildValidSaveData();
            broken.PlayerGroupId = "nonexistent-group";
            _ctx.Assert(broken.Validate().Any(e => e.Contains("PlayerGroupId")),
                "StorefrontSaveData: Detects dangling PlayerGroupId");

            // Negative pending fee
            var withFee = BuildValidSaveData();
            string contractId = withFee.Contracts.Keys.First();
            withFee.PendingNpcCommissionFees[contractId] = -1m;
            _ctx.Assert(withFee.Validate().Any(e => e.Contains("PendingNpcCommissionFees")),
                "StorefrontSaveData: Detects negative PendingNpcCommissionFee");

            // Pending fee referencing unknown contract
            withFee.PendingNpcCommissionFees["unknown-contract"] = 100m;
            _ctx.Assert(withFee.Validate().Any(e => e.Contains("unknown-contract")),
                "StorefrontSaveData: Detects pending fee for unknown contract ID");
        }

        // ================================================================== //
        // JSON round-trip serialisation
        // ================================================================== //

        private static void RunJsonRoundTripTests()
        {
            // --- StorefrontUserbase ---
            var ub = new StorefrontUserbase
            {
                Region = RegionalMarket.Asia,
                RegisteredUsers = 50_000L,
                ActiveUsers = 20_000L,
                Loyalty = 0.8f,
                CumulativeDigitalDownloads = 5_000L
            };
            string ubJson = JsonConvert.SerializeObject(ub, Formatting.Indented);
            var ub2 = JsonConvert.DeserializeObject<StorefrontUserbase>(ubJson);
            _ctx.Assert(ub2.Region == RegionalMarket.Asia,          "JSON: Userbase.Region round-trip");
            _ctx.Assert(ub2.RegisteredUsers == 50_000L,             "JSON: Userbase.RegisteredUsers round-trip");
            _ctx.Assert(ub2.ActiveUsers == 20_000L,                 "JSON: Userbase.ActiveUsers round-trip");
            _ctx.Assert(Math.Abs(ub2.Loyalty - 0.8f) < 0.0001f,    "JSON: Userbase.Loyalty round-trip");
            _ctx.Assert(ub2.CumulativeDigitalDownloads == 5_000L,   "JSON: Userbase.CumulativeDigitalDownloads round-trip");

            // --- StorefrontSaveData full round-trip ---
            var data = BuildValidSaveData();
            string json = data.Serialize();

            var data2 = StorefrontSaveData.CreateDefault();
            data2.Deserialize(json);

            _ctx.Assert(data2.Version == data.Version, "JSON: StorefrontSaveData.Version preserved");
            _ctx.Assert(data2.PlayerGroupId == data.PlayerGroupId, "JSON: StorefrontSaveData.PlayerGroupId preserved");
            _ctx.Assert(data2.Groups.Count == data.Groups.Count, "JSON: Groups count preserved");
            _ctx.Assert(data2.Storefronts.Count == data.Storefronts.Count, "JSON: Storefronts count preserved");
            _ctx.Assert(data2.Infrastructures.Count == data.Infrastructures.Count, "JSON: Infrastructures count preserved");
            _ctx.Assert(data2.Contracts.Count == data.Contracts.Count, "JSON: Contracts count preserved");

            // Validate rehydrated data
            _ctx.Assert(data2.Validate().Count == 0, "JSON: Rehydrated StorefrontSaveData is valid");

            // Unknown TierLevel round-trip: raw int must survive serialisation
            string sfId = data2.Storefronts.Keys.First();
            data2.Storefronts[sfId].TierLevel = 99;
            string json3 = data2.Serialize();
            var data3 = StorefrontSaveData.CreateDefault();
            data3.Deserialize(json3);
            _ctx.Assert(data3.Storefronts[sfId].TierLevel == 99,
                "JSON: Unknown TierLevel=99 preserved across round-trip");
            _ctx.Assert(data3.Storefronts[sfId].GetTier().Level == 1,
                "JSON: GetTier() still falls back to Tier 1 for TierLevel=99 after round-trip");

            // IModSaveData contract: Deserialize(null) throws
            bool threw = false;
            try { data2.Deserialize(null); }
            catch (ArgumentException) { threw = true; }
            _ctx.Assert(threw, "JSON: Deserialize(null) throws ArgumentException");

            // IModSaveData contract: Deserialize("") throws
            threw = false;
            try { data2.Deserialize(""); }
            catch (ArgumentException) { threw = true; }
            _ctx.Assert(threw, "JSON: Deserialize(\"\") throws ArgumentException");
        }

        // ================================================================== //
        // Helpers
        // ================================================================== //

        /// <summary>Builds a fully wired, referentially consistent StorefrontSaveData for tests.</summary>
        private static StorefrontSaveData BuildValidSaveData()
        {
            string groupId  = Guid.NewGuid().ToString();
            string sfId     = Guid.NewGuid().ToString();
            string infraId  = Guid.NewGuid().ToString();
            string serverId = Guid.NewGuid().ToString();
            string hcId     = Guid.NewGuid().ToString();
            string contractId = Guid.NewGuid().ToString();

            var server = new ServerInstance
            {
                Id = serverId,
                PurchaseYear = 1992, PurchaseMonth = 1,
                PurchaseCost = 20_000m,
                MonthlyPowerAndMaintenanceCost = 300m,
                MaxConcurrentBandwidthCapacity = 800f,
                Health = 1.0f
            };

            var hc = new HostingContract
            {
                Id = hcId,
                BandwidthCommitment = 200f,
                MonthlyTransferAllowanceGb = 2_000f,
                BaseMonthlyFee = 800m,
                OverageCostPerGigabyte = 0.08m,
                StartYear = 1992, StartMonth = 1,
                DurationMonths = 24
            };

            var infra = new ServerInfrastructure
            {
                Id = infraId,
                GroupId = groupId,
                TargetBandwidthMarginPercent = 0.20f,
                OwnedServers = new List<ServerInstance> { server },
                ActiveHostingContracts = new List<HostingContract> { hc }
            };

            var storefront = new Storefront
            {
                Id = sfId,
                GroupId = groupId,
                DisplayName = "TestStore",
                Type = StorefrontType.PlayerPrimary,
                TierLevel = 2,
                FoundedYear = 1992,
                FoundedMonth = 1,
                CommissionRate = 0.30f,
                Reputation = 50f,
                IsActive = true,
                ActiveDistributionContractIds = new List<string> { contractId }
            };

            var group = new StorefrontGroup
            {
                Id = groupId,
                OwnerDeveloperId = 1,
                PrimaryStorefrontId = sfId,
                SubsidiaryStorefrontIds = new List<string>(),
                InfrastructureId = infraId
            };

            var contract = new DistributionContract
            {
                Id = contractId,
                GameId = 1,
                StorefrontId = sfId,
                DeveloperId = 1,
                AgreedCommissionRate = 0.30f,
                ListingStatus = ContractListingStatus.Active,
                IsExclusiveContract = false,
                SignedYear = 1992,
                SignedMonth = 1
            };

            return new StorefrontSaveData
            {
                Version = 1,
                PlayerGroupId = groupId,
                Groups = new Dictionary<string, StorefrontGroup> { [groupId] = group },
                Storefronts = new Dictionary<string, Storefront> { [sfId] = storefront },
                Infrastructures = new Dictionary<string, ServerInfrastructure> { [infraId] = infra },
                Contracts = new Dictionary<string, DistributionContract> { [contractId] = contract },
                PendingNpcCommissionFees = new Dictionary<string, decimal>()
            };
        }
    }
}
