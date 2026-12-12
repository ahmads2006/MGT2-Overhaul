namespace MGT2_OverhaulMod.Systems.StockMarket.Trading
{
    /// <summary>
    /// Abstraction for financial operations (cash checks, debits, credits, and player identity)
    /// for stock trading, decoupling market execution from Unity and Assembly-CSharp runtimes.
    /// </summary>
    public interface IStockFinancialService
    {
        /// <summary>
        /// Retrieves the current liquid cash balance of the human player.
        /// Corresponds to vanilla <c>mainScript.money</c>.
        /// </summary>
        long GetPlayerMoney();

        /// <summary>
        /// Deducts a payment from the player's funds and records it under the specified ledger category.
        /// Corresponds to vanilla <c>mainScript.Pay(amount, category)</c>.
        /// </summary>
        /// <param name="amount">Amount to deduct in USD.</param>
        /// <param name="category">Financial ledger category (default 25 for Investments/Expenses).</param>
        void Pay(long amount, int category);

        /// <summary>
        /// Credits income to the player's funds and records it under the specified ledger category.
        /// Corresponds to vanilla <c>mainScript.Earn(amount, category)</c>.
        /// </summary>
        /// <param name="amount">Amount to credit in USD.</param>
        /// <param name="category">Financial ledger category (default 1 for Investments/Income).</param>
        void Earn(long amount, int category);

        /// <summary>
        /// Retrieves the vanilla developer ID belonging to the human player.
        /// Corresponds to vanilla <c>mainScript.myID</c>.
        /// </summary>
        int GetPlayerDeveloperId();

        /// <summary>
        /// Credits capital raised from corporate financing (such as an IPO) to the issuing company.
        /// Decouples company-level corporate treasury from the human player's studio wallet.
        /// </summary>
        /// <param name="companyId">Identifier of the issuing company.</param>
        /// <param name="amount">Net capital proceeds in USD.</param>
        /// <param name="isPlayerOwned">Whether the issuing company is owned by the human player.</param>
        void CreditCompanyCapital(int companyId, long amount, bool isPlayerOwned);
    }
}

