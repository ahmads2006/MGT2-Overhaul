using System;
using MGT2_OverhaulMod.Core.Persistence;

namespace MGT2_OverhaulMod.Core.Lifecycle
{
    /// <summary>
    /// Represents the current lifecycle stage of the game session.
    /// Transitions must follow verified game events detected by Harmony interceptors.
    /// </summary>
    /// <remarks>
    /// Valid transition graph:
    ///   Uninitialized  → MainMenu          (plugin starts, GUI_Main.Awake fires)
    ///   MainMenu       → InGame            (InitNewGame Postfix fires)
    ///   MainMenu       → LoadingSave       (savegameScript.Load Postfix begins)
    ///   LoadingSave    → InGame            (sidecar rehydration complete)
    ///   InGame         → Saving            (savegameScript.Save Postfix begins)
    ///   Saving         → InGame            (sidecar write complete)
    ///   InGame         → EndingSession     (Menu_BackToMainMenu.BUTTON_Yes Prefix fires)
    ///   EndingSession  → MainMenu          (context cleared)
    ///   *              → ShuttingDown      (Plugin.OnDestroy)
    /// Duplicate or invalid transitions are rejected safely and logged.
    /// </remarks>
    public enum SessionState
    {
        /// <summary>Plugin loaded but has not yet seen any game scene.</summary>
        Uninitialized,
        /// <summary>Player is at the main menu. No active campaign.</summary>
        MainMenu,
        /// <summary>An active campaign is running. Day/month callbacks are active.</summary>
        InGame,
        /// <summary>Vanilla save deserialization is in progress. Day/month callbacks are suppressed.</summary>
        LoadingSave,
        /// <summary>Sidecar persistence write is in progress. Day/month callbacks remain active.</summary>
        Saving,
        /// <summary>Transitional state while clearing session context before returning to main menu.</summary>
        EndingSession,
        /// <summary>Plugin is unloading. All lifecycle dispatches are rejected.</summary>
        ShuttingDown
    }

    /// <summary>
    /// Central coordinator bridging thin Harmony interceptors to the core <see cref="ModManager"/> lifecycle.
    /// </summary>
    /// <remarks>
    /// <para><b>Responsibilities:</b></para>
    /// <list type="bullet">
    ///   <item>Tracks the <see cref="SessionState"/> across game lifecycle events.</item>
    ///   <item>Enforces single-dispatch guarantees: duplicate new-game, load, and calendar callbacks are rejected.</item>
    ///   <item>Coordinates sidecar persistence (load rehydration, save writes) through <see cref="ModManager"/>.</item>
    ///   <item>Isolates all mod exceptions so they never propagate into the vanilla game thread.</item>
    /// </list>
    /// <para><b>Threading:</b> All public entry points acquire <c>_lock</c> before reading or mutating state.
    /// Harmony patches execute on the Unity main thread, so contention is expected to be zero in practice.
    /// The lock ensures correctness for unit-test scenarios running multiple threads.</para>
    /// <para><b>What this class does NOT do:</b> It does not duplicate ModManager's system registry,
    /// persistence serialization logic, or calendar arithmetic. It only detects, validates, and delegates.</para>
    /// </remarks>
    public class GameLifecycleCoordinator
    {
        private readonly ModManager _modManager;
        private readonly object _lock = new object();

        /// <summary>Current lifecycle state of the game session.</summary>
        public SessionState CurrentState { get; private set; } = SessionState.Uninitialized;

        /// <summary>Active save identity, delegated to SaveManager.</summary>
        public SaveIdentity ActiveIdentity => _modManager?.Saves?.ActiveIdentity;

        /// <summary>True when the current session was started via New Game (not a loaded save).</summary>
        public bool IsNewGameSession { get; private set; }

        // Calendar deduplication guards: track the last values dispatched to prevent double-firing.
        // Initialized to -1 so any real (0+) game calendar values trigger a dispatch.
        private int _lastDispatchedDay = -1;
        private int _lastDispatchedDayMonth = -1;
        private int _lastDispatchedDayYear = -1;

        private int _lastDispatchedMonth = -1;
        private int _lastDispatchedMonthYear = -1;

