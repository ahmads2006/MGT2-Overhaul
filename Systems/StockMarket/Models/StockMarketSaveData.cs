using System;
using System.Collections.Generic;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.StockMarket.Models
{
    /// <summary>
    /// Root persistence DTO for the Stock Market system.
    /// Registered with <c>SaveManager</c> under <see cref="SaveKey"/> = "StockMarket".
    /// Stored atomically in the mod sidecar JSON envelope without modifying vanilla save binaries.
    /// </summary>
    public sealed class StockMarketSaveData : IModSaveData
    {
        // ------------------------------------------------------------------ //
        // IModSaveData
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string SaveKey => "StockMarket";

        // ------------------------------------------------------------------ //
        // Persisted properties
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Schema version for forward-compatibility detection.
        /// Current version: 1.
        /// </summary>
        public int Version { get; set; } = 1;

        /// <summary>
        /// All registered stock companies indexed by CompanyId.
        /// </summary>
        public Dictionary<int, StockCompany> Companies { get; set; } =
            new Dictionary<int, StockCompany>();

        /// <summary>
        /// All investor portfolios indexed by InvestorId.
        /// </summary>
        public Dictionary<int, SharePortfolio> Portfolios { get; set; } =
            new Dictionary<int, SharePortfolio>();

        /// <summary>
        /// Historical log of stock ledger transactions.
        /// </summary>
        public List<StockTransaction> Transactions { get; set; } =
            new List<StockTransaction>();

        /// <summary>
        /// Next sequence counter for generating unique transaction IDs.
        /// </summary>
        public long NextTransactionId { get; set; } = 1L;

        /// <summary>
        /// Deterministic cycle keys of processed dividend distributions to guarantee idempotency.
        /// Format: "div_{companyId}_y{year}_m{month}".
        /// </summary>
        public HashSet<string> ProcessedDividendCycles { get; set; } =
            new HashSet<string>();

        /// <summary>
        /// Completed full-ownership acquisitions indexed by company ID.
        /// </summary>
        public Dictionary<int, CorporateAcquisition> Acquisitions { get; set; } =
            new Dictionary<int, CorporateAcquisition>();

        /// <summary>
        /// NPC investor cash accounts and behavior profiles.
        /// </summary>
        public Dictionary<int, NpcInvestorAccount> NpcInvestors { get; set; } =
            new Dictionary<int, NpcInvestorAccount>();

        /// <summary>
        /// Monthly simulation cycles already executed, formatted as "npc_y{year}_m{month}".
        /// </summary>
        public HashSet<string> ProcessedNpcMarketCycles { get; set; } =
            new HashSet<string>();

        /// <summary>
        /// Net trade reserve accumulated from NPC purchases of public-float shares.
        /// NPC sales to public float are limited to this reserve.
        /// </summary>
        public long NpcMarketReserveCash { get; set; }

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
            if (data == null)
            {
                ResetState();
                return;
            }

            try
            {
                var loaded = data.ToObject<StockMarketSaveData>();
                if (loaded == null)
                {
                    ResetState();
                    return;
                }

                Version = loaded.Version;
                Companies = loaded.Companies ?? new Dictionary<int, StockCompany>();
                Portfolios = loaded.Portfolios ?? new Dictionary<int, SharePortfolio>();
                Transactions = loaded.Transactions ?? new List<StockTransaction>();
                NextTransactionId = Math.Max(1L, loaded.NextTransactionId);
                ProcessedDividendCycles = loaded.ProcessedDividendCycles ?? new HashSet<string>();
                Acquisitions = loaded.Acquisitions ?? new Dictionary<int, CorporateAcquisition>();
                NpcInvestors = loaded.NpcInvestors ?? new Dictionary<int, NpcInvestorAccount>();
                ProcessedNpcMarketCycles = loaded.ProcessedNpcMarketCycles ?? new HashSet<string>();
                NpcMarketReserveCash = Math.Max(0L, loaded.NpcMarketReserveCash);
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
            Version = 1;
            Companies.Clear();
            Portfolios.Clear();
            Transactions.Clear();
            NextTransactionId = 1L;
            ProcessedDividendCycles.Clear();
            Acquisitions.Clear();
            NpcInvestors.Clear();
            ProcessedNpcMarketCycles.Clear();
            NpcMarketReserveCash = 0L;
        }

        // ------------------------------------------------------------------ //
        // Factory & Validation
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Creates a clean, default instance of the Stock Market save data.
        /// </summary>
        public static StockMarketSaveData CreateDefault()
        {
            return new StockMarketSaveData();
        }

        /// <summary>
        /// Performs referential integrity, bounds, and consistency checks across companies,
        /// portfolios, holdings, and transactions without modifying state.
        /// </summary>
        /// <returns>A list of diagnostic validation errors, or empty if valid.</returns>
        public List<string> Validate()
        {
            var errors = new List<string>();

            // 1. Validate companies
            foreach (var kvp in Companies)
            {
                if (kvp.Key != kvp.Value.CompanyId)
                {
                    errors.Add($"Companies dictionary key {kvp.Key} mismatch with CompanyId {kvp.Value.CompanyId}.");
                }

                if (!kvp.Value.IsValid(out var companyErr))
                {
                    errors.Add($"Company {kvp.Key} failed validation: {companyErr}");
                }
            }

            // 2. Validate portfolios and calculate total allocated shares per company
            var allocatedSharesPerCompany = new Dictionary<int, long>();

            foreach (var pKvp in Portfolios)
            {
                int investorId = pKvp.Key;
                var portfolio = pKvp.Value;

                if (investorId != portfolio.InvestorId)
                {
                    errors.Add($"Portfolios dictionary key {investorId} mismatch with InvestorId {portfolio.InvestorId}.");
                }

                if (!portfolio.IsValid(out var portErr))
                {
                    errors.Add($"Portfolio for investor {investorId} failed validation: {portErr}");
                }

                foreach (var hKvp in portfolio.Holdings)
                {
                    int compId = hKvp.Key;
                    var holding = hKvp.Value;

                    // Referential integrity check: holding must reference a known company
                    if (!Companies.ContainsKey(compId))
                    {
                        errors.Add($"Portfolio {investorId} holds shares in unlisted/unregistered company {compId}.");
                        continue;
                    }

                    if (!allocatedSharesPerCompany.TryGetValue(compId, out var currentAllocated))
                    {
                        allocatedSharesPerCompany[compId] = holding.Shares;
                    }
                    else
                    {
                        allocatedSharesPerCompany[compId] = currentAllocated + holding.Shares;
                    }
                }
            }

            // 3. Verify total issued share limits
            foreach (var kvp in allocatedSharesPerCompany)
            {
                int compId = kvp.Key;
                long totalAllocated = kvp.Value;

                if (Companies.TryGetValue(compId, out var company))
                {
                    long totalIssued = totalAllocated + company.FloatShares;
                    if (totalIssued > company.TotalShares)
                    {
                        errors.Add($"Company {compId} exceeds total authorized shares: Allocated ({totalAllocated}) + Float ({company.FloatShares}) = {totalIssued} > TotalShares ({company.TotalShares}).");
                    }
                }
            }

            // 4. Validate transactions
            foreach (var tx in Transactions)
            {
                if (tx.TransactionId < 0)
                {
                    errors.Add($"Transaction #{tx.TransactionId} has negative TransactionId.");
                }

                if (tx.ShareQuantity <= 0)
                {
                    errors.Add($"Transaction #{tx.TransactionId} has non-positive ShareQuantity: {tx.ShareQuantity}.");
                }

                if (tx.ExecutionPrice < 0m)
                {
                    errors.Add($"Transaction #{tx.TransactionId} has negative ExecutionPrice: {tx.ExecutionPrice}.");
                }
            }

            foreach (var acquisitionEntry in Acquisitions)
            {
                var acquisition = acquisitionEntry.Value;
                if (acquisition == null)
                {
                    errors.Add($"Acquisition entry {acquisitionEntry.Key} is null.");
                    continue;
                }

                if (acquisitionEntry.Key != acquisition.CompanyId)
                    errors.Add($"Acquisition key {acquisitionEntry.Key} mismatch with CompanyId {acquisition.CompanyId}.");
                if (!Companies.TryGetValue(acquisition.CompanyId, out var acquiredCompany))
                {
                    errors.Add($"Acquisition references unknown company {acquisition.CompanyId}.");
                    continue;
                }
                if (acquisition.AcquirerInvestorId < 0 ||
                    acquisition.TotalShares != acquiredCompany.TotalShares ||
                    acquisition.Year < 1976 ||
                    acquisition.Month < 1 ||
                    acquisition.Month > 12)
                {
                    errors.Add($"Acquisition record for company {acquisition.CompanyId} is invalid.");
                }

                long acquirerShares = Portfolios.TryGetValue(acquisition.AcquirerInvestorId, out var acquirer)
                    ? acquirer.GetShares(acquisition.CompanyId)
                    : 0L;
                long totalAllocated = 0L;
                bool totalAllocatedValid = true;
                try
                {
                    checked
                    {
                        foreach (var portfolio in Portfolios.Values)
                            totalAllocated += portfolio.GetShares(acquisition.CompanyId);
                    }
                }
                catch (OverflowException)
                {
                    totalAllocatedValid = false;
                }
                if (!totalAllocatedValid ||
                    acquirerShares != acquiredCompany.TotalShares ||
                    totalAllocated != acquiredCompany.TotalShares ||
                    acquiredCompany.FloatShares != 0L)
                {
                    errors.Add($"Acquisition record for company {acquisition.CompanyId} does not match full ledger ownership.");
                }
            }

            foreach (var investorEntry in NpcInvestors)
            {
                var investor = investorEntry.Value;
                if (investor == null)
                {
                    errors.Add($"NPC investor entry {investorEntry.Key} is null.");
                    continue;
                }

                if (investorEntry.Key != investor.InvestorId ||
                    investor.InvestorId < 0 ||
                    investor.CashBalance < 0L ||
                    (investor.Behavior != NpcInvestorBehavior.Conservative &&
                     investor.Behavior != NpcInvestorBehavior.Balanced &&
                     investor.Behavior != NpcInvestorBehavior.Aggressive))
                {
                    errors.Add($"NPC investor account {investorEntry.Key} is invalid.");
                }

                if (Portfolios.ContainsKey(investor.InvestorId) &&
                    (investor.InvestorId == 0 || investor.InvestorId == 1))
                {
                    errors.Add($"NPC investor ID {investor.InvestorId} conflicts with the player ID range.");
                }
            }

            if (NpcMarketReserveCash < 0L)
                errors.Add("NPC market reserve cash cannot be negative.");

            return errors;
        }
    }
}
