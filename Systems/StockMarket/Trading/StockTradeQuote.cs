namespace MGT2_OverhaulMod.Systems.StockMarket.Trading
{
    /// <summary>
    /// Financial quote estimating the execution costs, fees, and validity of a proposed stock trade.
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class StockTradeQuote
    {
        /// <summary>Target company identifier.</summary>
        public int CompanyId { get; set; }

        /// <summary>Target company corporate name.</summary>
        public string CompanyName { get; set; } = string.Empty;

        /// <summary>Ticker symbol of the stock.</summary>
        public string TickerSymbol { get; set; } = string.Empty;

        /// <summary>Number of shares proposed for purchase or sale.</summary>
        public long ShareQuantity { get; set; }

        /// <summary>Current market execution price per share.</summary>
        public decimal SharePrice { get; set; }

        /// <summary>Gross trade principal value (ShareQuantity * SharePrice).</summary>
        public decimal GrossAmount => ShareQuantity * SharePrice;

        /// <summary>Proportional brokerage fee rate applied to the trade (e.g. 0.005 for 0.5%).</summary>
        public decimal FeeRate { get; set; }

        /// <summary>Calculated brokerage transaction fee in USD.</summary>
        public decimal TransactionFee { get; set; }

        /// <summary>
        /// Net total cash requirement or proceeds.
        /// For Buy: GrossAmount + TransactionFee.
        /// For Sell: max(0.01, GrossAmount - TransactionFee).
        /// </summary>
        public decimal NetTotal { get; set; }

        /// <summary>
        /// Number of shares available for this trade:
        /// For Buy: public float shares available.
        /// For Sell: shares currently owned by the seller.
        /// </summary>
        public long AvailableShares { get; set; }

        /// <summary>Whether this quote represents a purchase (true) or a sale (false).</summary>
        public bool IsBuy { get; set; }

        /// <summary>Whether all pre-conditions are satisfied for execution.</summary>
        public bool CanExecute { get; set; }

        /// <summary>Reason why trade cannot be executed if CanExecute is false.</summary>
        public string ReasonCannotExecute { get; set; } = string.Empty;

        public override string ToString()
        {
            string action = IsBuy ? "BUY" : "SELL";
            string status = CanExecute ? "VALID" : $"INVALID: {ReasonCannotExecute}";
            return $"StockTradeQuote [{action} {ShareQuantity:N0} '{TickerSymbol}' @ ${SharePrice:F2} | Gross: ${GrossAmount:N2}, Fee: ${TransactionFee:N2}, Net: ${NetTotal:N2} | {status}]";
        }
    }
}