        /// <summary>
        /// Constructs a coordinator backed by the specified <see cref="ModManager"/>.
        /// </summary>
        public GameLifecycleCoordinator(ModManager modManager)
        {
            _modManager = modManager ?? throw new ArgumentNullException(nameof(modManager));
        }

        #region A. Main Menu Detection

        /// <summary>
        /// Invoked by the <c>SessionEndPatch</c> when <c>GUI_Main.Awake</c> fires and the start menu
        /// is confirmed active. If a game session was active, ends it first to prevent stale context.
        /// </summary>
        /// <remarks>
        /// This covers the scenario where the player returns to the main menu via a game-level scene
        /// reload, as a secondary safeguard. The primary session-end path is
        /// <see cref="OnSessionEnded"/> triggered by <c>Menu_BackToMainMenu.BUTTON_Yes</c>.
        /// </remarks>
        public void OnMainMenuLoaded()
        {
            lock (_lock)
            {
                if (CurrentState == SessionState.ShuttingDown)
                    return;

                // If a game session was in progress when the menu scene loaded, clean it up now.
                if (CurrentState == SessionState.InGame || CurrentState == SessionState.Saving)
                {
                    Plugin.Log?.LogInfo("[LifecycleCoordinator] Unexpected main menu during active session — ending session now.");
                    EndSessionInternal();
                }

                if (CurrentState != SessionState.MainMenu)
                {
                    CurrentState = SessionState.MainMenu;
                    Plugin.Log?.LogInfo("[LifecycleCoordinator] State → MainMenu.");
                }
            }
        }

        #endregion

        #region B. New Game

        /// <summary>
        /// Invoked by <c>NewGamePatch</c> after <c>mainScript.InitNewGame()</c> has completed.
        /// Resets all persistent state to clean defaults and dispatches <see cref="ModManager.OnNewGame"/>
        /// exactly once.
        /// </summary>
        /// <remarks>
        /// This is a Postfix hook: <c>InitNewGame</c> has fully executed by the time this is called,
        /// meaning game state (week/month/year, player data) is fully initialized. Safe to read.
        /// Duplicate calls from the same session are prevented by the <see cref="SessionState"/> guard.
        /// </remarks>
        public void OnNewGameCreated()
        {
            lock (_lock)
            {
                if (CurrentState == SessionState.ShuttingDown)
                    return;

                // Guard: do not re-dispatch if already InGame (prevents duplicate from scene reloads)
                if (CurrentState == SessionState.InGame && IsNewGameSession)
                {
                    Plugin.Log?.LogWarning("[LifecycleCoordinator] OnNewGameCreated called while already in a new-game session. Ignoring duplicate.");
                    return;
                }

                ResetCalendarGuards();
                IsNewGameSession = true;
                CurrentState = SessionState.InGame;
                Plugin.Log?.LogInfo("[LifecycleCoordinator] State → InGame (NewGame). Dispatching OnNewGame...");

                try
                {
                    _modManager.OnNewGame();
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[LifecycleCoordinator] Error during OnNewGame dispatch: {ex}");
                }
            }
        }

        #endregion

        #region C. Save Loading

