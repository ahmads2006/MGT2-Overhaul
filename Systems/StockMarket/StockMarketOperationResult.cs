namespace MGT2_OverhaulMod.Systems.StockMarket
{
    /// <summary>
    /// Encapsulates the outcome of a stock market service operation.
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class StockMarketOperationResult
    {
        /// <summary>
        /// Whether the operation completed successfully without errors.
        /// </summary>
        public bool Success { get; }

        /// <summary>
        /// Human-readable diagnostic error message explaining failure, or empty on success.
        /// </summary>
        public string ErrorMessage { get; }

        private StockMarketOperationResult(bool success, string errorMessage)
        {
            Success = success;
            ErrorMessage = errorMessage ?? string.Empty;
        }

        /// <summary>
        /// Creates a successful operation result.
        /// </summary>
        public static StockMarketOperationResult Ok()
        {
            return new StockMarketOperationResult(true, string.Empty);
        }

        /// <summary>
        /// Creates a failed operation result with diagnostic message.
        /// </summary>
        public static StockMarketOperationResult Fail(string errorMessage)
        {
            return new StockMarketOperationResult(false, errorMessage);
        }

        public override string ToString()
        {
            return Success ? "StockMarketOperationResult [SUCCESS]" : $"StockMarketOperationResult [FAILURE: {ErrorMessage}]";
        }
    }
}

