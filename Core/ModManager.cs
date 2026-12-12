using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Core.Persistence;

namespace MGT2_OverhaulMod.Core
{
    /// <summary>
    /// Central coordinator responsible for registering, sorting, initializing,
    /// dispatching lifecycle events to, and shutting down all <see cref="IModSystem"/> instances.
    /// </summary>
    public class ModManager
    {
        private readonly List<IModSystem> _registeredSystems = new List<IModSystem>();
        private readonly Dictionary<string, IModSystem> _systemMap = new Dictionary<string, IModSystem>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<IModSystem> _initializedSystems = new HashSet<IModSystem>();
        private List<IModSystem> _orderedSystems = new List<IModSystem>();

        private bool _isInitialized;
        private bool _isShutDown;

        /// <summary>
        /// Central decoupled event bus service for cross-system communication.
        /// </summary>
        public EventBus Events { get; } = new EventBus();

        /// <summary>
        /// Central persistence engine for isolated, versioned JSON sidecars.
        /// </summary>
        public SaveManager Saves { get; } = new SaveManager();

        /// <summary>
        /// Indicates whether <see cref="Initialize"/> has completed.
        /// </summary>
        public bool IsInitialized => _isInitialized;

        /// <summary>
        /// Indicates whether <see cref="Shutdown"/> has been called.
        /// </summary>
        public bool IsShutDown => _isShutDown;

        /// <summary>
        /// Read-only view of all registered systems in their current registration state.
        /// </summary>
        public IReadOnlyList<IModSystem> RegisteredSystems => _registeredSystems.AsReadOnly();

        /// <summary>
        /// Read-only view of systems that were initialized successfully and are currently active.
        /// </summary>
        public int ActiveSystemCount => _initializedSystems.Count;

