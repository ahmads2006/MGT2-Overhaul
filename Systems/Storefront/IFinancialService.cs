using System;

namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Abstraction for financial operations (debits, credits, and player identity)
    /// to decouple domain logic from Unity/Assembly-CSharp runtimes and enable isolated unit testing.
    /// </summary>
    public interface IFinancialService
    {
        /// <summary>
        /// Deducts an expense from the player's funds and records it under the specified ledger category.
        /// Corresponds to vanilla <c>mainScript.Pay(amount, category)</c>.
        /// </summary>
        /// <param name="amount">Positive integer amount to deduct in USD.</param>
        /// <param name="category">Financial ledger category (e.g. 25 for Miscellaneous Expenses).</param>
        void Pay(long amount, int category);

        /// <summary>
        /// Credits income to the player's funds and records it under the specified ledger category.
        /// Corresponds to vanilla <c>mainScript.Earn(amount, category)</c>.
        /// </summary>
        /// <param name="amount">Positive integer amount to credit in USD.</param>
        /// <param name="category">Financial ledger category (e.g. 1 for Miscellaneous Income).</param>
        void Earn(long amount, int category);

        /// <summary>
        /// Retrieves the vanilla developer ID belonging to the human player.
        /// Corresponds to vanilla <c>mainScript.myID</c>.
        /// </summary>
        int GetPlayerDeveloperId();
    }
}