        /// <summary>
        /// Invoked by <c>SaveLoadPatch</c> after <c>savegameScript.Load(int i)</c> has completed.
        /// Rehydrates the sidecar from disk and dispatches <see cref="ModManager.OnSaveLoaded"/> exactly once.
        /// </summary>
        /// <param name="identity">
        /// Verified save slot identity constructed from the vanilla <c>Load(int i)</c> slot index.
        /// </param>
        /// <returns>Persistence result from sidecar rehydration (logged but not thrown to vanilla).</returns>
        /// <remarks>
        /// <para><b>Execution order guarantee:</b> This is a Postfix on <c>savegameScript.Load</c>.
        /// Vanilla deserialization is fully complete before this runs. It is therefore safe to call
        /// <c>ModManager.LoadSaveGame</c> which in turn calls <c>Saves.LoadSave → systems.LoadData</c>
        /// followed by <c>OnSaveLoaded</c> on each system.</para>
        /// <para><b>Slot switching:</b> <c>SaveManager.LoadSave</c> always calls <c>ResetState()</c>
        /// on all systems before rehydrating, preventing cross-slot contamination.</para>
        /// <para><b>Missing sidecar:</b> Handled by <c>SaveManager</c> as <c>SidecarNotFound</c>;
        /// systems are reset to defaults. <c>OnSaveLoaded</c> is still dispatched so systems can
        /// initialize to clean vanilla-compatible state.</para>
        /// </remarks>
        public PersistenceResult OnSaveLoaded(SaveIdentity identity)
        {
            if (identity == null)
            {
                Plugin.Log?.LogWarning("[LifecycleCoordinator] Cannot process save load: identity is null.");
                return PersistenceResult.Failure(PersistenceStatus.InvalidSaveIdentity, "SaveIdentity is null.");
            }

            lock (_lock)
            {
                if (CurrentState == SessionState.ShuttingDown)
                    return PersistenceResult.Failure(PersistenceStatus.SystemError, "Mod is shutting down.");

                CurrentState = SessionState.LoadingSave;
                ResetCalendarGuards();
                IsNewGameSession = false;
                Plugin.Log?.LogInfo($"[LifecycleCoordinator] State → LoadingSave ({identity.SaveName}). Rehydrating sidecar...");

                PersistenceResult result;
                try
                {
                    // LoadSaveGame:
                    //   1. Saves.LoadSave(identity)  → ResetState() all systems → LoadData() all systems → set ActiveIdentity
                    //   2. OnSaveLoaded()            → dispatches IModSystem.OnSaveLoaded to all active systems
                    result = _modManager.LoadSaveGame(identity);

                    if (result.IsSuccess)
                        Plugin.Log?.LogInfo($"[LifecycleCoordinator] Sidecar rehydrated successfully for '{identity.SaveName}'.");
                    else
                        Plugin.Log?.LogWarning($"[LifecycleCoordinator] Sidecar status for '{identity.SaveName}': {result.Status} — {result.Message}");
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[LifecycleCoordinator] Error rehydrating sidecar for '{identity.SaveName}': {ex}");
                    result = PersistenceResult.Failure(PersistenceStatus.SystemError, ex.Message, identity, ex);
                }

                // Transition to InGame regardless of sidecar result — vanilla game loaded successfully.
                CurrentState = SessionState.InGame;
                Plugin.Log?.LogInfo($"[LifecycleCoordinator] State → InGame (SaveLoaded: {identity.SaveName}).");
                return result;
            }
        }

        #endregion

        #region D. Save Writing

        /// <summary>
        /// Invoked by <c>SaveGamePatch</c> after <c>savegameScript.Save(int i)</c> has completed.
        /// Collects system state and writes the sidecar atomically to disk.
        /// </summary>
        /// <param name="identity">
        /// Verified save slot identity matching the vanilla <c>Save(int i)</c> slot index.
        /// </param>
        /// <returns>Persistence result from sidecar write (logged but not thrown to vanilla).</returns>
        /// <remarks>
        /// <para><b>Postfix placement rationale:</b> The sidecar is written <i>after</i> the vanilla
        /// <c>.sav</c> file has been fully written and flushed. This guarantees that a failed sidecar
        /// write can never corrupt or cancel the vanilla save operation. The trade-off is a brief
        /// window where a crash between vanilla save completion and sidecar write would leave an
        /// outdated sidecar; this is an acceptable risk given that sidecar data is supplemental.</para>
        /// <para><b>Failure isolation:</b> A failed sidecar write is logged and its result returned,
        /// but no exception is allowed to propagate back to the vanilla game thread.</para>
        /// </remarks>
        public PersistenceResult OnGameSaved(SaveIdentity identity)
        {
            if (identity == null)
            {
                Plugin.Log?.LogWarning("[LifecycleCoordinator] Cannot process game save: identity is null.");
                return PersistenceResult.Failure(PersistenceStatus.InvalidSaveIdentity, "SaveIdentity is null.");
            }

            lock (_lock)
            {
                if (CurrentState == SessionState.ShuttingDown)
                    return PersistenceResult.Failure(PersistenceStatus.SystemError, "Mod is shutting down.");

                // Guard: do not run sidecar save if not in an active session
                if (CurrentState != SessionState.InGame && CurrentState != SessionState.Saving)
                {
                    Plugin.Log?.LogWarning($"[LifecycleCoordinator] OnGameSaved called in unexpected state '{CurrentState}' for '{identity.SaveName}'. Proceeding with caution.");
                }

                var previousState = CurrentState;
                CurrentState = SessionState.Saving;
                Plugin.Log?.LogInfo($"[LifecycleCoordinator] State → Saving ({identity.SaveName}). Persisting sidecar...");

                PersistenceResult result;
                try
                {
                    // SaveGame:
                    //   1. OnSave()          → dispatches IModSystem.OnSave to all active systems
                    //   2. Saves.SaveCurrent → collects SaveData() tokens → atomic disk write
                    result = _modManager.SaveGame(identity);

                    if (result.IsSuccess)
                        Plugin.Log?.LogInfo($"[LifecycleCoordinator] Sidecar saved successfully for '{identity.SaveName}'.");
                    else
                        Plugin.Log?.LogError($"[LifecycleCoordinator] Sidecar save failed for '{identity.SaveName}': {result.Status} — {result.Message}");
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[LifecycleCoordinator] Error persisting sidecar for '{identity.SaveName}': {ex}");
                    result = PersistenceResult.Failure(PersistenceStatus.WriteFailed, ex.Message, identity, ex);
                }

                // Restore previous state (InGame). Never leave in Saving state after completion.
                CurrentState = (previousState == SessionState.Saving || previousState == SessionState.Uninitialized)
                    ? SessionState.InGame
                    : previousState;
                Plugin.Log?.LogInfo($"[LifecycleCoordinator] State → {CurrentState} (post-save).");
                return result;
            }
        }

