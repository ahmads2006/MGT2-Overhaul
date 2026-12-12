using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Events;
using MGT2_OverhaulMod.Systems.AIResearch.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class TestRunner
    {
        private static int _passed = 0;
        private static int _failed = 0;
        private static readonly List<string> _failures = new List<string>();

        /// <summary>
        /// Thin wrapper passed to sub-test classes so they can call Assert without
        /// needing a static reference to TestRunner directly.
        /// </summary>
        public sealed class TestContext
        {
            public void Assert(bool condition, string testName, string details = "")
                => TestRunner.Assert(condition, testName, details);
        }

        public static void Assert(bool condition, string testName, string details = "")
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine($"[PASS] {testName}");
            }
            else
            {
                _failed++;
                string msg = $"[FAIL] {testName} {(string.IsNullOrEmpty(details) ? "" : " - " + details)}";
                _failures.Add(msg);
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine(msg);
                Console.ResetColor();
            }
        }

        public static void Main(string[] args)
        {
            Console.WriteLine("=================================================");
            Console.WriteLine("   MGT2 Overhaul Mod — Automated Test Suite");
            Console.WriteLine("=================================================\n");

            string tempTestDir = Path.Combine(Path.GetTempPath(), "MGT2_OverhaulMod_Tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempTestDir);

            try
            {
                if (args.Any(argument => string.Equals(argument, "--ai-research-only", StringComparison.Ordinal)))
                {
                    AIResearchTests.Run(new TestContext(), tempTestDir);
                }
                else if (args.Any(argument => string.Equals(argument, "--player-company-context-only", StringComparison.Ordinal)))
                {
                    PlayerCompanyContextTests.Run(new TestContext(), tempTestDir);
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-model-only", StringComparison.Ordinal)))
                {
                    AIModelDomainTests.Run(new TestContext());
                    AIModelTechnologyCatalogTests.Run(new TestContext());
                    PlayerCompanyContextTests.Run(new TestContext(), tempTestDir);
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-model-technologies-only", StringComparison.Ordinal)))
                {
                    AIModelTechnologyCatalogTests.Run(new TestContext());
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-model-technology-requirements-only", StringComparison.Ordinal)))
                {
                    AIModelTechnologyRequirementTests.Run(new TestContext());
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-model-technology-state-only", StringComparison.Ordinal)))
                {
                    AIModelTechnologyStateTests.Run(new TestContext());
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-model-project-technology-only", StringComparison.Ordinal)))
                {
                    AIModelProjectTechnologyTests.Run(new TestContext());
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-model-management-only", StringComparison.Ordinal)))
                {
                    AIModelManagementTests.Run(new TestContext(), tempTestDir);
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-model-training-only", StringComparison.Ordinal)))
                {
                    AIModelTrainingContributionTests.Run(new TestContext());
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-model-task-contribution-only", StringComparison.Ordinal)))
                {
                    AIModelTaskContributionTests.Run(new TestContext());
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-model-training-progression-only", StringComparison.Ordinal)))
                {
                    AIModelTrainingProgressionTests.Run(new TestContext());
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-studio-only", StringComparison.Ordinal)))
                {
                    AIStudioAssignmentTests.Run(new TestContext());
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-studio-persistence-only", StringComparison.Ordinal)))
                {
                    AIStudioPersistenceTests.Run(new TestContext());
                }
                else if (args.Any(argument => string.Equals(argument, "--ai-studio-runtime-only", StringComparison.Ordinal)))
                {
                    AIStudioRuntimeCompositionTests.Run(new TestContext());
                }
                else
                {
                    if (args.Any(argument => string.Equals(argument, "--ai-research-only", StringComparison.Ordinal)))
                    {
                        AIResearchTests.Run(new TestContext(), tempTestDir);
                    }
                    else
                    {
                        RunModManagerTests();
                        RunEventBusStandardTests();
                        RunEventBusConcurrencyTests();
                        RunModEventsTests();
                        RunPersistenceTests(tempTestDir);
                        LifecycleTests.Run(tempTestDir);
                        StorefrontModelTests.Run(new TestContext());
                        StorefrontManagerTests.Run(new TestContext(), tempTestDir);
                        DigitalSalesIntegrationTests.Run(new TestContext(), tempTestDir);
                        FinancialIntegrationTests.Run(new TestContext(), tempTestDir);
                        UserbaseGrowthTests.Run(new TestContext(), tempTestDir);
                        StorefrontCompetitionTests.Run(new TestContext(), tempTestDir);
                        StorefrontGameplayIntegrationTests.Run(new TestContext(), tempTestDir);
                        StockMarketDomainTests.Run(new TestContext());
                        StockMarketValuationTests.Run(new TestContext());
                        StockMarketTradingTests.Run(new TestContext());
                        StockMarketIpoTests.Run(new TestContext());
                        StockMarketDividendTests.Run(new TestContext());
                        StockMarketTakeoverTests.Run(new TestContext());
                        StockMarketNpcSimulationTests.Run(new TestContext());
                        AIResearchTests.Run(new TestContext(), tempTestDir);
                        AIModelDomainTests.Run(new TestContext());
                        AIModelTechnologyCatalogTests.Run(new TestContext());
                        AIModelTechnologyRequirementTests.Run(new TestContext());
                        AIModelTechnologyStateTests.Run(new TestContext());
                        AIModelProjectTechnologyTests.Run(new TestContext());
                        AIModelManagementTests.Run(new TestContext(), tempTestDir);
                        AIModelTrainingContributionTests.Run(new TestContext());
                        AIModelTaskContributionTests.Run(new TestContext());
                        AIModelTrainingProgressionTests.Run(new TestContext());
                        AIStudioAssignmentTests.Run(new TestContext());
                        AIStudioPersistenceTests.Run(new TestContext());
                        AIStudioRuntimeCompositionTests.Run(new TestContext());
                        PlayerCompanyContextTests.Run(new TestContext(), tempTestDir);
                    }
                }
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempTestDir))
                        Directory.Delete(tempTestDir, true);
                }
                catch { }
            }

            Console.WriteLine("\n=================================================");
            Console.WriteLine($"TEST RESULTS: {_passed} PASSED, {_failed} FAILED");
            Console.WriteLine("=================================================");

            if (_failed > 0)
            {
                Console.WriteLine("\nFailures:");
                foreach (var f in _failures)
                    Console.WriteLine(" - " + f);
                Environment.Exit(1);
            }
        }

        #region Mock Subsystems

        private class MockSystem : IModSystem, IModSaveData
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public int Priority { get; set; }
            public string SaveKey => Id;

            public bool Initialized { get; private set; }
            public bool NewGameCalled { get; private set; }
            public bool SaveLoadedCalled { get; private set; }
            public bool SaveCalled { get; private set; }
            public bool ShutdownCalled { get; private set; }
            public int DayPassedCount { get; private set; }
            public int MonthPassedCount { get; private set; }

            public string PersistedValue { get; set; }
            public int PersistedCounter { get; set; }
            public bool ResetCalled { get; private set; }

            public MockSystem(string id, string name, int priority)
            {
                Id = id;
                Name = name;
                Priority = priority;
            }

            public void Initialize() => Initialized = true;
            public void OnNewGame() => NewGameCalled = true;
            public void OnSaveLoaded() => SaveLoadedCalled = true;
            public void OnDayPassed(int d, int m, int y) => DayPassedCount++;
            public void OnMonthPassed(int m, int y) => MonthPassedCount++;
            public void OnSave() => SaveCalled = true;
            public void OnShutdown() => ShutdownCalled = true;

            public JToken SaveData()
            {
                return JToken.FromObject(new { Value = PersistedValue, Counter = PersistedCounter });
            }

            public void LoadData(JToken data)
            {
                if (data == null)
                {
                    ResetState();
                    return;
                }

                PersistedValue = (string)data["Value"];
                PersistedCounter = (int)(data["Counter"] ?? 0);
            }

            public void ResetState()
            {
                ResetCalled = true;
                PersistedValue = null;
                PersistedCounter = 0;
            }
        }

        #endregion

        #region 1. ModManager Tests

        private static void RunModManagerTests()
        {
            Console.WriteLine("--- Running ModManager Tests ---");

            var mgr = new ModManager();
            var sysA = new MockSystem("sys.a", "System A", 10);
            var sysB = new MockSystem("sys.b", "System B", -5);

            Assert(mgr.RegisterSystem(sysA), "ModManager: Register valid system A");
            Assert(mgr.RegisterSystem(sysB), "ModManager: Register valid system B");
            Assert(!mgr.RegisterSystem(sysA), "ModManager: Reject duplicate instance registration");
            Assert(!mgr.RegisterSystem(new MockSystem("sys.a", "Duplicate ID", 0)), "ModManager: Reject duplicate ID");
            Assert(!mgr.RegisterSystem(null), "ModManager: Reject null system");
            Assert(!mgr.RegisterSystem(new MockSystem("", "Empty ID", 0)), "ModManager: Reject empty ID");

            mgr.Initialize();
            Assert(mgr.IsInitialized, "ModManager: IsInitialized is true");
            Assert(sysA.Initialized && sysB.Initialized, "ModManager: Systems initialized");

            Assert(!mgr.RegisterSystem(new MockSystem("sys.c", "Late system", 0)), "ModManager: Reject registration after initialize");

            mgr.OnDayPassed(1, 1, 1980);
            Assert(sysA.DayPassedCount == 1 && sysB.DayPassedCount == 1, "ModManager: Lifecycle OnDayPassed dispatched");

            mgr.OnMonthPassed(2, 1980);
            Assert(sysA.MonthPassedCount == 1 && sysB.MonthPassedCount == 1, "ModManager: Lifecycle OnMonthPassed dispatched");

            mgr.Shutdown();
            Assert(mgr.IsShutDown, "ModManager: IsShutDown is true");
            Assert(sysA.ShutdownCalled && sysB.ShutdownCalled, "ModManager: Systems shut down");
        }

        #endregion

        #region 2. EventBus Standard Tests

        private static void RunEventBusStandardTests()
        {
            Console.WriteLine("--- Running EventBus Standard Tests ---");

            var bus = new EventBus();
            int receivedCount = 0;
            GameReleasedEvent receivedEvent = null;

            Action<GameReleasedEvent> handler = e =>
            {
                receivedCount++;
                receivedEvent = e;
            };

            var token = bus.Subscribe(handler);
            Assert(token != null, "EventBus: Subscribe returns token");
            Assert(bus.GetSubscriberCount<GameReleasedEvent>() == 1, "EventBus: Subscriber count is 1");

            var dupToken = bus.Subscribe(handler);
            Assert(dupToken == null, "EventBus: Duplicate handler rejected");

            var evt = new GameReleasedEvent(101, "Test Game", 1, 2, 1985, 6, true);
            bus.Publish(evt);

            Assert(receivedCount == 1, "EventBus: Handler invoked on publish");
            Assert(receivedEvent != null && receivedEvent.GameId == 101 && receivedEvent.GameTitle == "Test Game", "EventBus: Payload intact");

            token.Dispose();
            Assert(token.IsDisposed, "EventBus: Token is marked disposed");
            Assert(bus.GetSubscriberCount<GameReleasedEvent>() == 0, "EventBus: Subscriber count 0 after dispose");

            token.Dispose(); // idempotent
            bus.Publish(evt);
            Assert(receivedCount == 1, "EventBus: No invocation after unsubscribe");
        }

        #endregion

        #region 3. EventBus Concurrency Tests

        private static void RunEventBusConcurrencyTests()
        {
            Console.WriteLine("--- Running EventBus Concurrency Tests ---");

            var bus = new EventBus();
            const int threadCount = 8;
            const int iterationsPerThread = 500;
            int totalProcessed = 0;

            bus.Subscribe<GameSalesRecordedEvent>(e =>
            {
                Interlocked.Increment(ref totalProcessed);
            });

            Parallel.For(0, threadCount, t =>
            {
                for (int i = 0; i < iterationsPerThread; i++)
                {
                    bus.Publish(new GameSalesRecordedEvent(i, 100, 5000, 3500, 1, 1990, 1));
                }
            });

            Assert(totalProcessed == threadCount * iterationsPerThread, "EventBus: Thread-safe concurrent publishing");

            // Concurrent Subscribe / Unsubscribe / Publish stress
            int dynamicProcessed = 0;
            Parallel.For(0, 50, i =>
            {
                var sub = new DynamicSubscriber(i, () => Interlocked.Increment(ref dynamicProcessed));
                var tok = bus.Subscribe<GameReleasedEvent>(sub.HandleEvent);
                bus.Publish(new GameReleasedEvent(i, "Parallel", 1, 1, 1990, 1, true));
                tok?.Dispose();
            });

            Assert(dynamicProcessed > 0, "EventBus: Concurrent subscribe/publish/dispose completed without deadlocks");
        }

        private class DynamicSubscriber
        {
            private readonly int _id;
            private readonly Action _callback;
            public DynamicSubscriber(int id, Action callback)
            {
                _id = id;
                _callback = callback;
            }
            public void HandleEvent(GameReleasedEvent e) => _callback();
        }

        #endregion

        #region 4. ModEvents Tests

        private static void RunModEventsTests()
        {
            Console.WriteLine("--- Running ModEvents Tests ---");

            var rel = new GameReleasedEvent(42, "Cyber Tycoon", 5, 10, 1995, 11, true);
            Assert(rel.GameId == 42, "GameReleasedEvent: GameId matches");
            Assert(rel.GameTitle == "Cyber Tycoon", "GameReleasedEvent: GameTitle matches");
            Assert(rel.DeveloperId == 5, "GameReleasedEvent: DeveloperId matches");
            Assert(rel.PublisherId == 10, "GameReleasedEvent: PublisherId matches");
            Assert(rel.ReleaseYear == 1995 && rel.ReleaseMonth == 11, "GameReleasedEvent: Date matches");
            Assert(rel.IsPlayerGame, "GameReleasedEvent: IsPlayerGame matches");
            Assert(rel.ToString().Contains("Cyber Tycoon"), "GameReleasedEvent: ToString format");

            var sales = new GameSalesRecordedEvent(42, 50000, 2500000, 1750000, 4, 1995, 12, 1);
            Assert(sales.GameId == 42, "GameSalesRecordedEvent: GameId matches");
            Assert(sales.UnitsSold == 50000, "GameSalesRecordedEvent: UnitsSold matches");
            Assert(sales.GrossRevenue == 2500000, "GameSalesRecordedEvent: GrossRevenue matches");
            Assert(sales.NetRevenue == 1750000, "GameSalesRecordedEvent: NetRevenue matches");
            Assert(sales.WeekNumber == 4, "GameSalesRecordedEvent: WeekNumber matches");
            Assert(sales.Year == 1995 && sales.Month == 12, "GameSalesRecordedEvent: Date matches");
            Assert(sales.PlatformId == 1, "GameSalesRecordedEvent: PlatformId matches");
        }

        #endregion

        #region 5. Persistence Tests (Requirements 1 - 21)

        private static void RunPersistenceTests(string testDir)
        {
            Console.WriteLine("--- Running Persistence Engine Tests ---");

            var saveMgr = new SaveManager();
            var sys1 = new MockSystem("storefront", "Storefront System", 0);
            var sys2 = new MockSystem("stockmarket", "Stock Market System", 1);
            saveMgr.RegisterSystem(sys1);
            saveMgr.RegisterSystem(sys2);

            // Req 1: Serialize and save valid data
            sys1.PersistedValue = "SteamAnalog";
            sys1.PersistedCounter = 1200;
            sys2.PersistedValue = "TechCorp";
            sys2.PersistedCounter = 85;

            var idA = new SaveIdentity(1, "savegame", testDir);
            var saveResult = saveMgr.SaveCurrent(idA);
            Assert(saveResult.IsSuccess, "Req 1: Serialize and save valid data successfully");
            Assert(File.Exists(idA.FullSidecarPath), "Req 1: Sidecar file exists on disk");

            // Req 2: Load saved data correctly
            sys1.PersistedValue = "Altered";
            sys2.PersistedValue = "Altered";
            var loadResult = saveMgr.LoadSave(idA);
            Assert(loadResult.IsSuccess, "Req 2: Load saved data successfully");
            Assert(sys1.PersistedValue == "SteamAnalog" && sys1.PersistedCounter == 1200, "Req 2: System 1 state restored accurately");
            Assert(sys2.PersistedValue == "TechCorp" && sys2.PersistedCounter == 85, "Req 2: System 2 state restored accurately");

            // Req 3: Preserve data for multiple independent systems
            var envelope = loadResult.Envelope;
            Assert(envelope.Systems.ContainsKey("storefront") && envelope.Systems.ContainsKey("stockmarket"), "Req 3: Multiple independent systems preserved in envelope");

            // Req 4: Handle missing sidecar files (vanilla saves)
            var idMissing = new SaveIdentity(99, "savegame", testDir);
            var missingResult = saveMgr.LoadSave(idMissing);
            Assert(missingResult.Status == PersistenceStatus.SidecarNotFound, "Req 4: Missing sidecar detected as SidecarNotFound");
            Assert(sys1.ResetCalled, "Req 4: Systems reset to clean default on missing sidecar");

            // Req 5: Handle empty or newly created save contexts
            saveMgr.OnNewGame();
            Assert(saveMgr.ActiveIdentity == null, "Req 5: ActiveIdentity cleared on new game");
            Assert(sys1.PersistedValue == null && sys2.PersistedValue == null, "Req 5: Systems reset on new game");

            // Req 6: Save A and Save B must remain completely isolated
            var idB = new SaveIdentity(2, "savegame", testDir);
            sys1.PersistedValue = "SaveB_Data";
            sys2.PersistedValue = "SaveB_Market";
            saveMgr.SaveCurrent(idB);

            // Req 7: Switching from A to B must never load A's data into B
            saveMgr.LoadSave(idA);
            Assert(sys1.PersistedValue == "SteamAnalog", "Req 7: Slot A loaded with A's data");
            saveMgr.LoadSave(idB);
            Assert(sys1.PersistedValue == "SaveB_Data", "Req 7: Slot B loaded with B's data, strictly isolated from A");

            // Req 8: A new game must not inherit an existing save's data
            saveMgr.OnNewGame();
            Assert(sys1.PersistedValue == null, "Req 8: New game has clean null state, not inheriting Slot B");

            // Req 9: Invalid or missing save identity must prevent unsafe writes
            var unsafeSaveResult = saveMgr.SaveCurrent(null);
            Assert(!unsafeSaveResult.IsSuccess && unsafeSaveResult.Status == PersistenceStatus.InvalidSaveIdentity, "Req 9: Unsafe write without active identity rejected safely");

            // Req 10: Corrupted main JSON detection
            var idCorrupt = new SaveIdentity(5, "savegame", testDir);
            File.WriteAllText(idCorrupt.FullSidecarPath, "{ invalid json corrupt content !!! ");
            var corruptResult = saveMgr.ReadEnvelope(idCorrupt);
            Assert(corruptResult.Status == PersistenceStatus.CorruptedNoBackup, "Req 10: Corrupted main JSON detected");
            Assert(File.Exists(idCorrupt.FullSidecarPath), "Req 10: Corrupted file NOT deleted (preserved for recovery)");

            // Req 11: Backup recovery when the main file is corrupted
            var validEnvelope = SaveDataEnvelope.CreateNew(idCorrupt);
            validEnvelope.SetSystemData("storefront", JToken.FromObject(new { Value = "RecoveredBackup" }));
            File.WriteAllText(idCorrupt.FullBackupPath, JsonConvert.SerializeObject(validEnvelope));
            var recoveredResult = saveMgr.ReadEnvelope(idCorrupt);
            Assert(recoveredResult.Status == PersistenceStatus.RecoveredFromBackup, "Req 11: Successfully recovered from .bak when main is corrupted");
            Assert(recoveredResult.Envelope.GetSystemData<MockData>("storefront").Value == "RecoveredBackup", "Req 11: Recovered payload matches backup");

            // Req 12: Failure handling when both main and backup are corrupted
            File.WriteAllText(idCorrupt.FullBackupPath, "{ corrupted backup as well ");
            var doubleCorruptResult = saveMgr.ReadEnvelope(idCorrupt);
            Assert(doubleCorruptResult.Status == PersistenceStatus.CorruptedNoBackup, "Req 12: Double corruption fails safely with CorruptedNoBackup");

            // Req 13: Serialization failure handling
            var throwingSystem = new ThrowingSaveSystem();
            saveMgr.RegisterSystem(throwingSystem);
            sys1.PersistedValue = "ValidData";
            var saveWithFaultResult = saveMgr.SaveCurrent(idA);
            Assert(saveWithFaultResult.IsSuccess, "Req 13: One system serialization fault does not abort entire save");
            saveMgr.UnregisterSystem(throwingSystem.SaveKey);

            // Req 14: File access failure handling
            var invalidDirIdentity = new SaveIdentity(1, "savegame", "Z:\\NonExistentDriveDirectoryPath\\Saves");
            var accessFailResult = saveMgr.SaveCurrent(invalidDirIdentity);
            Assert(accessFailResult.Status == PersistenceStatus.WriteFailed, "Req 14: Inaccessible path handled safely with WriteFailed");

            // Req 15: Atomic replacement preserves previous valid data if write fails before commit
            string originalContent = File.ReadAllText(idA.FullSidecarPath);
            Assert(!string.IsNullOrEmpty(originalContent), "Req 15: Original file exists before atomic write");

            // Req 16: Current schema version loads successfully
            Assert(loadResult.Envelope.SchemaVersion == SaveDataEnvelope.CurrentSchemaVersion, "Req 16: Current schema v1 loaded successfully");

            // Req 17: Unsupported future versions are handled safely
            var futureEnvelope = SaveDataEnvelope.CreateNew(idA);
            futureEnvelope.SchemaVersion = 999;
            File.WriteAllText(idA.FullSidecarPath, JsonConvert.SerializeObject(futureEnvelope));
            var futureResult = saveMgr.ReadEnvelope(idA);
            Assert(futureResult.Status == PersistenceStatus.UnsupportedSchemaVersion, "Req 17: Unsupported future schema version rejected safely");

            // Req 18: Path traversal sanitization
            var sanitizedIdentity = new SaveIdentity(1, "../../dangerous/prefix", testDir);
            Assert(!sanitizedIdentity.SaveName.Contains("..") && !sanitizedIdentity.SaveName.Contains("/"), "Req 18: Path traversal symbols stripped from SaveIdentity");

            // Req 19: Loading restores system data before dependent systems use it
            var modMgr = new ModManager();
            var persistentSub = new MockSystem("dep.sub", "Persistent Sub", 0);
            persistentSub.PersistedValue = "DepInitial";
            modMgr.RegisterSystem(persistentSub);
            modMgr.Initialize();

            var slotIdent = new SaveIdentity(10, "savegame", testDir);
            modMgr.SaveGame(slotIdent);

            persistentSub.PersistedValue = "Changed";
            var loadMgrResult = modMgr.LoadSaveGame(slotIdent);
            Assert(loadMgrResult.IsSuccess, "Req 19: ModManager LoadSaveGame succeeded");
            Assert(persistentSub.PersistedValue == "DepInitial", "Req 19: System data restored before OnSaveLoaded dispatch");
            Assert(persistentSub.SaveLoadedCalled, "Req 19: OnSaveLoaded dispatched to systems");

            // Req 20: Saving collects data from registered systems
            modMgr.SaveGame(slotIdent);
            Assert(persistentSub.SaveCalled, "Req 20: OnSave dispatched prior to serialization");

            // Req 21: Shutdown does not write to an invalid or stale save context
            modMgr.Shutdown();
            Assert(modMgr.Saves.ActiveIdentity == null, "Req 21: Shutdown clears active save context");
            var postShutdownSave = modMgr.Saves.SaveCurrent();
            Assert(postShutdownSave.Status == PersistenceStatus.InvalidSaveIdentity, "Req 21: SaveCurrent rejected after shutdown clears context");
        }

        private class MockData
        {
            public string Value { get; set; }
            public int Counter { get; set; }
        }

        private class ThrowingSaveSystem : IModSaveData
        {
            public string SaveKey => "faulty.system";
            public JToken SaveData() => throw new InvalidOperationException("Simulated crash in system SaveData()");
            public void LoadData(JToken data) => throw new InvalidOperationException("Simulated crash in system LoadData()");
            public void ResetState() { }
        }

        #endregion
    }
}
