using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.StockMarket.Acquisitions;
using MGT2_OverhaulMod.Systems.StockMarket.Dividends;
using MGT2_OverhaulMod.Systems.StockMarket.Models;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;
using MGT2_OverhaulMod.Systems.StockMarket.Trading;
using MGT2_OverhaulMod.Systems.StockMarket.Valuation;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.StockMarket
{
    /// <summary>
    /// Core coordinator and ledger service for the Stock Market system.
    /// Implements <see cref="IModSystem"/> for lifecycle coordination,
    /// <see cref="IModSaveData"/> for isolated sidecar persistence, and
    /// <see cref="IStockMarketService"/> for share allocation and ownership ledger queries.
    /// </summary>
    public class StockMarketManager : IModSystem, IModSaveData, IStockMarketService
    {
        public const int StockPurchaseExpenseCategory = 25;
        public const int StockSaleIncomeCategory = 1;
        public const int FirstNpcInvestorId = 2_000_000_000;

        private const long ConservativeNpcStartingCash = 5_000_000L;
        private const long BalancedNpcStartingCash = 20_000_000L;
        private const long AggressiveNpcStartingCash = 50_000_000L;
        private const decimal MaximumNpcPriceImpact = 0.02m;

        private readonly object _lock = new object();
        private StockMarketSaveData _data = StockMarketSaveData.CreateDefault();
        private readonly IValuationService _valuationService;
        private readonly IVanillaCompanyDataProvider _companyDataProvider;
        private readonly IStockFinancialService _financialService;
        private bool _isInitialized;

        /// <summary>
        /// Proportional transaction fee rate applied to equity trades (e.g. 0.005 for 0.5%).
        /// </summary>
        public decimal TransactionFeeRate { get; set; } = 0.005m;

        /// <summary>
        /// Minimum fixed transaction fee in USD per execution ($5.00).
        /// </summary>
        public decimal MinTransactionFee { get; set; } = 5.00m;

        /// <summary>
        /// Proportional underwriting fee rate applied to capital raised in an IPO (e.g. 0.05 for 5.0%).
        /// </summary>
        public decimal IpoUnderwritingFeeRate { get; set; } = 0.05m;

        /// <summary>
        /// Minimum fixed underwriting and exchange listing fee in USD ($10,000).
        /// </summary>
        public decimal MinIpoFee { get; set; } = 10_000m;

        /// <summary>
        /// Creates a new StockMarketManager instance with optional custom valuation service, data providers, and financial service.
        /// </summary>
        public StockMarketManager(
            IValuationService valuationService = null,
            IVanillaCompanyDataProvider companyDataProvider = null,
            IStockFinancialService financialService = null)
        {
            _companyDataProvider = companyDataProvider ?? new VanillaCompanyDataProvider();
            _valuationService = valuationService ?? new FundamentalValuationService(_companyDataProvider);
            _financialService = financialService ?? new VanillaStockFinancialService();
        }

        /// <summary>
        /// The active company valuation and pricing service.
        /// </summary>
        public IValuationService ValuationService => _valuationService;

        /// <summary>
        /// The vanilla company data provider.
        /// </summary>
        public IVanillaCompanyDataProvider CompanyDataProvider => _companyDataProvider;

        /// <summary>
        /// The active stock market financial execution service.
        /// </summary>
        public IStockFinancialService FinancialService => _financialService;

        // ------------------------------------------------------------------ //
        // IModSystem Properties
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string Id => "StockMarket.Manager";

        /// <inheritdoc />
        public string Name => "Stock Market Manager";

        /// <inheritdoc />
        public int Priority => 10;

        // ------------------------------------------------------------------ //
        // IModSaveData Properties
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string SaveKey => "StockMarket";

        // ------------------------------------------------------------------ //
        // State Accessors
        // ------------------------------------------------------------------ //

        /// <summary>Whether <see cref="Initialize"/> has completed.</summary>
        public bool IsInitialized => _isInitialized;

        /// <summary>
        /// Provides direct read-only access to the internal save data snapshot.
        /// Primarily used by tests and diagnostic tools.
        /// </summary>
        public StockMarketSaveData Data
        {
            get
            {
                lock (_lock)
                {
                    return _data;
                }
            }
        }

        // ------------------------------------------------------------------ //
        // IStockMarketService Implementation
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public StockMarketOperationResult RegisterCompany(StockCompany company)
        {
            if (company == null)
                return StockMarketOperationResult.Fail("Company specification cannot be null.");

            if (!company.IsValid(out var errorReason))
                return StockMarketOperationResult.Fail($"Company validation failed: {errorReason}");

            lock (_lock)
            {
                if (_data.Companies.ContainsKey(company.CompanyId))
                    return StockMarketOperationResult.Fail($"Company with ID {company.CompanyId} is already registered.");

                _data.Companies[company.CompanyId] = company;
                return StockMarketOperationResult.Ok();
            }
        }

        /// <inheritdoc />
        public StockMarketOperationResult AllocateInitialShares(
            int companyId,
            int ownerInvestorId,
            long ownerShares,
            long floatShares,
            int year,
            int month)
        {
            if (companyId < 0)
                return StockMarketOperationResult.Fail($"Invalid CompanyId {companyId}: cannot be negative.");
            if (ownerInvestorId < 0)
                return StockMarketOperationResult.Fail($"Invalid OwnerInvestorId {ownerInvestorId}: cannot be negative.");
            if (ownerShares < 0)
                return StockMarketOperationResult.Fail($"Owner shares cannot be negative ({ownerShares}).");
            if (floatShares < 0)
                return StockMarketOperationResult.Fail($"Float shares cannot be negative ({floatShares}).");
            if (month < 1 || month > 12)
                return StockMarketOperationResult.Fail($"Month must be between 1 and 12, got {month}.");

            lock (_lock)
            {
                if (!_data.Companies.TryGetValue(companyId, out var company))
                    return StockMarketOperationResult.Fail($"Company {companyId} is not registered.");

                long totalRequested = checked(ownerShares + floatShares);
                if (totalRequested > company.TotalShares)
                {
                    return StockMarketOperationResult.Fail(
                        $"Requested initial allocation ({totalRequested:N0} shares: {ownerShares:N0} owner + {floatShares:N0} float) exceeds total authorized shares ({company.TotalShares:N0}).");
                }

                // Check existing allocations in other portfolios
                long alreadyAllocated = GetTotalAllocatedInvestorShares_NoLock(companyId);
                if (checked(alreadyAllocated + totalRequested) > company.TotalShares)
                {
                    return StockMarketOperationResult.Fail(
                        $"Allocation exceeds total authorized shares. Already allocated: {alreadyAllocated:N0}, Requested: {totalRequested:N0}, Total: {company.TotalShares:N0}.");
                }

                // 1. Update company float
                company.FloatShares = floatShares;

                // 2. Allocate owner shares
                if (ownerShares > 0L)
                {
                    if (!_data.Portfolios.TryGetValue(ownerInvestorId, out var portfolio))
                    {
                        portfolio = new SharePortfolio(ownerInvestorId);
                        _data.Portfolios[ownerInvestorId] = portfolio;
                    }

                    portfolio.SetShares(companyId, ownerShares, company.ParValue);

                    // Record initial issuance transaction
                    long txId = _data.NextTransactionId++;
                    var tx = new StockTransaction(
                        txId,
                        companyId,
                        ownerInvestorId,
                        -1, // Seller = Treasury / Initial issuance
                        ownerShares,
                        company.ParValue,
                        year,
                        month,
                        StockTransactionType.InitialIssuance,
                        "Initial founder share allocation");
                    _data.Transactions.Add(tx);
                }

                // 3. Record float allocation transaction if any
                if (floatShares > 0L)
                {
                    long floatTxId = _data.NextTransactionId++;
                    var floatTx = new StockTransaction(
                        floatTxId,
                        companyId,
                        -1, // Float pool
                        -1, // Treasury
                        floatShares,
                        company.ParValue,
                        year,
                        month,
                        StockTransactionType.FloatAllocation,
                        "Initial public float share allocation");
                    _data.Transactions.Add(floatTx);
                }

                return StockMarketOperationResult.Ok();
            }
        }

        /// <inheritdoc />
        public ShareDistribution GetShareDistribution(int companyId)
        {
            lock (_lock)
            {
                if (!_data.Companies.TryGetValue(companyId, out var company))
                    return null;

                var shareholders = new List<ShareholderInfo>();
                long allocatedInvestorShares = 0L;

                foreach (var portfolio in _data.Portfolios.Values)
                {
                    long shares = portfolio.GetShares(companyId);
                    if (shares > 0L)
                    {
                        allocatedInvestorShares += shares;
                        decimal pct = company.TotalShares > 0L ? (decimal)shares / company.TotalShares * 100m : 0m;
                        var tier = ShareholderTierCalculator.CalculateTier(pct);

                        shareholders.Add(new ShareholderInfo(
                            portfolio.InvestorId,
                            portfolio.InvestorName,
                            shares,
                            pct,
                            tier));
                    }
                }

                // Sort shareholders by shares descending, then investor ID ascending
                shareholders.Sort((a, b) =>
                {
                    int cmp = b.SharesOwned.CompareTo(a.SharesOwned);
                    return cmp != 0 ? cmp : a.InvestorId.CompareTo(b.InvestorId);
                });

                return new ShareDistribution(
                    company.CompanyId,
                    company.CompanyName,
                    company.TotalShares,
                    company.FloatShares,
                    allocatedInvestorShares,
                    shareholders);
            }
        }

        /// <inheritdoc />
        public SharePortfolio GetPortfolio(int investorId)
        {
            lock (_lock)
            {
                if (_data.Portfolios.TryGetValue(investorId, out var portfolio))
                    return portfolio.Clone();

                // Return a clean empty portfolio for querying
                return new SharePortfolio(investorId);
            }
        }

        /// <inheritdoc />
        public decimal CalculateOwnershipPercentage(int companyId, int investorId)
        {
            lock (_lock)
            {
                if (!_data.Companies.TryGetValue(companyId, out var company) || company.TotalShares <= 0L)
                    return 0m;

                if (!_data.Portfolios.TryGetValue(investorId, out var portfolio))
                    return 0m;

                long shares = portfolio.GetShares(companyId);
                if (shares <= 0L)
                    return 0m;

                return (decimal)shares / company.TotalShares * 100m;
            }
        }

        /// <inheritdoc />
        public ShareholderTier GetOwnershipTier(int companyId, int investorId)
        {
            decimal pct = CalculateOwnershipPercentage(companyId, investorId);
            return ShareholderTierCalculator.CalculateTier(pct);
        }

        /// <inheritdoc />
        public TakeoverQuote GetTakeoverQuote(int companyId, int investorId)
        {
            lock (_lock)
            {
                var quote = new TakeoverQuote
                {
                    CompanyId = companyId,
                    InvestorId = investorId
                };

                if (companyId < 0 || investorId < 0)
                {
                    quote.ReasonCannotComplete = "Company and investor IDs must be non-negative.";
                    return quote;
                }

                if (!_data.Companies.TryGetValue(companyId, out var company))
                {
                    quote.ReasonCannotComplete = $"Company {companyId} is not registered.";
                    return quote;
                }

                quote.TotalShares = company.TotalShares;
                quote.PublicFloatShares = company.FloatShares;
                quote.InvestorShares = _data.Portfolios.TryGetValue(investorId, out var portfolio)
                    ? portfolio.GetShares(companyId)
                    : 0L;

                long allocatedShares = 0L;
                long otherInvestorShares = 0L;
                try
                {
                    checked
                    {
                        foreach (var holding in _data.Portfolios.Values)
                        {
                            long held = holding.GetShares(companyId);
                            allocatedShares += held;
                            if (holding.InvestorId != investorId)
                                otherInvestorShares += held;
                        }

                        quote.UnissuedShares = company.TotalShares - allocatedShares - company.FloatShares;
                    }
                }
                catch (OverflowException)
                {
                    quote.ReasonCannotComplete = "Recorded shareholder totals exceed supported limits.";
                    return quote;
                }

                quote.OtherInvestorShares = otherInvestorShares;
                if (company.TotalShares <= 0L || quote.UnissuedShares < 0L)
                {
                    quote.ReasonCannotComplete = "Company share allocation is invalid.";
                    return quote;
                }

                quote.OwnershipPercentage = (decimal)quote.InvestorShares / company.TotalShares * 100m;
                quote.OwnershipTier = ShareholderTierCalculator.CalculateTier(quote.OwnershipPercentage);
                quote.RemainingSharesForFullOwnership = company.TotalShares - quote.InvestorShares;
                quote.AlreadyAcquired = _data.Acquisitions.ContainsKey(companyId);

                if (quote.AlreadyAcquired)
                {
                    var acquisition = _data.Acquisitions[companyId];
                    quote.VanillaSynchronizationPending = acquisition.VanillaSyncPending;
                    quote.ReasonCannotComplete = $"Company {companyId} already has a recorded full acquisition.";
                    return quote;
                }

                if (quote.InvestorShares != company.TotalShares)
                {
                    quote.ReasonCannotComplete =
                        $"Investor {investorId} needs {quote.RemainingSharesForFullOwnership:N0} more shares for full ownership.";
                    return quote;
                }

                if (company.FloatShares != 0L || otherInvestorShares != 0L || quote.UnissuedShares != 0L ||
                    allocatedShares != company.TotalShares)
                {
                    quote.ReasonCannotComplete =
                        "Full acquisition requires every authorized share to be issued and held by the acquiring investor.";
                    return quote;
                }

                quote.CanCompleteAcquisition = true;
                return quote;
            }
        }

        /// <inheritdoc />
        public StockMarketOperationResult ValidateTakeover(int companyId, int investorId)
        {
            if (companyId < 0 || investorId < 0)
                return StockMarketOperationResult.Fail("Company and investor IDs must be non-negative.");

            var quote = GetTakeoverQuote(companyId, investorId);
            return quote.CanCompleteAcquisition
                ? StockMarketOperationResult.Ok()
                : StockMarketOperationResult.Fail(quote.ReasonCannotComplete);
        }

        /// <inheritdoc />
        public AcquisitionResult ProcessAcquisition(int companyId, int acquirerInvestorId, int year, int month)
        {
            if (companyId < 0)
                return AcquisitionResult.Failed(companyId, acquirerInvestorId, $"Invalid CompanyId {companyId}.");
            if (acquirerInvestorId < 0)
                return AcquisitionResult.Failed(companyId, acquirerInvestorId, $"Invalid investor ID {acquirerInvestorId}.");
            if (year < 1976 || month < 1 || month > 12)
                return AcquisitionResult.Failed(companyId, acquirerInvestorId, "Acquisition date is invalid.");

            lock (_lock)
            {
                if (!_data.Companies.TryGetValue(companyId, out var company))
                    return AcquisitionResult.Failed(companyId, acquirerInvestorId, $"Company {companyId} is not registered.");

                if (_data.Acquisitions.ContainsKey(companyId))
                    return AcquisitionResult.Failed(companyId, acquirerInvestorId, $"Company {companyId} already has a recorded acquisition.");

                if (!TryPrepareAcquisition_NoLock(company, acquirerInvestorId, year, month, _data.NextTransactionId, out var acquisition, out var transaction, out var error))
                    return AcquisitionResult.Failed(companyId, acquirerInvestorId, error);

                _data.Acquisitions.Add(companyId, acquisition);
                _data.Transactions.Add(transaction);
                _data.NextTransactionId++;
                SynchronizeAcquisition_NoLock(acquisition);
                return ToAcquisitionResult(acquisition);
            }
        }

        /// <inheritdoc />
        public StockMarketOperationResult ValidateShareAllocation(int companyId, int investorId, long shareQuantity)
        {
            if (companyId < 0)
                return StockMarketOperationResult.Fail($"Invalid CompanyId {companyId}: cannot be negative.");
            if (investorId < 0)
                return StockMarketOperationResult.Fail($"Invalid InvestorId {investorId}: cannot be negative.");
            if (shareQuantity <= 0L)
                return StockMarketOperationResult.Fail($"ShareQuantity must be strictly positive ({shareQuantity}).");

            lock (_lock)
            {
                if (!_data.Companies.TryGetValue(companyId, out var company))
                    return StockMarketOperationResult.Fail($"Company {companyId} is not registered.");

                long alreadyAllocated = GetTotalAllocatedInvestorShares_NoLock(companyId);
                long currentInvestorShares = _data.Portfolios.TryGetValue(investorId, out var p) ? p.GetShares(companyId) : 0L;

                // New total if adding shareQuantity
                long newTotal = checked(alreadyAllocated + company.FloatShares + shareQuantity);
                if (newTotal > company.TotalShares)
                {
                    long available = Math.Max(0L, company.TotalShares - alreadyAllocated - company.FloatShares);
                    return StockMarketOperationResult.Fail(
                        $"Cannot allocate {shareQuantity:N0} shares for company {companyId}: exceeds available shares. Only {available:N0} unissued/unallocated shares remaining (Total: {company.TotalShares:N0}, Allocated: {alreadyAllocated:N0}, Float: {company.FloatShares:N0}).");
                }

                return StockMarketOperationResult.Ok();
            }
        }

        /// <inheritdoc />
        public bool IsCompanyRegistered(int companyId)
        {
            lock (_lock)
            {
                return _data.Companies.ContainsKey(companyId);
            }
        }

        /// <inheritdoc />
        public StockCompany GetCompany(int companyId)
        {
            lock (_lock)
            {
                _data.Companies.TryGetValue(companyId, out var company);
                return company;
            }
        }

        /// <inheritdoc />
        public IReadOnlyCollection<StockCompany> GetAllCompanies()
        {
            lock (_lock)
            {
                return _data.Companies.Values.ToList().AsReadOnly();
            }
        }

        // ------------------------------------------------------------------ //
        // Valuation & Pricing Simulation
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Calculates the full fundamental valuation breakdown for the specified company.
        /// </summary>
        public ValuationResult GetCompanyValuation(int companyId, int year, int month)
        {
            return _valuationService.CalculateCompanyValuation(companyId, year, month);
        }

        /// <summary>
        /// Recalculates and updates the execution share price for a registered company based on its
        /// latest valuation and circulating issued shares. Delisted companies are skipped.
        /// </summary>
        public decimal UpdateCompanySharePrice(int companyId, int year, int month)
        {
            lock (_lock)
            {
                if (!_data.Companies.TryGetValue(companyId, out var company))
                    return 0m;

                if (company.ListingStatus == StockListingStatus.Delisted)
                    return company.SharePrice;

                long allocated = GetTotalAllocatedInvestorShares_NoLock(companyId);
                long issuedShares = allocated + company.FloatShares;

                var valuation = _valuationService.CalculateCompanyValuation(companyId, year, month);
                decimal newPrice = _valuationService.CalculateSharePrice(valuation.FinalCompanyValue, issuedShares, company.ParValue);

                company.SharePrice = newPrice;
                return newPrice;
            }
        }

        /// <summary>
        /// Simulates the monthly price update cycle for all registered, non-delisted companies.
        /// </summary>
        public void UpdateAllCompanySharePrices(int year, int month)
        {
            lock (_lock)
            {
                foreach (var company in _data.Companies.Values)
                {
                    if (company.ListingStatus == StockListingStatus.Delisted)
                        continue;

                    long allocated = GetTotalAllocatedInvestorShares_NoLock(company.CompanyId);
                    long issuedShares = allocated + company.FloatShares;

                    var valuation = _valuationService.CalculateCompanyValuation(company.CompanyId, year, month);
                    decimal newPrice = _valuationService.CalculateSharePrice(valuation.FinalCompanyValue, issuedShares, company.ParValue);

                    company.SharePrice = newPrice;
                }
            }
        }

        /// <summary>
        /// Runs the deterministic fundamental-price update and one bounded NPC trading cycle.
        /// Duplicate calls for the same calendar month are ignored.
        /// </summary>
        public bool SimulateNpcMarket(int year, int month)
        {
            if (year < 1976 || month < 1 || month > 12)
                return false;

            lock (_lock)
            {
                string cycleKey = $"npc_y{year}_m{month}";
                if (_data.ProcessedNpcMarketCycles.Contains(cycleKey))
                    return false;

                EnsureNpcInvestorAccounts_NoLock();

                var fundamentalPrices = new Dictionary<int, decimal>();
                var previousPrices = new Dictionary<int, decimal>();
                foreach (var company in _data.Companies.Values.OrderBy(company => company.CompanyId))
                {
                    if (company.ListingStatus == StockListingStatus.Delisted)
                        continue;

                    try
                    {
                        previousPrices[company.CompanyId] = company.SharePrice;
                        long allocated = GetTotalAllocatedInvestorShares_NoLock(company.CompanyId);
                        long issuedShares = checked(allocated + company.FloatShares);
                        var valuation = _valuationService.CalculateCompanyValuation(company.CompanyId, year, month);
                        decimal fairPrice = _valuationService.CalculateSharePrice(
                            valuation.FinalCompanyValue,
                            issuedShares,
                            company.ParValue);
                        if (company.ListingStatus == StockListingStatus.PubliclyTraded)
                            fundamentalPrices[company.CompanyId] = fairPrice;
                        else
                            company.SharePrice = fairPrice;
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogWarning(
                            $"[StockMarket] Monthly valuation failed for company {company.CompanyId}; NPC trading skipped for it: {ex.Message}");
                    }
                }

                var netNpcShares = new Dictionary<int, long>();
                foreach (var investor in _data.NpcInvestors.Values.OrderBy(investor => investor.InvestorId).ToList())
                {
                    try
                    {
                        SimulateNpcInvestor_NoLock(investor, year, month, fundamentalPrices, netNpcShares);
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogWarning(
                            $"[StockMarket] NPC investor {investor.InvestorId} failed during {year}/{month:D2}: {ex.Message}");
                    }
                }

                foreach (var fundamental in fundamentalPrices)
                {
                    if (!_data.Companies.TryGetValue(fundamental.Key, out var company) ||
                        company.TotalShares <= 0L)
                    {
                        continue;
                    }

                    long netShares = netNpcShares.TryGetValue(fundamental.Key, out var sharePressure)
                        ? sharePressure
                        : 0L;
                    decimal demandImpact = (decimal)netShares / company.TotalShares * 0.05m;
                    demandImpact = Math.Max(-MaximumNpcPriceImpact, Math.Min(MaximumNpcPriceImpact, demandImpact));
                    decimal priorDeviation = previousPrices.TryGetValue(fundamental.Key, out var previousPrice) &&
                        fundamental.Value > 0m
                        ? (previousPrice / fundamental.Value) - 1m
                        : 0m;
                    decimal totalImpact = Math.Max(
                        -MaximumNpcPriceImpact,
                        Math.Min(MaximumNpcPriceImpact, priorDeviation * 0.5m + demandImpact));
                    decimal adjustedPrice = fundamental.Value * (1m + totalImpact);
                    company.SharePrice = Math.Round(
                        Math.Max(FundamentalValuationService.MinSharePriceFloor,
                            Math.Min(FundamentalValuationService.MaxSharePriceCeiling, adjustedPrice)),
                        2,
                        MidpointRounding.AwayFromZero);
                }

                _data.ProcessedNpcMarketCycles.Add(cycleKey);
                return true;
            }
        }

        // ------------------------------------------------------------------ //
        // Trading Operations Implementation
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Determines whether the given investor identifier corresponds to the human player.
        /// </summary>
        public bool IsPlayerInvestor(int investorId)
        {
            return investorId == 0 || investorId == _financialService.GetPlayerDeveloperId();
        }

        /// <inheritdoc />
        public StockTradeQuote GetBuyQuote(int companyId, long shareQuantity)
        {
            lock (_lock)
            {
                var quote = new StockTradeQuote
                {
                    CompanyId = companyId,
                    ShareQuantity = shareQuantity,
                    FeeRate = TransactionFeeRate,
                    IsBuy = true
                };

                if (!_data.Companies.TryGetValue(companyId, out var company))
                {
                    quote.CanExecute = false;
                    quote.ReasonCannotExecute = $"Company with ID {companyId} is not registered.";
                    return quote;
                }

                quote.CompanyName = company.CompanyName;
                quote.TickerSymbol = company.TickerSymbol;
                quote.SharePrice = company.SharePrice > 0m ? company.SharePrice : company.ParValue;
                quote.AvailableShares = company.FloatShares;

                if (shareQuantity <= 0L)
                {
                    quote.CanExecute = false;
                    quote.ReasonCannotExecute = $"Share quantity must be strictly positive, got {shareQuantity}.";
                    return quote;
                }

                if (company.ListingStatus != StockListingStatus.PubliclyTraded)
                {
                    quote.CanExecute = false;
                    quote.ReasonCannotExecute = $"Company {companyId} is not publicly traded (Listing status: {company.ListingStatus}).";
                    return quote;
                }

                decimal gross = (decimal)shareQuantity * quote.SharePrice;
                decimal fee = Math.Max(MinTransactionFee, Math.Round(gross * TransactionFeeRate, 2));
                decimal net = gross + fee;

                quote.TransactionFee = fee;
                quote.NetTotal = net;

                if (shareQuantity > company.FloatShares)
                {
                    quote.CanExecute = false;
                    quote.ReasonCannotExecute = $"Insufficient public float shares. Requested: {shareQuantity:N0}, Available float: {company.FloatShares:N0}.";
                    return quote;
                }

                long playerCash = _financialService.GetPlayerMoney();
                long requiredCash = (long)Math.Ceiling(net);
                if (playerCash < requiredCash)
                {
                    quote.CanExecute = false;
                    quote.ReasonCannotExecute = $"Insufficient funds to purchase {shareQuantity:N0} shares. Required: ${requiredCash:N0}, Available: ${playerCash:N0}.";
                    return quote;
                }

                quote.CanExecute = true;
                return quote;
            }
        }

        /// <inheritdoc />
        public StockTradeQuote GetSellQuote(int companyId, int sellerInvestorId, long shareQuantity)
        {
            lock (_lock)
            {
                var quote = new StockTradeQuote
                {
                    CompanyId = companyId,
                    ShareQuantity = shareQuantity,
                    FeeRate = TransactionFeeRate,
                    IsBuy = false
                };

                if (!_data.Companies.TryGetValue(companyId, out var company))
                {
                    quote.CanExecute = false;
                    quote.ReasonCannotExecute = $"Company with ID {companyId} is not registered.";
                    return quote;
                }

                quote.CompanyName = company.CompanyName;
                quote.TickerSymbol = company.TickerSymbol;
                quote.SharePrice = company.SharePrice > 0m ? company.SharePrice : company.ParValue;

                long ownedShares = 0L;
                if (_data.Portfolios.TryGetValue(sellerInvestorId, out var portfolio))
                {
                    ownedShares = portfolio.GetShares(companyId);
                }
                quote.AvailableShares = ownedShares;

                if (shareQuantity <= 0L)
                {
                    quote.CanExecute = false;
                    quote.ReasonCannotExecute = $"Share quantity must be strictly positive, got {shareQuantity}.";
                    return quote;
                }

                if (company.ListingStatus != StockListingStatus.PubliclyTraded)
                {
                    quote.CanExecute = false;
                    quote.ReasonCannotExecute = $"Company {companyId} is not publicly traded (Listing status: {company.ListingStatus}).";
                    return quote;
                }

                if (shareQuantity > ownedShares)
                {
                    quote.CanExecute = false;
                    quote.ReasonCannotExecute = $"Insufficient shares owned. Requested: {shareQuantity:N0}, Owned: {ownedShares:N0}.";
                    return quote;
                }

                decimal gross = (decimal)shareQuantity * quote.SharePrice;
                decimal fee = Math.Max(MinTransactionFee, Math.Round(gross * TransactionFeeRate, 2));
                decimal net = Math.Max(0.01m, gross - fee);

                quote.TransactionFee = fee;
                quote.NetTotal = net;
                quote.CanExecute = true;
                return quote;
            }
        }

        /// <inheritdoc />
        public StockMarketOperationResult BuyShares(int companyId, int buyerInvestorId, long shareQuantity, int year, int month)
        {
            return ExecuteTrade(companyId, buyerInvestorId, -1, shareQuantity, year, month);
        }

        /// <inheritdoc />
        public StockMarketOperationResult SellShares(int companyId, int sellerInvestorId, long shareQuantity, int year, int month)
        {
            return ExecuteTrade(companyId, -1, sellerInvestorId, shareQuantity, year, month);
        }

        /// <inheritdoc />
        public StockMarketOperationResult ExecuteTrade(int companyId, int buyerInvestorId, int sellerInvestorId, long shareQuantity, int year, int month)
        {
            if (companyId < 0)
                return StockMarketOperationResult.Fail($"Invalid CompanyId {companyId}: cannot be negative.");
            if (shareQuantity <= 0L)
                return StockMarketOperationResult.Fail($"ShareQuantity must be strictly positive ({shareQuantity}).");
            if (buyerInvestorId < -1)
                return StockMarketOperationResult.Fail($"Invalid BuyerInvestorId {buyerInvestorId}.");
            if (sellerInvestorId < -1)
                return StockMarketOperationResult.Fail($"Invalid SellerInvestorId {sellerInvestorId}.");
            if (buyerInvestorId == sellerInvestorId)
                return StockMarketOperationResult.Fail($"Buyer and seller cannot be the same entity ({buyerInvestorId}).");
            if (buyerInvestorId == -1 && sellerInvestorId == -1)
                return StockMarketOperationResult.Fail("Trade must involve at least one investor (cannot trade float to float).");
            if (month < 1 || month > 12)
                return StockMarketOperationResult.Fail($"Month must be between 1 and 12, got {month}.");

            lock (_lock)
            {
                if (!_data.Companies.TryGetValue(companyId, out var company))
                    return StockMarketOperationResult.Fail($"Company with ID {companyId} is not registered.");

                if (_data.Acquisitions.ContainsKey(companyId))
                    return StockMarketOperationResult.Fail($"Company {companyId} has completed a full acquisition and is no longer tradable.");

                if (company.ListingStatus != StockListingStatus.PubliclyTraded)
                    return StockMarketOperationResult.Fail($"Company {companyId} is not publicly traded (Status: {company.ListingStatus}).");

                decimal execPrice = company.SharePrice > 0m ? company.SharePrice : company.ParValue;
                decimal grossAmount = checked((decimal)shareQuantity * execPrice);
                decimal fee = Math.Max(MinTransactionFee, Math.Round(grossAmount * TransactionFeeRate, 2));
                decimal buyerTotalCost = grossAmount + fee;
                decimal sellerNetProceeds = Math.Max(0.01m, grossAmount - fee);

                // --- 1. Validate Seller Capacity ---
                SharePortfolio sellerPortfolio = null;
                if (sellerInvestorId == -1)
                {
                    // Seller is public float
                    if (shareQuantity > company.FloatShares)
                    {
                        return StockMarketOperationResult.Fail(
                            $"Insufficient public float shares available for company {companyId}. Requested: {shareQuantity:N0}, Available: {company.FloatShares:N0}.");
                    }
                }
                else
                {
                    // Seller is specific investor
                    if (!_data.Portfolios.TryGetValue(sellerInvestorId, out sellerPortfolio) || sellerPortfolio.GetShares(companyId) < shareQuantity)
                    {
                        long current = sellerPortfolio?.GetShares(companyId) ?? 0L;
                        return StockMarketOperationResult.Fail(
                            $"Insufficient shares owned by seller {sellerInvestorId} for company {companyId}. Requested: {shareQuantity:N0}, Owned: {current:N0}.");
                    }
                }

                // --- 2. Validate Buyer Capacity (Cash & Investor) ---
                long playerDeduction = 0L;
                if (buyerInvestorId != -1 && IsPlayerInvestor(buyerInvestorId))
                {
                    playerDeduction = (long)Math.Ceiling(buyerTotalCost);
                    long playerMoney = _financialService.GetPlayerMoney();
                    if (playerMoney < playerDeduction)
                    {
                        return StockMarketOperationResult.Fail(
                            $"Insufficient funds to purchase {shareQuantity:N0} shares. Required: ${playerDeduction:N0}, Available: ${playerMoney:N0}.");
                    }
                }

                _data.NpcInvestors.TryGetValue(buyerInvestorId, out var npcBuyer);
                _data.NpcInvestors.TryGetValue(sellerInvestorId, out var npcSeller);
                long npcBuyerDeduction = 0L;
                long npcSellerCredit = 0L;
                long floatPurchaseReserveCredit = 0L;

                try
                {
                    if (npcBuyer != null)
                    {
                        npcBuyerDeduction = checked((long)Math.Ceiling(buyerTotalCost));
                        if (npcBuyer.CashBalance < npcBuyerDeduction)
                        {
                            return StockMarketOperationResult.Fail(
                                $"NPC investor {buyerInvestorId} has insufficient funds. Required: ${npcBuyerDeduction:N0}, Available: ${npcBuyer.CashBalance:N0}.");
                        }

                        if (sellerInvestorId == -1)
                        {
                            floatPurchaseReserveCredit = checked((long)Math.Floor(grossAmount));
                            if (_data.NpcMarketReserveCash > long.MaxValue - floatPurchaseReserveCredit)
                                return StockMarketOperationResult.Fail("NPC float-trading reserve exceeds supported limits.");
                        }
                    }

                    if (npcSeller != null)
                    {
                        npcSellerCredit = checked((long)Math.Floor(sellerNetProceeds));
                        if (npcSeller.CashBalance > long.MaxValue - npcSellerCredit)
                            return StockMarketOperationResult.Fail("NPC investor cash balance exceeds supported limits.");
                        if (buyerInvestorId == -1 && _data.NpcMarketReserveCash < npcSellerCredit)
                        {
                            return StockMarketOperationResult.Fail(
                                $"NPC float-trading reserve is insufficient. Required: ${npcSellerCredit:N0}, Available: ${_data.NpcMarketReserveCash:N0}.");
                        }
                    }
                }
                catch (OverflowException)
                {
                    return StockMarketOperationResult.Fail("NPC trade settlement exceeds supported financial limits.");
                }

                bool completesAcquisition = false;
                CorporateAcquisition completedAcquisition = null;
                StockTransaction acquisitionTransaction = null;
                if (buyerInvestorId >= 0)
                {
                    try
                    {
                        checked
                        {
                            long allocatedBefore = GetTotalAllocatedInvestorShares_NoLock(companyId);
                            long buyerSharesBefore = _data.Portfolios.TryGetValue(buyerInvestorId, out var buyer)
                                ? buyer.GetShares(companyId)
                                : 0L;
                            long allocatedAfter = allocatedBefore + shareQuantity -
                                (sellerInvestorId >= 0 ? shareQuantity : 0L);
                            long buyerSharesAfter = buyerSharesBefore + shareQuantity;
                            long floatAfter = sellerInvestorId == -1
                                ? company.FloatShares - shareQuantity
                                : company.FloatShares;
                            long unissuedAfter = company.TotalShares - allocatedAfter - floatAfter;

                            completesAcquisition =
                                buyerSharesAfter == company.TotalShares &&
                                allocatedAfter == company.TotalShares &&
                                floatAfter == 0L &&
                                unissuedAfter == 0L;
                        }
                    }
                    catch (OverflowException)
                    {
                        return StockMarketOperationResult.Fail("Share totals exceed supported limits.");
                    }

                    if (completesAcquisition)
                    {
                        if (_data.NextTransactionId <= 0L || _data.NextTransactionId > long.MaxValue - 2L)
                            return StockMarketOperationResult.Fail("Transaction history has exhausted its ID range.");

                        if (!TryPrepareAcquisition_NoLock(
                            company,
                            buyerInvestorId,
                            year,
                            month,
                            _data.NextTransactionId + 1L,
                            out completedAcquisition,
                            out acquisitionTransaction,
                            out var acquisitionError,
                            projectedOwnershipVerified: true))
                        {
                            return StockMarketOperationResult.Fail(acquisitionError);
                        }
                    }
                }

                if (_data.NextTransactionId <= 0L ||
                    _data.NextTransactionId > long.MaxValue - (completesAcquisition ? 2L : 1L))
                {
                    return StockMarketOperationResult.Fail("Transaction history has exhausted its ID range.");
                }

                // --- 3. Atomic Settlement ---

                // Financial debits/credits
                if (playerDeduction > 0L)
                {
                    _financialService.Pay(playerDeduction, StockPurchaseExpenseCategory);
                }

                if (sellerInvestorId != -1 && IsPlayerInvestor(sellerInvestorId))
                {
                    long playerCredit = (long)Math.Floor(sellerNetProceeds);
                    if (playerCredit > 0L)
                    {
                        _financialService.Earn(playerCredit, StockSaleIncomeCategory);
                    }
                }

                if (npcBuyer != null)
                    npcBuyer.CashBalance -= npcBuyerDeduction;
                if (npcSeller != null)
                    npcSeller.CashBalance = checked(npcSeller.CashBalance + npcSellerCredit);
                if (floatPurchaseReserveCredit > 0L)
                    _data.NpcMarketReserveCash += floatPurchaseReserveCredit;
                if (buyerInvestorId == -1 && npcSeller != null)
                    _data.NpcMarketReserveCash -= npcSellerCredit;

                // Ledger transfer: Seller side
                if (sellerInvestorId == -1)
                {
                    company.FloatShares -= shareQuantity;
                }
                else
                {
                    sellerPortfolio.RemoveShares(companyId, shareQuantity);
                }

                // Ledger transfer: Buyer side
                if (buyerInvestorId == -1)
                {
                    company.FloatShares += shareQuantity;
                }
                else
                {
                    if (!_data.Portfolios.TryGetValue(buyerInvestorId, out var buyerPortfolio))
                    {
                        buyerPortfolio = new SharePortfolio(buyerInvestorId);
                        _data.Portfolios[buyerInvestorId] = buyerPortfolio;
                    }

                    buyerPortfolio.AddShares(companyId, shareQuantity, execPrice);
                }

                // Record transaction
                long txId = _data.NextTransactionId++;
                var txType = sellerInvestorId == -1
                    ? StockTransactionType.Buy
                    : (buyerInvestorId == -1 ? StockTransactionType.Sell : StockTransactionType.DirectTransfer);

                string memo = sellerInvestorId == -1
                    ? $"Purchased {shareQuantity:N0} shares from public float @ ${execPrice:F2}"
                    : (buyerInvestorId == -1
                        ? $"Sold {shareQuantity:N0} shares into public float @ ${execPrice:F2}"
                        : $"Transferred {shareQuantity:N0} shares from investor {sellerInvestorId} to {buyerInvestorId} @ ${execPrice:F2}");

                var tx = new StockTransaction(
                    txId,
                    companyId,
                    buyerInvestorId,
                    sellerInvestorId,
                    shareQuantity,
                    execPrice,
                    year,
                    month,
                    txType,
                    memo);

                _data.Transactions.Add(tx);

                if (completesAcquisition)
                {
                    _data.Acquisitions.Add(companyId, completedAcquisition);
                    _data.Transactions.Add(acquisitionTransaction);
                    _data.NextTransactionId++;
                    SynchronizeAcquisition_NoLock(completedAcquisition);
                }

                return StockMarketOperationResult.Ok();
            }
        }

        // ------------------------------------------------------------------ //
        // IPO & Capital Raising Implementation
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public IpoQuote GetIpoQuote(int companyId, long offeredShares, decimal targetOfferingPrice = 0m)
        {
            lock (_lock)
            {
                var quote = new IpoQuote
                {
                    CompanyId = companyId,
                    OfferedShares = offeredShares,
                    UnderwritingFeeRate = IpoUnderwritingFeeRate
                };

                if (!_data.Companies.TryGetValue(companyId, out var company))
                {
                    quote.CanLaunch = false;
                    quote.ReasonCannotLaunch = $"Company with ID {companyId} is not registered.";
                    return quote;
                }

                quote.CompanyName = company.CompanyName;
                quote.TickerSymbol = company.TickerSymbol;
                quote.CurrentListingStatus = company.ListingStatus;
                quote.TotalShares = company.TotalShares;
                quote.CurrentFloatShares = company.FloatShares;

                long allocatedShares = GetTotalAllocatedInvestorShares_NoLock(companyId);
                quote.AllocatedShares = allocatedShares;
                quote.UnallocatedShares = Math.Max(0L, company.TotalShares - allocatedShares - company.FloatShares);

                if (company.ListingStatus != StockListingStatus.Unlisted)
                {
                    quote.CanLaunch = false;
                    quote.ReasonCannotLaunch = $"Company {companyId} is not eligible for IPO: current listing status is {company.ListingStatus}. Only unlisted companies may launch an IPO.";
                    return quote;
                }

                if (company.IpoYear.HasValue)
                {
                    quote.CanLaunch = false;
                    quote.ReasonCannotLaunch = $"Company {companyId} has already completed an IPO in {company.IpoYear.Value}/{company.IpoMonth}. Duplicate IPOs are prevented.";
                    return quote;
                }

                if (offeredShares <= 0L)
                {
                    quote.CanLaunch = false;
                    quote.ReasonCannotLaunch = $"Offered shares must be strictly positive, got {offeredShares}.";
                    return quote;
                }

                if (offeredShares > quote.UnallocatedShares)
                {
                    quote.CanLaunch = false;
                    quote.ReasonCannotLaunch = $"Offered shares ({offeredShares:N0}) exceeds available unallocated treasury shares ({quote.UnallocatedShares:N0}).";
                    return quote;
                }

                decimal price = targetOfferingPrice;
                if (price <= 0m)
                {
                    long newCirculating = allocatedShares + company.FloatShares + offeredShares;
                    var valuation = _valuationService.CalculateCompanyValuation(companyId, 2000, 1);
                    price = _valuationService.CalculateSharePrice(valuation.FinalCompanyValue, newCirculating, company.ParValue);
                }
                else
                {
                    if (price < 0.01m || price > 999_999.99m)
                    {
                        quote.CanLaunch = false;
                        quote.ReasonCannotLaunch = $"Target offering price ${price:F2} is out of allowable bounds ($0.01 - $999,999.99).";
                        return quote;
                    }
                }

                quote.OfferingPrice = Math.Round(price, 2);
                decimal gross = (decimal)offeredShares * quote.OfferingPrice;
                decimal fee = Math.Max(MinIpoFee, Math.Round(gross * IpoUnderwritingFeeRate, 2));

                quote.UnderwritingFee = fee;
                quote.CanLaunch = true;
                return quote;
            }
        }

        /// <inheritdoc />
        public StockMarketOperationResult LaunchIpo(int companyId, long offeredShares, decimal targetOfferingPrice, int year, int month)
        {
            if (companyId < 0)
                return StockMarketOperationResult.Fail($"Invalid CompanyId {companyId}: cannot be negative.");
            if (offeredShares <= 0L)
                return StockMarketOperationResult.Fail($"OfferedShares must be strictly positive ({offeredShares}).");
            if (month < 1 || month > 12)
                return StockMarketOperationResult.Fail($"Month must be between 1 and 12, got {month}.");
            if (year < 1976)
                return StockMarketOperationResult.Fail($"Year must be >= 1976, got {year}.");

            lock (_lock)
            {
                if (!_data.Companies.TryGetValue(companyId, out var company))
                    return StockMarketOperationResult.Fail($"Company with ID {companyId} is not registered.");

                if (company.IpoYear.HasValue || company.ListingStatus != StockListingStatus.Unlisted)
                {
                    return StockMarketOperationResult.Fail(
                        $"Company {companyId} cannot launch an IPO: it has already completed an IPO in {company.IpoYear}/{company.IpoMonth} (Listing status: {company.ListingStatus}). Duplicate IPOs are prevented; only unlisted companies may launch an IPO.");
                }

                long allocatedShares = GetTotalAllocatedInvestorShares_NoLock(companyId);
                long unallocatedShares = company.TotalShares - allocatedShares - company.FloatShares;
                if (offeredShares > unallocatedShares)
                {
                    return StockMarketOperationResult.Fail(
                        $"Offered shares ({offeredShares:N0}) exceeds available unallocated treasury shares ({unallocatedShares:N0}). Total: {company.TotalShares:N0}, Allocated: {allocatedShares:N0}, Float: {company.FloatShares:N0}.");
                }

                decimal offeringPrice = targetOfferingPrice;
                if (offeringPrice <= 0m)
                {
                    long newCirculating = allocatedShares + company.FloatShares + offeredShares;
                    var valuation = _valuationService.CalculateCompanyValuation(companyId, year, month);
                    offeringPrice = _valuationService.CalculateSharePrice(valuation.FinalCompanyValue, newCirculating, company.ParValue);
                }
                else
                {
                    if (offeringPrice < 0.01m || offeringPrice > 999_999.99m)
                    {
                        return StockMarketOperationResult.Fail(
                            $"Offering price ${offeringPrice:F2} is outside allowable limits ($0.01 - $999,999.99).");
                    }
                }

                offeringPrice = Math.Round(offeringPrice, 2);
                decimal grossProceeds = checked((decimal)offeredShares * offeringPrice);
                decimal underwritingFee = Math.Max(MinIpoFee, Math.Round(grossProceeds * IpoUnderwritingFeeRate, 2));
                decimal netProceeds = Math.Max(0m, grossProceeds - underwritingFee);
                long netCapitalLong = (long)Math.Floor(netProceeds);

                // Financial settlement
                bool isPlayerOwned = _companyDataProvider.IsPlayerCompany(companyId);
                company.TreasuryCash = checked(company.TreasuryCash + netCapitalLong);
                _financialService.CreditCompanyCapital(companyId, netCapitalLong, isPlayerOwned);

                // Share ledger update: move unissued shares into public float
                company.FloatShares += offeredShares;
                company.SharePrice = offeringPrice;
                company.ListingStatus = StockListingStatus.PubliclyTraded;
                company.IpoYear = year;
                company.IpoMonth = month;

                // Record immutable IPO transaction
                long txId = _data.NextTransactionId++;
                string memo = $"Initial Public Offering: issued {offeredShares:N0} shares @ ${offeringPrice:F2} into public float. Net capital raised: ${netCapitalLong:N0}.";
                var tx = new StockTransaction(
                    txId,
                    companyId,
                    -1, // Buyer = Public Float
                    -1, // Seller = Corporate Treasury
                    offeredShares,
                    offeringPrice,
                    year,
                    month,
                    StockTransactionType.IpoIssuance,
                    memo);

                _data.Transactions.Add(tx);
                return StockMarketOperationResult.Ok();
            }
        }

        // ------------------------------------------------------------------ //
        // Dividend Distribution Implementation
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public DividendQuote GetDividendQuote(int companyId, decimal dividendPerShare)
        {
            lock (_lock)
            {
                var quote = new DividendQuote
                {
                    CompanyId = companyId,
                    DividendPerShare = dividendPerShare
                };

                if (companyId < 0)
                {
                    quote.ReasonCannotDistribute = $"Invalid CompanyId {companyId}: cannot be negative.";
                    return quote;
                }

                if (!_data.Companies.TryGetValue(companyId, out var company))
                {
                    quote.CanDistribute = false;
                    quote.ReasonCannotDistribute = $"Company with ID {companyId} is not registered.";
                    return quote;
                }

                quote.CompanyName = company.CompanyName;
                quote.AvailableTreasuryCash = company.TreasuryCash;

                if (!TryBuildDividendPlan_NoLock(company, dividendPerShare, null, out var plan, out var reason))
                {
                    quote.ReasonCannotDistribute = reason;
                    return quote;
                }

                quote.TotalInvestorShares = plan.TotalShares;
                quote.TotalRequiredCapital = plan.TotalDistributed;
                quote.EligibleShareholdersCount = plan.Payouts.Count;
                quote.EstimatedInvestorPayouts = plan.Payouts;
                quote.CanDistribute = true;
                return quote;
            }
        }

        /// <inheritdoc />
        public DividendDistributionResult DistributeDividends(int companyId, decimal dividendPerShare, int year, int month)
        {
            return DistributeDividendCore(companyId, dividendPerShare, null, year, month);
        }

        /// <inheritdoc />
        public DividendDistributionResult DistributeDividendPool(int companyId, long totalDividendPool, int year, int month)
        {
            if (totalDividendPool <= 0L)
                return DividendDistributionResult.Fail($"TotalDividendPool must be strictly positive ({totalDividendPool}).");

            return DistributeDividendCore(companyId, 0m, totalDividendPool, year, month);
        }

        private DividendDistributionResult DistributeDividendCore(
            int companyId,
            decimal dividendPerShare,
            long? totalDividendPool,
            int year,
            int month)
        {
            if (companyId < 0)
                return DividendDistributionResult.Fail($"Invalid CompanyId {companyId}: cannot be negative.");
            if (!totalDividendPool.HasValue && dividendPerShare <= 0m)
                return DividendDistributionResult.Fail($"DividendPerShare must be strictly positive (${dividendPerShare:F2}).");
            if (month < 1 || month > 12)
                return DividendDistributionResult.Fail($"Month must be between 1 and 12, got {month}.");
            if (year < 1976)
                return DividendDistributionResult.Fail($"Year must be >= 1976, got {year}.");

            lock (_lock)
            {
                if (!_data.Companies.TryGetValue(companyId, out var company))
                    return DividendDistributionResult.Fail($"Company with ID {companyId} is not registered.");

                string cycleKey = $"div_{companyId}_y{year}_m{month}";
                if (_data.ProcessedDividendCycles.Contains(cycleKey))
                {
                    return DividendDistributionResult.Fail(
                        $"Dividend for company {companyId} has already been distributed for cycle {year}/{month:D2}. Duplicate distributions are prevented.");
                }

                if (!TryBuildDividendPlan_NoLock(company, dividendPerShare, totalDividendPool, out var plan, out var reason))
                    return DividendDistributionResult.Fail(reason);

                if (_data.NextTransactionId <= 0L ||
                    plan.Payouts.Count > long.MaxValue - _data.NextTransactionId)
                {
                    return DividendDistributionResult.Fail("Transaction history has exhausted its transaction ID range.");
                }

                long nextTransactionId = _data.NextTransactionId;
                long updatedNextTransactionId;
                var stagedTransactions = new List<StockTransaction>(plan.Payouts.Count);
                var updatedDividendTotals = new Dictionary<int, long>(plan.Payouts.Count);
                List<StockTransaction> updatedTransactions;
                HashSet<string> updatedProcessedCycles;

                try
                {
                    checked
                    {
                        foreach (var payout in plan.Payouts)
                        {
                            var portfolio = _data.Portfolios[payout.Key];
                            updatedDividendTotals.Add(payout.Key, portfolio.TotalDividendsReceived + payout.Value);

                            long shares = portfolio.GetShares(companyId);
                            decimal paidPerShare = (decimal)payout.Value / shares;
                            string memo = $"Dividend payout of ${payout.Value:N0}; declared ${plan.DividendPerShare:F2}/share on {shares:N0} shares";
                            stagedTransactions.Add(new StockTransaction(
                                nextTransactionId++,
                                companyId,
                                payout.Key,
                                -1,
                                shares,
                                paidPerShare,
                                year,
                                month,
                                StockTransactionType.DividendPayout,
                                memo));
                        }

                        updatedNextTransactionId = nextTransactionId;
                    }
                }
                catch (OverflowException)
                {
                    return DividendDistributionResult.Fail("Dividend totals or transaction IDs exceed supported limits.");
                }
                catch (ArgumentOutOfRangeException ex)
                {
                    return DividendDistributionResult.Fail($"Unable to create dividend history: {ex.Message}");
                }

                try
                {
                    int transactionCount;
                    checked
                    {
                        transactionCount = _data.Transactions.Count + stagedTransactions.Count;
                    }

                    updatedTransactions = new List<StockTransaction>(transactionCount);
                    updatedTransactions.AddRange(_data.Transactions);
                    updatedTransactions.AddRange(stagedTransactions);

                    updatedProcessedCycles = new HashSet<string>(_data.ProcessedDividendCycles);
                    if (!updatedProcessedCycles.Add(cycleKey))
                    {
                        return DividendDistributionResult.Fail(
                            $"Dividend for company {companyId} has already been distributed for cycle {year}/{month:D2}.");
                    }
                }
                catch (OverflowException)
                {
                    return DividendDistributionResult.Fail("Dividend history exceeds supported limits.");
                }
                catch (ArgumentOutOfRangeException ex)
                {
                    return DividendDistributionResult.Fail($"Unable to stage dividend history: {ex.Message}");
                }

                long playerPayout = 0L;
                try
                {
                    checked
                    {
                        foreach (var payout in plan.Payouts)
                        {
                            if (IsPlayerInvestor(payout.Key))
                                playerPayout += payout.Value;
                        }
                    }
                }
                catch (OverflowException)
                {
                    return DividendDistributionResult.Fail("Player dividend credit exceeds supported limits.");
                }
                catch (Exception ex)
                {
                    return DividendDistributionResult.Fail($"Unable to identify player dividend recipients: {ex.Message}");
                }

                if (playerPayout > 0L)
                {
                    try
                    {
                        _financialService.Earn(playerPayout, StockSaleIncomeCategory);
                    }
                    catch (Exception ex)
                    {
                        return DividendDistributionResult.Fail($"Player dividend credit failed: {ex.Message}");
                    }
                }

                company.TreasuryCash -= plan.TotalDistributed;
                foreach (var payout in updatedDividendTotals)
                    _data.Portfolios[payout.Key].TotalDividendsReceived = payout.Value;
                _data.Transactions = updatedTransactions;
                _data.NextTransactionId = updatedNextTransactionId;
                _data.ProcessedDividendCycles = updatedProcessedCycles;

                return DividendDistributionResult.Ok(
                    companyId,
                    plan.DividendPerShare,
                    plan.TotalDistributed,
                    company.TreasuryCash,
                    plan.Payouts.Count,
                    year,
                    month,
                    cycleKey,
                    plan.Payouts);
            }
        }

        private bool TryBuildDividendPlan_NoLock(
            StockCompany company,
            decimal dividendPerShare,
            long? totalDividendPool,
            out DividendPlan plan,
            out string errorReason)
        {
            plan = null;
            errorReason = null;

            if (company.ListingStatus == StockListingStatus.Delisted)
            {
                errorReason = $"Company {company.CompanyId} is delisted and cannot distribute dividends.";
                return false;
            }

            if (!totalDividendPool.HasValue && dividendPerShare <= 0m)
            {
                errorReason = $"Dividend per share must be strictly positive, got ${dividendPerShare:F2}.";
                return false;
            }

            if (company.TreasuryCash < 0L)
            {
                errorReason = $"Company {company.CompanyId} has an invalid negative treasury balance.";
                return false;
            }

            var holdings = new List<KeyValuePair<int, long>>();
            long totalShares = 0L;
            try
            {
                checked
                {
                    foreach (var portfolio in _data.Portfolios.Values)
                    {
                        long shares = portfolio.GetShares(company.CompanyId);
                        if (shares <= 0L)
                            continue;

                        totalShares += shares;
                        holdings.Add(new KeyValuePair<int, long>(portfolio.InvestorId, shares));
                    }
                }
            }
            catch (OverflowException)
            {
                errorReason = "Total eligible shareholder shares exceed supported limits.";
                return false;
            }

            if (totalShares <= 0L)
            {
                errorReason = $"Company {company.CompanyId} has no registered shareholders holding shares.";
                return false;
            }

            try
            {
                long totalDistributed;
                var payouts = new Dictionary<int, long>();
                var fractionalRemainders = new List<KeyValuePair<int, decimal>>(holdings.Count);

                checked
                {
                    if (totalDividendPool.HasValue)
                    {
                        totalDistributed = totalDividendPool.Value;
                        foreach (var holding in holdings)
                        {
                            decimal exactPayout = (decimal)totalDistributed * holding.Value / totalShares;
                            long payout = (long)decimal.Floor(exactPayout);
                            payouts.Add(holding.Key, payout);
                            fractionalRemainders.Add(new KeyValuePair<int, decimal>(holding.Key, exactPayout - payout));
                        }
                    }
                    else
                    {
                        decimal exactTotal = (decimal)totalShares * dividendPerShare;
                        if (exactTotal > long.MaxValue)
                        {
                            errorReason = "Dividend amount exceeds supported treasury limits.";
                            return false;
                        }

                        totalDistributed = (long)decimal.Floor(exactTotal);
                        foreach (var holding in holdings)
                        {
                            decimal exactPayout = (decimal)holding.Value * dividendPerShare;
                            long payout = (long)decimal.Floor(exactPayout);
                            payouts.Add(holding.Key, payout);
                            fractionalRemainders.Add(new KeyValuePair<int, decimal>(holding.Key, exactPayout - payout));
                        }
                    }

                    long floorTotal = payouts.Values.Sum();
                    long remainder = totalDistributed - floorTotal;
                    foreach (var recipient in fractionalRemainders
                        .OrderByDescending(entry => entry.Value)
                        .ThenBy(entry => entry.Key)
                        .Take((int)remainder))
                    {
                        payouts[recipient.Key]++;
                    }
                }

                payouts = payouts
                    .Where(entry => entry.Value > 0L)
                    .OrderBy(entry => entry.Key)
                    .ToDictionary(entry => entry.Key, entry => entry.Value);

                if (totalDistributed <= 0L || payouts.Count == 0)
                {
                    errorReason = $"Company {company.CompanyId} has no eligible shareholder equity to receive dividends.";
                    return false;
                }

                if (totalDistributed > company.TreasuryCash)
                {
                    errorReason = $"Insufficient treasury cash reserves. Required: ${totalDistributed:N0}, Available in treasury: ${company.TreasuryCash:N0}.";
                    return false;
                }

                decimal effectiveDividendPerShare = totalDividendPool.HasValue
                    ? (decimal)totalDistributed / totalShares
                    : dividendPerShare;
                plan = new DividendPlan(totalShares, totalDistributed, effectiveDividendPerShare, payouts);
                return true;
            }
            catch (OverflowException)
            {
                errorReason = "Dividend amount exceeds supported treasury or shareholder limits.";
                return false;
            }
            catch (DivideByZeroException)
            {
                errorReason = "Unable to calculate dividend distribution without eligible shares.";
                return false;
            }
        }

        private sealed class DividendPlan
        {
            public long TotalShares { get; }
            public long TotalDistributed { get; }
            public decimal DividendPerShare { get; }
            public Dictionary<int, long> Payouts { get; }

            public DividendPlan(long totalShares, long totalDistributed, decimal dividendPerShare, Dictionary<int, long> payouts)
            {
                TotalShares = totalShares;
                TotalDistributed = totalDistributed;
                DividendPerShare = dividendPerShare;
                Payouts = payouts;
            }
        }

        private bool TryPrepareAcquisition_NoLock(
            StockCompany company,
            int acquirerInvestorId,
            int year,
            int month,
            long transactionId,
            out CorporateAcquisition acquisition,
            out StockTransaction transaction,
            out string errorReason,
            bool projectedOwnershipVerified = false)
        {
            acquisition = null;
            transaction = null;
            errorReason = null;

            if (year < 1976 || month < 1 || month > 12)
            {
                errorReason = "Acquisition date is invalid.";
                return false;
            }

            if (transactionId <= 0L || transactionId == long.MaxValue)
            {
                errorReason = "Transaction history has exhausted its ID range.";
                return false;
            }

            if (!projectedOwnershipVerified)
            {
                if (!TryGetAllocatedShares_NoLock(company.CompanyId, out var allocatedShares))
                {
                    errorReason = "Recorded shareholder totals exceed supported limits.";
                    return false;
                }

                long acquirerShares = _data.Portfolios.TryGetValue(acquirerInvestorId, out var portfolio)
                    ? portfolio.GetShares(company.CompanyId)
                    : 0L;
                long unissuedShares;
                try
                {
                    checked
                    {
                        unissuedShares = company.TotalShares - allocatedShares - company.FloatShares;
                    }
                }
                catch (OverflowException)
                {
                    errorReason = "Company share allocation exceeds supported limits.";
                    return false;
                }

                if (acquirerShares != company.TotalShares ||
                    allocatedShares != company.TotalShares ||
                    company.FloatShares != 0L ||
                    unissuedShares != 0L)
                {
                    errorReason =
                        $"Investor {acquirerInvestorId} must hold all {company.TotalShares:N0} issued shares; " +
                        $"currently holds {acquirerShares:N0}, with {company.FloatShares:N0} in public float and " +
                        $"{Math.Max(0L, unissuedShares):N0} unissued.";
                    return false;
                }
            }

            acquisition = new CorporateAcquisition
            {
                CompanyId = company.CompanyId,
                AcquirerInvestorId = acquirerInvestorId,
                TotalShares = company.TotalShares,
                Year = year,
                Month = month
            };
            transaction = new StockTransaction(
                transactionId,
                company.CompanyId,
                acquirerInvestorId,
                -1,
                company.TotalShares,
                0m,
                year,
                month,
                StockTransactionType.CorporateAcquisition,
                "Full-ownership acquisition marker; share consideration was settled by recorded stock trades.");
            return true;
        }

        private void SynchronizeAcquisition_NoLock(CorporateAcquisition acquisition)
        {
            acquisition.VanillaSynchronized = false;
            acquisition.VanillaSyncPending = false;
            acquisition.VanillaSyncError = string.Empty;

            bool isPlayerAcquisition;
            try
            {
                isPlayerAcquisition = IsPlayerInvestor(acquisition.AcquirerInvestorId);
            }
            catch (Exception ex)
            {
                acquisition.VanillaSyncPending = true;
                acquisition.VanillaSyncError = $"Unable to identify player investor: {ex.Message}";
                return;
            }

            if (!isPlayerAcquisition)
                return;

            var synchronizer = _companyDataProvider as IVanillaAcquisitionSynchronizer;
            if (synchronizer == null)
            {
                acquisition.VanillaSyncPending = true;
                acquisition.VanillaSyncError = "Vanilla acquisition synchronizer is unavailable.";
                return;
            }

            try
            {
                int playerOwnerId = _financialService.GetPlayerDeveloperId();
                if (playerOwnerId < 0)
                {
                    acquisition.VanillaSyncPending = true;
                    acquisition.VanillaSyncError = $"Invalid player owner ID {playerOwnerId}.";
                    return;
                }

                if (synchronizer.TrySetPlayerCompanyOwner(acquisition.CompanyId, playerOwnerId, out var error))
                {
                    acquisition.VanillaSynchronized = true;
                    return;
                }

                acquisition.VanillaSyncPending = true;
                acquisition.VanillaSyncError = error ?? "Vanilla ownership synchronization failed.";
            }
            catch (Exception ex)
            {
                acquisition.VanillaSyncPending = true;
                acquisition.VanillaSyncError = $"Vanilla ownership synchronization failed: {ex.Message}";
            }
        }

        private static AcquisitionResult ToAcquisitionResult(CorporateAcquisition acquisition)
        {
            return AcquisitionResult.Acquired(
                acquisition.CompanyId,
                acquisition.AcquirerInvestorId,
                acquisition.VanillaSynchronized,
                acquisition.VanillaSyncPending,
                acquisition.VanillaSyncError);
        }

        // ------------------------------------------------------------------ //
        // IModSystem Lifecycle Implementation
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public void Initialize()
        {
            lock (_lock)
            {
                if (_isInitialized)
                    return;

                _isInitialized = true;
            }
        }

        /// <inheritdoc />
        public void OnNewGame()
        {
            lock (_lock)
            {
                ResetState();
                EnsureNpcInvestorAccounts_NoLock();
            }
        }

        /// <inheritdoc />
        public void OnSaveLoaded()
        {
            lock (_lock)
            {
                EnsureNpcInvestorAccounts_NoLock();
                foreach (var acquisition in _data.Acquisitions.Values)
                {
                    if (!_data.Companies.TryGetValue(acquisition.CompanyId, out var company) ||
                        !_data.Portfolios.TryGetValue(acquisition.AcquirerInvestorId, out var portfolio) ||
                        portfolio.GetShares(acquisition.CompanyId) != company.TotalShares ||
                        company.FloatShares != 0L ||
                        !TryGetAllocatedShares_NoLock(acquisition.CompanyId, out var allocatedShares) ||
                        allocatedShares != company.TotalShares)
                    {
                        acquisition.VanillaSyncPending =
                            acquisition.VanillaSyncPending || acquisition.VanillaSynchronized;
                        acquisition.VanillaSynchronized = false;
                        acquisition.VanillaSyncError =
                            "Vanilla synchronization was not verified because full ledger ownership could not be confirmed.";
                        continue;
                    }

                    // Re-check even previously synchronized acquisitions: vanilla saves and the
                    // sidecar are independent, and the setter is idempotent when ownership matches.
                    SynchronizeAcquisition_NoLock(acquisition);
                }
            }
        }

        /// <inheritdoc />
        public void OnDayPassed(int day, int month, int year)
        {
            // Daily tick hook for future trading simulation (Step 4+)
        }

        /// <inheritdoc />
        public void OnMonthPassed(int month, int year)
        {
            SimulateNpcMarket(year, month);
        }

        /// <inheritdoc />
        public void OnSave()
        {
            // State snapshot is ready for SaveManager
        }

        /// <inheritdoc />
        public void OnShutdown()
        {
            lock (_lock)
            {
                _isInitialized = false;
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
        // Private Helpers
        // ------------------------------------------------------------------ //

        private long GetTotalAllocatedInvestorShares_NoLock(int companyId)
        {
            long sum = 0L;
            foreach (var portfolio in _data.Portfolios.Values)
            {
                sum += portfolio.GetShares(companyId);
            }
            return sum;
        }

        private void EnsureNpcInvestorAccounts_NoLock()
        {
            EnsureNpcInvestorAccount_NoLock(NpcInvestorBehavior.Conservative, "Conservative Fund", ConservativeNpcStartingCash);
            EnsureNpcInvestorAccount_NoLock(NpcInvestorBehavior.Balanced, "Balanced Fund", BalancedNpcStartingCash);
            EnsureNpcInvestorAccount_NoLock(NpcInvestorBehavior.Aggressive, "Growth Fund", AggressiveNpcStartingCash);
        }

        private void EnsureNpcInvestorAccount_NoLock(NpcInvestorBehavior behavior, string name, long startingCash)
        {
            if (_data.NpcInvestors.Values.Any(account => account != null && account.Behavior == behavior))
                return;

            int investorId = FirstNpcInvestorId;
            while (_data.Portfolios.ContainsKey(investorId) || _data.NpcInvestors.ContainsKey(investorId))
            {
                if (investorId == int.MaxValue)
                    throw new InvalidOperationException("No investor ID is available for the NPC market accounts.");
                investorId++;
            }

            _data.NpcInvestors.Add(investorId, new NpcInvestorAccount
            {
                InvestorId = investorId,
                Name = name,
                Behavior = behavior,
                CashBalance = startingCash
            });
        }

        private void SimulateNpcInvestor_NoLock(
            NpcInvestorAccount investor,
            int year,
            int month,
            IDictionary<int, decimal> fundamentalPrices,
            IDictionary<int, long> netNpcShares)
        {
            if (investor == null || investor.CashBalance < 0L || !Enum.IsDefined(typeof(NpcInvestorBehavior), investor.Behavior))
                throw new InvalidOperationException("NPC investor account is invalid.");

            if (!_data.Portfolios.TryGetValue(investor.InvestorId, out var portfolio))
                portfolio = new SharePortfolio(investor.InvestorId, investor.Name);

            StockCompany selectedCompany = null;
            decimal selectedScore = decimal.MinValue;
            foreach (var company in _data.Companies.Values
                .Where(company => company.ListingStatus == StockListingStatus.PubliclyTraded)
                .OrderBy(company => company.CompanyId))
            {
                try
                {
                    if (!fundamentalPrices.TryGetValue(company.CompanyId, out var fundamentalPrice) ||
                        !_companyDataProvider.IsCompanyActive(company.CompanyId) ||
                        company.SharePrice <= 0m)
                        continue;

                    decimal reputation = Math.Max(0m, Math.Min(5m, (decimal)_companyDataProvider.GetReputation(company.CompanyId)));
                    long shares = portfolio.GetShares(company.CompanyId);
                    decimal ownership = company.TotalShares > 0L ? (decimal)shares / company.TotalShares : 0m;
                    decimal valueGap = fundamentalPrice > 0m
                        ? (fundamentalPrice - company.SharePrice) / fundamentalPrice
                        : 0m;
                    decimal score = reputation + Math.Max(-1m, Math.Min(1m, valueGap * 2m)) - ownership * 2m;

                    if (shares > 0L && (reputation <= GetSellReputationThreshold(investor.Behavior) ||
                        ownership > GetMaximumOwnership(investor.Behavior)))
                    {
                        score += 10m;
                    }

                    if (score > selectedScore)
                    {
                        selectedScore = score;
                        selectedCompany = company;
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogWarning(
                        $"[StockMarket] NPC investor {investor.InvestorId} skipped company {company.CompanyId}: {ex.Message}");
                }
            }

            if (selectedCompany == null)
                return;

            long ownedShares = portfolio.GetShares(selectedCompany.CompanyId);
            decimal selectedReputation = Math.Max(
                0m,
                Math.Min(5m, (decimal)_companyDataProvider.GetReputation(selectedCompany.CompanyId)));
            bool shouldSell = ownedShares > 0L &&
                (selectedReputation <= GetSellReputationThreshold(investor.Behavior) ||
                 (decimal)ownedShares / selectedCompany.TotalShares > GetMaximumOwnership(investor.Behavior));

            if (shouldSell)
            {
                long quantity = Math.Max(1L, (long)Math.Floor(ownedShares * GetOrderFraction(investor.Behavior)));
                quantity = Math.Min(ownedShares, quantity);
                var result = ExecuteTrade(
                    selectedCompany.CompanyId,
                    -1,
                    investor.InvestorId,
                    quantity,
                    year,
                    month);
                if (result.Success)
                    netNpcShares[selectedCompany.CompanyId] = netNpcShares.TryGetValue(selectedCompany.CompanyId, out var previous)
                        ? previous - quantity
                        : -quantity;
                return;
            }

            if (selectedReputation < GetBuyReputationThreshold(investor.Behavior) ||
                selectedCompany.FloatShares <= 0L)
            {
                return;
            }

            long maxByFloat = selectedCompany.FloatShares;
            long maxByOrder = Math.Max(
                1L,
                (long)Math.Floor(selectedCompany.TotalShares * GetOrderFraction(investor.Behavior)));
            long buyQuantity = GetAffordableNpcBuyQuantity(
                investor.CashBalance,
                selectedCompany.SharePrice,
                Math.Min(maxByFloat, maxByOrder));
            if (buyQuantity <= 0L)
                return;

            var buyResult = ExecuteTrade(
                selectedCompany.CompanyId,
                investor.InvestorId,
                -1,
                buyQuantity,
                year,
                month);
            if (buyResult.Success)
                netNpcShares[selectedCompany.CompanyId] = netNpcShares.TryGetValue(selectedCompany.CompanyId, out var previous)
                    ? previous + buyQuantity
                    : buyQuantity;
        }

        private static decimal GetBuyReputationThreshold(NpcInvestorBehavior behavior)
        {
            switch (behavior)
            {
                case NpcInvestorBehavior.Conservative: return 3.8m;
                case NpcInvestorBehavior.Balanced: return 3.0m;
                default: return 2.2m;
            }
        }

        private static decimal GetSellReputationThreshold(NpcInvestorBehavior behavior)
        {
            switch (behavior)
            {
                case NpcInvestorBehavior.Conservative: return 1.2m;
                case NpcInvestorBehavior.Balanced: return 1.8m;
                default: return 2.2m;
            }
        }

        private static decimal GetMaximumOwnership(NpcInvestorBehavior behavior)
        {
            switch (behavior)
            {
                case NpcInvestorBehavior.Conservative: return 0.10m;
                case NpcInvestorBehavior.Balanced: return 0.20m;
                default: return 0.35m;
            }
        }

        private static decimal GetOrderFraction(NpcInvestorBehavior behavior)
        {
            switch (behavior)
            {
                case NpcInvestorBehavior.Conservative: return 0.001m;
                case NpcInvestorBehavior.Balanced: return 0.003m;
                default: return 0.005m;
            }
        }

        private long GetAffordableNpcBuyQuantity(long cashBalance, decimal sharePrice, long quantityLimit)
        {
            long low = 0L;
            long high = quantityLimit;
            while (low < high)
            {
                long distance = high - low;
                long candidate = low + distance / 2L + distance % 2L;
                decimal gross = candidate * sharePrice;
                decimal fee = Math.Max(MinTransactionFee, Math.Round(gross * TransactionFeeRate, 2));
                decimal totalCost = Math.Ceiling(gross + fee);
                if (totalCost <= cashBalance && totalCost <= long.MaxValue)
                    low = candidate;
                else
                    high = candidate - 1L;
            }

            return low;
        }

        private bool TryGetAllocatedShares_NoLock(int companyId, out long totalShares)
        {
            totalShares = 0L;
            try
            {
                checked
                {
                    foreach (var portfolio in _data.Portfolios.Values)
                        totalShares += portfolio.GetShares(companyId);
                }
                return true;
            }
            catch (OverflowException)
            {
                totalShares = 0L;
                return false;
            }
        }
    }
}
