using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Core.Persistence
{
    /// <summary>
    /// Contract implemented by modular systems that maintain persistent state across save games.
    /// Decouples individual subsystem models from the persistence engine.
    /// </summary>
    public interface IModSaveData
    {
        /// <summary>
        /// Unique, stable string identifier under which this system's serialized data is stored
        /// in the JSON sidecar envelope (e.g., "Storefront", "StockMarket", "AIResearch").
        /// </summary>
        string SaveKey { get; }

        /// <summary>
        /// Captures the current runtime state of the system as a serializable <see cref="JToken"/>.
        /// Return null if the system currently has no data to persist.
        /// </summary>
        /// <returns>A serializable token representing system state, or null.</returns>
        JToken SaveData();

        /// <summary>
        /// Restores system runtime state from the provided serialized <see cref="JToken"/>.
        /// Systems must handle null or missing fields gracefully without throwing.
        /// </summary>
        /// <param name="data">The token previously captured by <see cref="SaveData"/>, or null if missing.</param>
        void LoadData(JToken data);

        /// <summary>
        /// Resets the system's runtime state to clean, baseline default values.
        /// Invoked when creating a new game or transitioning away from an active save slot.
        /// </summary>
        void ResetState();
    }
}

