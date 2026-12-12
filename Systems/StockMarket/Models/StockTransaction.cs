using System;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;
using Newtonsoft.Json;

namespace MGT2_OverhaulMod.Systems.StockMarket.Models
{
    /// <summary>
    /// Represents an immutable historical trade or issuance event on the stock ledger.
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class StockTransaction
    {
        /// <summary>
        /// Unique numeric identifier of the transaction.
        /// </summary>
        public long TransactionId { get; private set; }

        /// <summary>
        /// Identifier of the company whose shares were transacted.
        /// </summary>
        public int CompanyId { get; private set; }

        /// <summary>
        /// Identifier of the purchasing investor/entity (e.g. 0 for player, or company ID).
        /// Use -1 if issued directly from treasury or into unassigned pool.
        /// </summary>
        public int BuyerId { get; private set; }

        /// <summary>
        /// Identifier of the selling investor/entity.
        /// Use -1 if sold from treasury, public float, or initial issuance.
        /// </summary>
        public int SellerId { get; private set; }

        /// <summary>
        /// Number of shares transferred. Must always be strictly positive (> 0).
        /// </summary>
        public long ShareQuantity { get; private set; }

        /// <summary>
        /// Execution price per share in dollars.
        /// </summary>
        public decimal ExecutionPrice { get; private set; }

        /// <summary>
        /// Calendar year of the transaction (e.g., 1976+).
        /// </summary>
        public int Year { get; private set; }

        /// <summary>
        /// Calendar month of the transaction (1 to 12).
        /// </summary>
        public int Month { get; private set; }

        /// <summary>
        /// Transaction classification.
        /// </summary>
        public StockTransactionType TransactionType { get; private set; }

        /// <summary>
        /// Optional human-readable memo or note explaining the transaction.
        /// </summary>
        public string Notes { get; private set; } = string.Empty;

        /// <summary>
        /// Calculated gross value of the transaction (ShareQuantity * ExecutionPrice).
        /// </summary>
        public decimal TotalAmount => ShareQuantity * ExecutionPrice;

        /// <summary>
        /// Parameterless constructor for serialization.
        /// </summary>
        public StockTransaction()
        {
        }

        /// <summary>
        /// Creates a new stock transaction record.
        /// </summary>
        [JsonConstructor]
        public StockTransaction(
            long transactionId,
            int companyId,
            int buyerId,
            int sellerId,
            long shareQuantity,
            decimal executionPrice,
            int year,
            int month,
            StockTransactionType transactionType,
            string notes = "")
        {
            if (transactionId < 0)
                throw new ArgumentOutOfRangeException(nameof(transactionId), "TransactionId cannot be negative.");
            if (companyId < 0)
                throw new ArgumentOutOfRangeException(nameof(companyId), "CompanyId cannot be negative.");
            if (shareQuantity <= 0)
                throw new ArgumentOutOfRangeException(nameof(shareQuantity), "ShareQuantity must be strictly positive.");
            if (executionPrice < 0m)
                throw new ArgumentOutOfRangeException(nameof(executionPrice), "ExecutionPrice cannot be negative.");
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12.");

            TransactionId = transactionId;
            CompanyId = companyId;
            BuyerId = buyerId;
            SellerId = sellerId;
            ShareQuantity = shareQuantity;
            ExecutionPrice = executionPrice;
            Year = year;
            Month = month;
            TransactionType = transactionType;
            Notes = notes ?? string.Empty;
        }

        public override string ToString()
        {
            return $"StockTransaction #{TransactionId} [{TransactionType}, Company: {CompanyId}, Qty: {ShareQuantity:N0} @ ${ExecutionPrice:F2} = ${TotalAmount:N2}, Buyer: {BuyerId}, Seller: {SellerId}, Date: {Year}/{Month:D2}]";
        }
    }
}
