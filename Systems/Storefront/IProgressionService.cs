namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Service contract for querying in-game milestone unlocks and progression state.
    /// Decouples mod systems from direct runtime engine dependencies for testing.
    /// </summary>
    public interface IProgressionService
    {
        /// <summary>
        /// Checks whether digital storefront features are currently unlocked in the active game session
        /// (respecting vanilla milestone unlock #59 / February 2003).
        /// </summary>
        bool IsDigitalStorefrontUnlocked();

        /// <summary>
        /// Checks whether digital storefront features are unlocked for a specific in-game date.
        /// </summary>
        /// <param name="year">In-game calendar year.</param>
        /// <param name="month">In-game calendar month (1–12).</param>
        bool IsDigitalStorefrontUnlocked(int year, int month);

        /// <summary>Returns the current in-game calendar year.</summary>
        int GetCurrentYear();

        /// <summary>Returns the current in-game calendar month (1–12).</summary>
        int GetCurrentMonth();
    }
}

