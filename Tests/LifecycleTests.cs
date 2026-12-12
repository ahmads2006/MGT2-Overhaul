using System;
using System.IO;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Lifecycle;
using MGT2_OverhaulMod.Core.Persistence;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    /// <summary>
    /// Unit tests for <see cref="GameLifecycleCoordinator"/> and its integration with
    /// <see cref="ModManager"/> and <see cref="SaveManager"/>.
    ///
    /// All tests run in pure C# without Unity, Harmony, or the game assembly.
    /// The coordinator's public API is exercised through controlled mock systems.
    /// </summary>
    public static class LifecycleTests
    {
        // Shorthand alias so individual test methods read cleanly.
        private static void A(bool cond, string name, string detail = "")
            => TestRunner.Assert(cond, name, detail);

        public static void Run(string tempDir)
        {
            Console.WriteLine("--- Running Lifecycle Coordinator Tests ---");

            RunInitializationTests();
            RunNewGameTests(tempDir);
            RunSaveLoadTests(tempDir);
            RunSaveWritingTests(tempDir);
            RunCalendarTests();
            RunSessionManagementTests(tempDir);
            RunStabilityTests();
        }

        // ─────────────────────────────────────────────────────────────────────
        // Mock subsystem — implements both IModSystem and IModSaveData so a
        // single instance can be registered with ModManager (which auto-registers
        // IModSaveData implementors with SaveManager).
        // ─────────────────────────────────────────────────────────────────────
        private class LifecycleMock : IModSystem, IModSaveData
        {
            public string Id   { get; }
            public string Name { get; }
            public int Priority => 0;
            public string SaveKey => Id;

            // Lifecycle counters
            public int InitializeCount;
            public int NewGameCount;
            public int SaveLoadedCount;
            public int SaveCount;
            public int ShutdownCount;
            public int DayPassedCount;
            public int MonthPassedCount;

            // Fault injection
            public bool ThrowOnNewGame;
            public bool ThrowOnSaveLoaded;

            // Last observed calendar values
            public int LastDay, LastMonth, LastYear;
            public int LastMonthM, LastMonthY;

            // Persistence state
            public string PersistedValue;
            public bool   ResetCalled;

            public LifecycleMock(string id, string name = null)
            {
                Id   = id;
                Name = name ?? id;
            }

            // IModSystem
            public void Initialize()    => InitializeCount++;
            public void OnShutdown()    => ShutdownCount++;
            public void OnSave()        => SaveCount++;
            public void OnDayPassed(int d, int m, int y)  { DayPassedCount++;   LastDay = d; LastMonth = m; LastYear = y; }
            public void OnMonthPassed(int m, int y)        { MonthPassedCount++; LastMonthM = m; LastMonthY = y; }

            public void OnNewGame()
            {
                if (ThrowOnNewGame) throw new InvalidOperationException($"[{Id}] Simulated OnNewGame failure.");
                NewGameCount++;
            }

            public void OnSaveLoaded()
            {
                if (ThrowOnSaveLoaded) throw new InvalidOperationException($"[{Id}] Simulated OnSaveLoaded failure.");
                SaveLoadedCount++;
            }

            // IModSaveData
            public JToken SaveData()
                => JToken.FromObject(new { Value = PersistedValue });

            public void LoadData(JToken data)
                => PersistedValue = data?["Value"]?.ToString();

            public void ResetState()
            {
                ResetCalled   = true;
                PersistedValue = null;
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // Helper: builds a fully-initialized (ModManager + coordinator + mock)
        // triple with zero disk I/O.
        // ─────────────────────────────────────────────────────────────────────
        private static (ModManager mgr, GameLifecycleCoordinator coord, LifecycleMock sys) MakeStack(string id = "test.sys")
        {
            var mgr  = new ModManager();
            var sys  = new LifecycleMock(id);
            mgr.RegisterSystem(sys);
            mgr.Initialize();
            var coord = new GameLifecycleCoordinator(mgr);
            return (mgr, coord, sys);
        }

        // =====================================================================
        // A. Initialization Tests
        // =====================================================================
        private static void RunInitializationTests()
        {
            // Test Init-1: ModManager initializes exactly once
            {
                var mgr = new ModManager();
                var sys = new LifecycleMock("init1");
                mgr.RegisterSystem(sys);
                mgr.Initialize();
                mgr.Initialize(); // second call must be a no-op

                A(mgr.IsInitialized,        "Init-1: ModManager.IsInitialized after Initialize()");
                A(sys.InitializeCount == 1, "Init-1: System.Initialize() called exactly once");
            }

            // Test Init-2: Repeated main-menu signals do not reinitialize systems
            {
                var (mgr, coord, sys) = MakeStack("init2");
                coord.OnMainMenuLoaded();
                coord.OnMainMenuLoaded();

                A(sys.InitializeCount == 1,             "Init-2: Repeated OnMainMenuLoaded does not re-initialize systems");
                A(coord.CurrentState == SessionState.MainMenu, "Init-2: State is MainMenu after repeated signals");
            }
        }

        // =====================================================================
        // B. New Game Tests
        // =====================================================================
        private static void RunNewGameTests(string tempDir)
        {
            // Test NewGame-3: New-game creation dispatches OnNewGame exactly once
            {
                var (mgr, coord, sys) = MakeStack("ng3");
                coord.OnMainMenuLoaded();
                coord.OnNewGameCreated();

                A(sys.NewGameCount == 1,                   "NewGame-3: OnNewGame dispatched exactly once");
                A(coord.CurrentState == SessionState.InGame, "NewGame-3: State is InGame after new game");
                A(coord.IsNewGameSession,                  "NewGame-3: IsNewGameSession is true");
            }

            // Test NewGame-4: OnMainMenuLoaded alone (no InitNewGame call) never dispatches OnNewGame
            {
                var (mgr, coord, sys) = MakeStack("ng4");
                coord.OnMainMenuLoaded();

                A(sys.NewGameCount == 0, "NewGame-4: Main-menu transition alone does not dispatch OnNewGame");
            }

            // Test NewGame-5: Previous save data cannot leak into new game
            {
                var mgr  = new ModManager();
                var sys  = new LifecycleMock("ng5");
                sys.PersistedValue = "StaleData";
                mgr.RegisterSystem(sys);
                mgr.Initialize();
                var coord = new GameLifecycleCoordinator(mgr);

                coord.OnNewGameCreated();

                A(sys.ResetCalled,                      "NewGame-5: ResetState() called for new game");
                A(sys.PersistedValue == null,           "NewGame-5: Persisted value cleared on new game");
                A(mgr.Saves.ActiveIdentity == null,     "NewGame-5: ActiveIdentity is null for new game session");
            }

            // Test NewGame-3b: Duplicate OnNewGameCreated signal while already InGame+IsNewGameSession is rejected
            {
                var (mgr, coord, sys) = MakeStack("ng3b");
                coord.OnMainMenuLoaded();
                coord.OnNewGameCreated();
                coord.OnNewGameCreated(); // duplicate

                A(sys.NewGameCount == 1, "NewGame-3b: Duplicate new-game signal rejected; OnNewGame dispatched once");
            }
        }

        // =====================================================================
        // C. Save Loading Tests
        // =====================================================================
        private static void RunSaveLoadTests(string tempDir)
        {
            // Test SaveLoad-6: Successful load dispatches OnSaveLoaded() exactly once
            {
                var mgr  = new ModManager();
                var sys  = new LifecycleMock("sl6");
                mgr.RegisterSystem(sys);
                mgr.Initialize();
                var coord = new GameLifecycleCoordinator(mgr);

                var id = new SaveIdentity(1, "savegame", tempDir);
                mgr.Saves.SaveCurrent(id);           // write a valid sidecar
                sys.SaveLoadedCount = 0;             // reset counter after save-triggered flush

                coord.OnSaveLoaded(id);

                A(sys.SaveLoadedCount == 1,                   "SaveLoad-6: OnSaveLoaded dispatched exactly once");
                A(coord.CurrentState == SessionState.InGame,  "SaveLoad-6: State is InGame after successful load");
                A(!coord.IsNewGameSession,                    "SaveLoad-6: IsNewGameSession is false after load");
            }

            // Test SaveLoad-7: Null identity does not dispatch OnSaveLoaded and returns failure
            {
                var (mgr, coord, sys) = MakeStack("sl7");
                var result = coord.OnSaveLoaded(null);

                A(!result.IsSuccess,                                         "SaveLoad-7: Null identity returns failure");
                A(result.Status == PersistenceStatus.InvalidSaveIdentity,   "SaveLoad-7: Status is InvalidSaveIdentity");
                A(sys.SaveLoadedCount == 0,                                  "SaveLoad-7: OnSaveLoaded not dispatched on null identity");
            }

            // Test SaveLoad-8: Switching Save A → Save B restores correct data for each slot
            {
                var mgr  = new ModManager();
                var sys  = new LifecycleMock("sl8");
                mgr.RegisterSystem(sys);
                mgr.Initialize();
                var coord = new GameLifecycleCoordinator(mgr);

                var idA = new SaveIdentity(10, "savegame", tempDir);
                var idB = new SaveIdentity(11, "savegame", tempDir);

                sys.PersistedValue = "Slot_A_Value";
                mgr.Saves.SaveCurrent(idA);

                sys.PersistedValue = "Slot_B_Value";
                mgr.Saves.SaveCurrent(idB);

                // Load A
                sys.PersistedValue = "Overwritten";
                coord.OnSaveLoaded(idA);
                A(sys.PersistedValue == "Slot_A_Value", "SaveLoad-8: Slot A restored A's data");

                // Load B — must not carry A's data
                coord.OnSaveLoaded(idB);
                A(sys.PersistedValue == "Slot_B_Value", "SaveLoad-8: Slot B restored B's data; no cross-slot contamination");
            }

            // Test SaveLoad-9: Missing sidecar (vanilla save) resets systems without error
            {
                var (mgr, coord, sys) = MakeStack("sl9");
                sys.PersistedValue = "PreviousData";

                var missing = new SaveIdentity(999, "savegame", tempDir);
                var result  = coord.OnSaveLoaded(missing);

                A(result.Status == PersistenceStatus.SidecarNotFound,   "SaveLoad-9: Missing sidecar returns SidecarNotFound");
                A(sys.PersistedValue == null,                            "SaveLoad-9: Systems reset to defaults when sidecar missing");
                A(coord.CurrentState == SessionState.InGame,             "SaveLoad-9: State is InGame even on missing sidecar");
                // OnSaveLoaded is still dispatched so systems initialize to vanilla-compatible defaults
                A(sys.SaveLoadedCount == 1,                              "SaveLoad-9: OnSaveLoaded still dispatched on missing sidecar");
            }
        }

        // =====================================================================
        // D. Save Writing Tests
        // =====================================================================
        private static void RunSaveWritingTests(string tempDir)
        {
            // Test SaveWrite-10: Sidecar is associated with the exact active save identity
            {
                var mgr  = new ModManager();
                var sys  = new LifecycleMock("sw10");
                sys.PersistedValue = "DataForSave";
                mgr.RegisterSystem(sys);
                mgr.Initialize();
                var coord = new GameLifecycleCoordinator(mgr);

                var id     = new SaveIdentity(20, "savegame", tempDir);
                var result = coord.OnGameSaved(id);

                A(result.IsSuccess,                                                "SaveWrite-10: Sidecar write succeeded");
                A(File.Exists(id.FullSidecarPath),                                 "SaveWrite-10: Sidecar file exists at correct path");
                A(mgr.Saves.ActiveIdentity?.SaveName == id.SaveName,               "SaveWrite-10: ActiveIdentity set to the saved slot");
                A(sys.SaveCount >= 1,                                              "SaveWrite-10: OnSave dispatched before serialization");
            }

            // Test SaveWrite-11: Sidecar failure does not throw to caller (vanilla save unaffected)
            {
                var (mgr, coord, sys) = MakeStack("sw11");
                var badId = new SaveIdentity(1, "savegame", @"Z:\Nonexistent\Path");

                Exception thrown = null;
                PersistenceResult result = null;
                try { result = coord.OnGameSaved(badId); }
                catch (Exception ex) { thrown = ex; }

                A(thrown == null,              "SaveWrite-11: Failed sidecar write does not throw to caller");
                A(result != null,              "SaveWrite-11: Result object returned on failure");
                A(!result.IsSuccess,           "SaveWrite-11: Result indicates failure");
                A(coord.CurrentState == SessionState.InGame, "SaveWrite-11: State restores to InGame after failed write");
            }

            // Test SaveWrite-12: Each explicit save call is an independent operation
            {
                var (mgr, coord, sys) = MakeStack("sw12");
                var id = new SaveIdentity(21, "savegame", tempDir);

                coord.OnGameSaved(id);
                coord.OnGameSaved(id); // second explicit save

                // Both saves are real operations; each should invoke OnSave exactly once.
                A(sys.SaveCount == 2,                        "SaveWrite-12: Two save calls dispatch OnSave twice");
                A(coord.CurrentState == SessionState.InGame, "SaveWrite-12: State is InGame after each save");
            }
        }

        // =====================================================================
        // E & F. Calendar Tests
        // =====================================================================
        private static void RunCalendarTests()
        {
            // Test Calendar-13: Day callback dispatched once per unique (day, month, year)
            {
                var (mgr, coord, sys) = MakeStack("cal13");
                coord.OnNewGameCreated();

                coord.OnDayPassed(1, 1, 1980);
                coord.OnDayPassed(1, 1, 1980); // duplicate — identical coordinates

                A(sys.DayPassedCount == 1,                         "Calendar-13: Duplicate day signal rejected");
                A(sys.LastDay == 1 && sys.LastMonth == 1 && sys.LastYear == 1980,
                                                                   "Calendar-13: Correct (day, month, year) forwarded");
            }

            // Test Calendar-13b: Advancing to next day fires a new dispatch
            {
                var (mgr, coord, sys) = MakeStack("cal13b");
                coord.OnNewGameCreated();

                coord.OnDayPassed(1, 1, 1980);
                coord.OnDayPassed(2, 1, 1980); // different day

                A(sys.DayPassedCount == 2, "Calendar-13b: Different day coordinates fire two dispatches");
            }

            // Test Calendar-14: Month callback dispatched once per unique (month, year)
            {
                var (mgr, coord, sys) = MakeStack("cal14");
                coord.OnNewGameCreated();

                coord.OnMonthPassed(3, 1981);
                coord.OnMonthPassed(3, 1981); // duplicate

                A(sys.MonthPassedCount == 1,                        "Calendar-14: Duplicate month signal rejected");
                A(sys.LastMonthM == 3 && sys.LastMonthY == 1981,   "Calendar-14: Correct (month, year) forwarded");
            }

            // Test Calendar-15: Year rollover — month resets to 1 with new year value
            {
                var (mgr, coord, sys) = MakeStack("cal15");
                coord.OnNewGameCreated();

                coord.OnMonthPassed(12, 1982);
                coord.OnMonthPassed(1,  1983); // year rollover

                A(sys.MonthPassedCount == 2,                       "Calendar-15: Month and year-rollover both dispatched");
                A(sys.LastMonthM == 1 && sys.LastMonthY == 1983,   "Calendar-15: Year rollover visible via OnMonthPassed(1, newYear)");
            }

            // Test Calendar-16: 60 identical Unity-Update frames produce exactly one dispatch each
            {
                var (mgr, coord, sys) = MakeStack("cal16");
                coord.OnNewGameCreated();

                for (int frame = 0; frame < 60; frame++)
                {
                    coord.OnDayPassed(2,   4, 1984);
                    coord.OnMonthPassed(4, 1984);
                }

                A(sys.DayPassedCount   == 1, "Calendar-16: 60 repeated day signals → exactly 1 OnDayPassed");
                A(sys.MonthPassedCount == 1, "Calendar-16: 60 repeated month signals → exactly 1 OnMonthPassed");
            }

            // Test Calendar-16b: Calendar guards reset on new game; same values fire again in fresh session
            {
                var (mgr, coord, sys) = MakeStack("cal16b");
                coord.OnNewGameCreated();
                coord.OnDayPassed(1, 1, 1976);

                coord.OnSessionEnded();
                coord.OnNewGameCreated(); // fresh session — guards must have reset

                coord.OnDayPassed(1, 1, 1976); // same values; should dispatch because guards reset

                A(sys.DayPassedCount == 2,
                    "Calendar-16b: Calendar guards reset on new game; same day values fire again");
            }

            // Test Calendar: Day callbacks suppressed while not InGame
            {
                var (mgr, coord, sys) = MakeStack("cal-state");
                // Coordinator starts in Uninitialized — day/month should be blocked

                coord.OnDayPassed(1, 1, 2000);
                coord.OnMonthPassed(1, 2000);

                A(sys.DayPassedCount   == 0, "Calendar-state: Day callback suppressed when not InGame");
                A(sys.MonthPassedCount == 0, "Calendar-state: Month callback suppressed when not InGame");
            }
        }

        // =====================================================================
        // G. Session Management Tests
        // =====================================================================
        private static void RunSessionManagementTests(string tempDir)
        {
            // Test SessionMgmt-17: Returning to main menu clears session context
            {
                var mgr  = new ModManager();
                var sys  = new LifecycleMock("sm17");
                mgr.RegisterSystem(sys);
                mgr.Initialize();
                var coord = new GameLifecycleCoordinator(mgr);

                var id = new SaveIdentity(30, "savegame", tempDir);
                mgr.Saves.SaveCurrent(id); // establish an active identity

                coord.OnSessionEnded();

                A(coord.CurrentState == SessionState.MainMenu, "SessionMgmt-17: State is MainMenu after session end");
                A(mgr.Saves.ActiveIdentity == null,            "SessionMgmt-17: ActiveIdentity cleared on session end");
                A(!coord.IsNewGameSession,                     "SessionMgmt-17: IsNewGameSession cleared on session end");
            }

            // Test SessionMgmt-17b: Repeated OnSessionEnded calls are idempotent
            {
                var (mgr, coord, sys) = MakeStack("sm17b");
                coord.OnNewGameCreated();
                coord.OnSessionEnded();
                coord.OnSessionEnded(); // second call must be a no-op

                A(coord.CurrentState == SessionState.MainMenu, "SessionMgmt-17b: Repeated OnSessionEnded is idempotent");
            }

            // Test SessionMgmt-18: Switching sessions does not reuse stale state
            {
                var mgr  = new ModManager();
                var sys  = new LifecycleMock("sm18");
                mgr.RegisterSystem(sys);
                mgr.Initialize();
                var coord = new GameLifecycleCoordinator(mgr);

                var idA = new SaveIdentity(40, "savegame", tempDir);
                var idB = new SaveIdentity(41, "savegame", tempDir);

                // Session 1: write and play slot A
                sys.PersistedValue = "Session_A";
                mgr.Saves.SaveCurrent(idA);
                coord.OnSessionEnded();

                // Session 2: write slot B then load it
                sys.PersistedValue = "Session_B";
                mgr.Saves.SaveCurrent(idB);
                coord.OnSaveLoaded(idB);

                A(mgr.Saves.ActiveIdentity?.SaveName == idB.SaveName,
                    "SessionMgmt-18: ActiveIdentity is slot B, not stale slot A");
                A(sys.PersistedValue == "Session_B",
                    "SessionMgmt-18: Slot B data loaded; no residue from slot A");
            }

            // Test SessionMgmt-19: Plugin shutdown blocks subsequent saves
            {
                var (mgr, coord, sys) = MakeStack("sm19");
                coord.OnShutdown();

                var id     = new SaveIdentity(50, "savegame", tempDir);
                var result = coord.OnGameSaved(id);

                A(!result.IsSuccess,                               "SessionMgmt-19: Save blocked after shutdown");
                A(result.Status == PersistenceStatus.SystemError,  "SessionMgmt-19: Status is SystemError when shutting down");
            }

            // Test SessionMgmt: Shutdown blocks new-game and load dispatches too
            {
                var (mgr, coord, sys) = MakeStack("sm-shutdown");
                coord.OnShutdown();

                coord.OnNewGameCreated();
                coord.OnSaveLoaded(new SaveIdentity(1, "savegame", tempDir));

                A(sys.NewGameCount   == 0, "SessionMgmt: OnNewGame blocked after shutdown");
                A(sys.SaveLoadedCount == 0, "SessionMgmt: OnSaveLoaded blocked after shutdown");
            }
        }

        // =====================================================================
        // H. Stability Tests
        // =====================================================================
        private static void RunStabilityTests()
        {
            // Test Stability-20: Exception in a system's OnNewGame does not escape coordinator
            {
                var mgr    = new ModManager();
                var faulty = new LifecycleMock("fault1") { ThrowOnNewGame = true };
                mgr.RegisterSystem(faulty);
                mgr.Initialize();
                var coord = new GameLifecycleCoordinator(mgr);

                Exception thrown = null;
                try { coord.OnNewGameCreated(); }
                catch (Exception ex) { thrown = ex; }

                A(thrown == null,
                    "Stability-20: Exception in system.OnNewGame does not escape coordinator");
                A(coord.CurrentState == SessionState.InGame,
                    "Stability-20: Coordinator reaches InGame even when system throws during OnNewGame");
            }

            // Test Stability-20b: Exception in a system's OnSaveLoaded does not escape coordinator
            {
                var mgr    = new ModManager();
                var faulty = new LifecycleMock("fault2") { ThrowOnSaveLoaded = true };
                mgr.RegisterSystem(faulty);
                mgr.Initialize();
                var coord = new GameLifecycleCoordinator(mgr);

                string tmpDir = Path.Combine(Path.GetTempPath(), "lc_stab_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tmpDir);
                try
                {
                    var id = new SaveIdentity(1, "savegame", tmpDir);
                    Exception thrown = null;
                    PersistenceResult result = null;
                    try { result = coord.OnSaveLoaded(id); }
                    catch (Exception ex) { thrown = ex; }

                    A(thrown == null,
                        "Stability-20b: Exception in system.OnSaveLoaded does not escape coordinator");
                    A(coord.CurrentState == SessionState.InGame,
                        "Stability-20b: State reaches InGame even when system throws during OnSaveLoaded");
                }
                finally
                {
                    try { Directory.Delete(tmpDir, true); } catch { }
                }
            }

            // Test Stability-20c: ShuttingDown state blocks all lifecycle dispatches
            {
                var (mgr, coord, sys) = MakeStack("fault3");
                coord.OnShutdown();

                coord.OnNewGameCreated();
                coord.OnDayPassed(1,   1, 1990);
                coord.OnMonthPassed(1, 1990);

                A(sys.NewGameCount   == 0, "Stability-20c: OnNewGame blocked after shutdown");
                A(sys.DayPassedCount  == 0, "Stability-20c: OnDayPassed blocked after shutdown");
                A(sys.MonthPassedCount == 0, "Stability-20c: OnMonthPassed blocked after shutdown");
            }

            // Test Stability-20d: Null ModManager rejected by constructor
            {
                Exception thrown = null;
                try { _ = new GameLifecycleCoordinator(null); }
                catch (ArgumentNullException ex) { thrown = ex; }

                A(thrown != null, "Stability-20d: Null ModManager rejected with ArgumentNullException");
            }
        }
    }
}