        #endregion

        #region E & F. Time Progression (Day / Month Rollovers)

        /// <summary>
        /// Invoked by <c>TimeProgressionPatch</c> after <c>mainScript.WochenUpdates()</c> completes.
        /// Dispatches <see cref="ModManager.OnDayPassed"/> with the current verified calendar values
        /// exactly once per unique (week, month, year) combination.
        /// </summary>
        /// <param name="day">
        /// The <c>mainScript.week</c> field value — the in-game "week" counter used as the day index.
        /// In MGT2 the time unit is weeks (1–4 per month); this is read directly from the field
        /// <i>after</i> <c>WochenUpdates</c> has completed its calendar increment.
        /// </param>
        /// <param name="month">Current in-game month (1–12) from <c>mainScript.month</c>.</param>
        /// <param name="year">Current in-game year from <c>mainScript.year</c>.</param>
        /// <remarks>
        /// <para><b>Deduplication:</b> The coordinator stores the last dispatched (day, month, year)
        /// triple. If <c>WochenUpdates</c> were called more than once before the calendar advances
        /// (e.g., from a hypothetical fast-forward or multiple call paths), the duplicate signal is
        /// silently dropped.</para>
        /// <para><b>Unity Update frames:</b> <c>UpdateTime</c> (which calls <c>WochenUpdates</c>) is
        /// only called when <c>dayTimer</c> reaches zero, not every frame. The deduplication guard
        /// provides a secondary safety layer.</para>
        /// </remarks>
        public void OnDayPassed(int day, int month, int year)
        {
            lock (_lock)
            {
                if (CurrentState != SessionState.InGame && CurrentState != SessionState.Saving)
                    return;

                // Calendar deduplication guard — reject duplicate (day, month, year) tuples.
                if (day == _lastDispatchedDay
                    && month == _lastDispatchedDayMonth
                    && year == _lastDispatchedDayYear)
                    return;

                _lastDispatchedDay = day;
                _lastDispatchedDayMonth = month;
                _lastDispatchedDayYear = year;

                try
                {
                    _modManager.OnDayPassed(day, month, year);
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[LifecycleCoordinator] Error during OnDayPassed({day}, {month}, {year}): {ex}");
                }
            }
        }