        /// <summary>
        /// Registers a new gameplay system with the manager.
        /// Registration must occur before <see cref="Initialize"/> is invoked.
        /// </summary>
        /// <param name="system">The system instance to register.</param>
        /// <returns>True if registration succeeded; false if rejected.</returns>
        public bool RegisterSystem(IModSystem system)
        {
            if (system == null)
            {
                Plugin.Log?.LogWarning("[ModManager] Registration rejected: system instance cannot be null.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(system.Id))
            {
                Plugin.Log?.LogWarning($"[ModManager] Registration rejected: system '{system.Name ?? system.GetType().Name}' has an invalid or empty Id.");
                return false;
            }

            if (_isInitialized)
            {
                Plugin.Log?.LogWarning($"[ModManager] Registration rejected: cannot register '{system.Name}' ({system.Id}) because ModManager is already initialized.");
                return false;
            }

            if (_registeredSystems.Contains(system))
            {
                Plugin.Log?.LogWarning($"[ModManager] Registration rejected: instance of '{system.Id}' is already registered.");
                return false;
            }

            if (_systemMap.ContainsKey(system.Id))
            {
                Plugin.Log?.LogWarning($"[ModManager] Registration rejected: a system with Id '{system.Id}' is already registered.");
                return false;
            }

            _registeredSystems.Add(system);
            _systemMap.Add(system.Id, system);

            // Automatically register with SaveManager if system implements persistence contract
            if (system is IModSaveData saveSystem)
            {
                Saves.RegisterSystem(saveSystem);
            }

            Plugin.Log?.LogInfo($"[ModManager] Registered system: {system.Name} ({system.Id}) [Priority: {system.Priority}]");
            return true;
        }

        /// <summary>
        /// Looks up a registered system by its unique identifier.
        /// </summary>
        /// <param name="id">System unique ID (case-insensitive).</param>
        /// <returns>The system instance, or null if not found.</returns>
        public IModSystem GetSystem(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            _systemMap.TryGetValue(id, out var system);
            return system;
        }

        /// <summary>
        /// Looks up a registered system by its type.
        /// </summary>
        /// <typeparam name="T">System interface or concrete type.</typeparam>
        /// <returns>Matching system instance, or null if not found.</returns>
        public T GetSystem<T>() where T : class, IModSystem
        {
            for (int i = 0; i < _registeredSystems.Count; i++)
            {
                if (_registeredSystems[i] is T typedSystem)
                    return typedSystem;
            }

            return null;
        }

        /// <summary>
        /// Checks whether a specific system is initialized and active.
        /// </summary>
        public bool IsSystemActive(string id)
        {
            var system = GetSystem(id);
            return system != null && _initializedSystems.Contains(system);
        }

        /// <summary>
        /// Sorts all registered systems deterministically by <see cref="IModSystem.Priority"/> (ascending)
        /// and initializes them sequentially. Equal priorities preserve registration order.
        /// If a system throws an exception during initialization, it is isolated, logged as critical,
        /// and marked inactive so it will not receive subsequent lifecycle dispatches or shutdown calls.
        /// </summary>
        public void Initialize()
        {
            if (_isInitialized)
            {
                Plugin.Log?.LogWarning("[ModManager] Initialize() called more than once. Ignoring repeated call.");
                return;
            }

            if (_isShutDown)
            {
                Plugin.Log?.LogError("[ModManager] Cannot initialize ModManager after it has been shut down.");
                return;
            }

            // LINQ OrderBy performs a stable sort, preserving original registration order for identical priorities.
            _orderedSystems = _registeredSystems.OrderBy(s => s.Priority).ToList();

            Plugin.Log?.LogInfo($"[ModManager] Initializing {_orderedSystems.Count} registered system(s)...");

            for (int i = 0; i < _orderedSystems.Count; i++)
            {
                var system = _orderedSystems[i];
                try
                {
                    system.Initialize();
                    _initializedSystems.Add(system);
                    Plugin.Log?.LogInfo($"[ModManager] Initialized system [{i + 1}/{_orderedSystems.Count}]: {system.Name} ({system.Id}) [Priority: {system.Priority}]");
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[ModManager] CRITICAL: System '{system.Name}' ({system.Id}) failed during Initialize() and will be disabled: {ex}");
                }
            }

            _isInitialized = true;
            Plugin.Log?.LogInfo($"[ModManager] Initialization complete. {_initializedSystems.Count} of {_orderedSystems.Count} systems active.");
        }

        #region Lifecycle Dispatches

        /// <summary>
        /// Dispatches clean new-game initialization: resets persistent systems and informs active systems.
        /// </summary>
        public void OnNewGame()
        {
            Saves.OnNewGame();
            DispatchLifecycle(nameof(OnNewGame), s => s.OnNewGame());
        }

        /// <summary>
        /// Rehydrates persistent state from the target save identity, then dispatches <see cref="IModSystem.OnSaveLoaded"/>.
        /// </summary>
        /// <param name="identity">Target save slot identity.</param>
        public PersistenceResult LoadSaveGame(SaveIdentity identity)
        {
            var result = Saves.LoadSave(identity);
            OnSaveLoaded();
            return result;
        }

        /// <summary>
        /// Informs registered systems to flush uncommitted state via <see cref="OnSave"/>, then serializes sidecar data atomically.
        /// </summary>
        /// <param name="targetIdentity">Target save slot identity, or null to use active identity.</param>
        public PersistenceResult SaveGame(SaveIdentity targetIdentity = null)
        {
            OnSave();
            return Saves.SaveCurrent(targetIdentity);
        }

        /// <summary>
        /// Dispatches <see cref="IModSystem.OnSaveLoaded"/> to all active systems in deterministic priority order.
        /// </summary>
        public void OnSaveLoaded()
        {
            DispatchLifecycle(nameof(OnSaveLoaded), s => s.OnSaveLoaded());
        }

        /// <summary>
        /// Dispatches <see cref="IModSystem.OnDayPassed"/> to all active systems in deterministic priority order.
        /// </summary>
        public void OnDayPassed(int day, int month, int year)
        {
            DispatchLifecycle(nameof(OnDayPassed), s => s.OnDayPassed(day, month, year));
        }

        /// <summary>
        /// Dispatches <see cref="IModSystem.OnMonthPassed"/> to all active systems in deterministic priority order.
        /// </summary>
        public void OnMonthPassed(int month, int year)
        {
            DispatchLifecycle(nameof(OnMonthPassed), s => s.OnMonthPassed(month, year));
        }

        /// <summary>
        /// Dispatches <see cref="IModSystem.OnSave"/> to all active systems in deterministic priority order.
        /// </summary>
        public void OnSave()
        {
            DispatchLifecycle(nameof(OnSave), s => s.OnSave());
        }

        private void DispatchLifecycle(string lifecycleName, Action<IModSystem> action)
        {
            if (!_isInitialized)
            {
                Plugin.Log?.LogWarning($"[ModManager] Cannot dispatch {lifecycleName}: ModManager is not initialized.");
                return;
            }

            if (_isShutDown)
            {
                Plugin.Log?.LogWarning($"[ModManager] Cannot dispatch {lifecycleName}: ModManager has already shut down.");
                return;
            }

            for (int i = 0; i < _orderedSystems.Count; i++)
            {
                var system = _orderedSystems[i];
                if (!_initializedSystems.Contains(system))
                    continue;

                try
                {
                    action(system);
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[ModManager] Error in system '{system.Name}' ({system.Id}) during {lifecycleName}: {ex}");
                }
            }
        }

        #endregion

        #region Shutdown

        /// <summary>
        /// Safely shuts down all active systems in reverse priority order (highest to lowest),
        /// allowing dependent high-level systems to unbind before core infrastructure shuts down.
        /// Systems that failed during initialization are excluded.
        /// </summary>
        public void Shutdown()
        {
            if (!_isInitialized)
            {
                Plugin.Log?.LogWarning("[ModManager] Shutdown called on uninitialized ModManager. Skipping.");
                return;
            }

            if (_isShutDown)
            {
                Plugin.Log?.LogWarning("[ModManager] Shutdown called more than once. Ignoring repeated call.");
                return;
            }

            _isShutDown = true;
            Plugin.Log?.LogInfo($"[ModManager] Shutting down {_initializedSystems.Count} active system(s) in reverse order...");

            // Reverse order teardown: highest priority shuts down first, lowest priority last.
            for (int i = _orderedSystems.Count - 1; i >= 0; i--)
            {
                var system = _orderedSystems[i];
                if (!_initializedSystems.Contains(system))
                    continue;

                try
                {
                    system.OnShutdown();
                    Plugin.Log?.LogInfo($"[ModManager] Shut down system: {system.Name} ({system.Id})");
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[ModManager] Error during shutdown of system '{system.Name}' ({system.Id}): {ex}");
                }
            }

            _initializedSystems.Clear();
            Events.Clear();
            Saves.ClearActiveContext();
            Plugin.Log?.LogInfo("[ModManager] All active systems shut down successfully.");
        }

        #endregion
    }
}

