namespace MGT2_OverhaulMod.Core
{
    /// <summary>
    /// Core lifecycle contract for all modular gameplay systems within the MGT2 Overhaul Mod.
    /// All systems register with <see cref="ModManager"/>, which coordinates their lifecycle
    /// in deterministic, priority-based order.
    /// </summary>
    public interface IModSystem
    {
        /// <summary>
        /// Unique machine-readable identifier for the system (e.g., "Core.EventBus", "Storefront.System").
        /// Used for deduplication, lookup, and diagnostics.
        /// </summary>
        string Id { get; }

        /// <summary>
        /// Human-readable display name for logging and user-facing diagnostic reporting.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Execution priority determining the order of initialization and lifecycle dispatches.
        /// Lower values execute earlier (e.g., negative integers for low-level infrastructure, 
        /// 0 for standard gameplay systems, positive integers for UI and late observers).
        /// Systems with identical priority retain their registration order (stable sort).
        /// </summary>
        int Priority { get; }

        /// <summary>
        /// Invoked once during mod startup by <see cref="ModManager.Initialize"/>.
        /// Perform system initialization, internal cache allocation, and event subscriptions here.
        /// </summary>
        void Initialize();

        /// <summary>
        /// Invoked when a new game campaign is started in Mad Games Tycoon 2.
        /// Reset domain state to baseline values.
        /// </summary>
        void OnNewGame();

        /// <summary>
        /// Invoked when an existing saved game is loaded into memory.
        /// Rehydrate domain state from storage or game context.
        /// </summary>
        void OnSaveLoaded();

        /// <summary>
        /// Invoked when an in-game day rolls over.
        /// </summary>
        /// <param name="day">Current day index within the month or game calendar.</param>
        /// <param name="month">Current in-game month (1 to 12).</param>
        /// <param name="year">Current in-game year (e.g., 1976+).</param>
        void OnDayPassed(int day, int month, int year);

        /// <summary>
        /// Invoked when an in-game month rolls over.
        /// Used for monthly balance sheets, market sentiment shifts, and periodic accounting.
        /// </summary>
        /// <param name="month">New current in-game month (1 to 12).</param>
        /// <param name="year">Current in-game year.</param>
        void OnMonthPassed(int month, int year);

        /// <summary>
        /// Invoked when the game initiates a save operation.
        /// Prepare, flush, and serialize system state.
        /// </summary>
        void OnSave();

        /// <summary>
        /// Invoked during plugin unloading or game shutdown.
        /// Only called if <see cref="Initialize"/> completed successfully.
        /// Clean up event subscriptions, unbind hooks, and release resources.
        /// </summary>
        void OnShutdown();
    }
}