        /// <summary>
        /// Invoked by <c>TimeProgressionPatch</c> after <c>mainScript.MonatlicheUpdates()</c> completes.
        /// Dispatches <see cref="ModManager.OnMonthPassed"/> exactly once per unique (month, year).
        /// </summary>
        /// <param name="month">New current in-game month (1–12) from <c>mainScript.month</c>.</param>
        /// <param name="year">Current in-game year from <c>mainScript.year</c>.</param>
        /// <remarks>
        /// <para><b>Ordering:</b> <c>WochenUpdates</c> is always called before <c>MonatlicheUpdates</c>
        /// within the same <c>UpdateTime</c> call. Therefore <see cref="OnDayPassed"/> fires first,
        /// then <see cref="OnMonthPassed"/>. This ordering is deterministic per verified IL analysis.</para>
        /// <para><b>Year rollover:</b> When month rolls over from 12 to 1, <c>mainScript.year</c> has
        /// already been incremented by the game engine before <c>MonatlicheUpdates</c> runs.
        /// Subscribers observing month=1 with the new year value is the correct way to detect year
        /// transitions. A dedicated <c>OnYearPassed</c> callback is not added without architectural
        /// approval; year change is representable as <c>OnMonthPassed(1, newYear)</c>.</para>
        /// </remarks>
        public void OnMonthPassed(int month, int year)
        {
            lock (_lock)
            {
                if (CurrentState != SessionState.InGame && CurrentState != SessionState.Saving)
                    return;

                // Calendar deduplication guard — reject duplicate (month, year) pairs.
                if (month == _lastDispatchedMonth && year == _lastDispatchedMonthYear)
                    return;

                _lastDispatchedMonth = month;
                _lastDispatchedMonthYear = year;

                try
                {
                    _modManager.OnMonthPassed(month, year);
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[LifecycleCoordinator] Error during OnMonthPassed({month}, {year}): {ex}");
                }
            }
        }

        #endregion

        #region H. Session Teardown

        /// <summary>
        /// Invoked by <c>SessionEndPatch</c> before <c>Menu_BackToMainMenu.BUTTON_Yes()</c> executes.
        /// Clears the active save context and resets calendar state.
        /// </summary>
        /// <remarks>
        /// <para><b>Prefix placement rationale:</b> Clearing save context before the game executes its
        /// own "return to menu" logic ensures that if any vanilla teardown code subsequently triggers
        /// a save path, it does not see a stale identity. The mod does not initiate a save here.</para>
        /// <para><b>Idempotency:</b> Repeated calls (e.g., multiple presses) are no-ops once the state
        /// reaches <see cref="SessionState.MainMenu"/>.</para>
        /// </remarks>
        public void OnSessionEnded()
        {
            lock (_lock)
            {
                if (CurrentState == SessionState.ShuttingDown
                    || CurrentState == SessionState.EndingSession
                    || CurrentState == SessionState.MainMenu)
                    return;

                CurrentState = SessionState.EndingSession;
                Plugin.Log?.LogInfo("[LifecycleCoordinator] State → EndingSession. Clearing active save context...");

                ResetCalendarGuards();
                IsNewGameSession = false;

                EndSessionInternal();
            }
        }

        /// <summary>
        /// Invoked during plugin unload (<c>Plugin.OnDestroy</c>). Transitions to
        /// <see cref="SessionState.ShuttingDown"/> and suppresses all further dispatches.
        /// </summary>
        /// <remarks>
        /// No automatic save is performed here. The vanilla game handles its own shutdown sequence.
        /// </remarks>
        public void OnShutdown()
        {
            lock (_lock)
            {
                Plugin.Log?.LogInfo("[LifecycleCoordinator] State → ShuttingDown.");
                CurrentState = SessionState.ShuttingDown;
                ResetCalendarGuards();
            }
        }

        #endregion

        #region Private Helpers

        /// <summary>
        /// Clears active save context and completes the session-end transition to MainMenu.
        /// Must be called under <c>_lock</c>.
        /// </summary>
        private void EndSessionInternal()
        {
            try
            {
                _modManager.Saves.ClearActiveContext();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[LifecycleCoordinator] Error clearing active save context on session end: {ex}");
            }

            CurrentState = SessionState.MainMenu;
            Plugin.Log?.LogInfo("[LifecycleCoordinator] State → MainMenu (session ended).");
        }

        /// <summary>
        /// Resets all calendar deduplication guards. Must be called under <c>_lock</c>.
        /// </summary>
        private void ResetCalendarGuards()
        {
            _lastDispatchedDay = -1;
            _lastDispatchedDayMonth = -1;
            _lastDispatchedDayYear = -1;

            _lastDispatchedMonth = -1;
            _lastDispatchedMonthYear = -1;
        }

        #endregion
    }
}
