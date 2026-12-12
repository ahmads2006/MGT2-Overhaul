using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using MGT2_OverhaulMod.Systems.AIResearch.Events;
using MGT2_OverhaulMod.Systems.AIResearch.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIResearchTests
    {
        public static void Run(TestRunner.TestContext context, string tempDirectory)
        {
            CatalogValidation(context);
            Progression(context);
            VanillaAndDatePrerequisites(context);
            Persistence(context, tempDirectory);
            DepartmentIdentity(context, tempDirectory);
            AIResearchDepartmentSelectionTests.Run(context);
            AIResearchProgressTests.Run(context);
            AIResearchWorkTests.Run(context);
            AIResearchUpdateWorkTranspilerTests.Run(context);
        }

        private static void CatalogValidation(TestRunner.TestContext context)
        {
            AIResearchCatalog catalog = AIResearchCatalog.CreateDefault();
            context.Assert(catalog.Definitions.Count == 9, "AIResearch: default catalog contains nine stable nodes");
            context.Assert(catalog.Definitions.All(node => node.AvailableFrom == null),
                "AIResearch: no unverified historical dates are configured");

            ExpectInvalidCatalog(context, "AIResearch: reject duplicate node IDs", new[]
            {
                Definition("same", null, 1m, 1),
                Definition("same", null, 1m, 1)
            });
            ExpectInvalidCatalog(context, "AIResearch: reject missing prerequisites", new[]
            {
                Definition("child", new[] { "missing" }, 1m, 1)
            });
            ExpectInvalidCatalog(context, "AIResearch: reject cyclic prerequisites", new[]
            {
                Definition("first", new[] { "second" }, 1m, 1),
                Definition("second", new[] { "first" }, 1m, 1)
            });
            ExpectInvalidCatalog(context, "AIResearch: reject invalid work and duration", new[]
            {
                Definition("invalid", null, 0m, 0)
            });
        }

        private static void Progression(TestRunner.TestContext context)
        {
            var events = new EventBus();
            int startedEvents = 0;
            int completedEvents = 0;
            events.Subscribe<AIResearchStartedEvent>(_ => startedEvents++);
            events.Subscribe<AIResearchCompletedEvent>(_ => completedEvents++);

            var manager = new AIResearchManager(vanillaAdapter: new FakeVanillaAdapter(), events: events);
            manager.Initialize();
            context.Assert(manager.GetNodeState("ai.foundation.computation").Status == ResearchNodeStatus.Available,
                "AIResearch: foundation node starts available");
            context.Assert(manager.GetNodeState("ai.learning.statistical-models").Status == ResearchNodeStatus.Locked,
                "AIResearch: unmet AI prerequisites lock downstream node");
            context.Assert(manager.ApplyResearchWork("not-a-node", 1m, 1).Status == AIResearchOperationStatus.UnknownNode,
                "AIResearch: reject unknown node");
            context.Assert(manager.ApplyResearchWork("ai.learning.statistical-models", 1m, 1).Status ==
                    AIResearchOperationStatus.NodeNotAvailable,
                "AIResearch: reject locked node");

            const string nodeId = "ai.foundation.computation";
            context.Assert(manager.ApplyResearchWork(nodeId, 0m, 10).Status ==
                    AIResearchOperationStatus.InvalidWorkAmount,
                "AIResearch: reject nonpositive work");
            context.Assert(manager.ApplyResearchWork(nodeId, 80m, 10).IsSuccess,
                "AIResearch: first contribution starts and advances a node");
            context.Assert(manager.ApplyResearchWork("ai.foundation.data-analysis", 25m, 20).IsSuccess &&
                manager.GetNodeState("ai.foundation.data-analysis").Status == ResearchNodeStatus.Active,
                "AIResearch: different nodes progress concurrently without a global bottleneck");
            context.Assert(startedEvents == 2, "AIResearch: publish one start event per progressing node");
            context.Assert(manager.GetNodeState(nodeId).Status == ResearchNodeStatus.Active,
                "AIResearch: work alone does not bypass minimum duration");

            manager.OnDayPassed(1, 1, 1980);
            manager.OnDayPassed(1, 1, 1980);
            context.Assert(manager.GetNodeState(nodeId).WeeksElapsed == 1,
                "AIResearch: duplicate weekly callback does not advance duration");
            manager.OnDayPassed(2, 1, 1980);
            manager.OnDayPassed(3, 1, 1980);
            context.Assert(manager.GetNodeState(nodeId).Status == ResearchNodeStatus.Active,
                "AIResearch: research remains active before minimum duration");
            manager.OnDayPassed(4, 1, 1980);
            context.Assert(manager.GetNodeState(nodeId).Status == ResearchNodeStatus.Completed,
                "AIResearch: work and duration complete research");
            context.Assert(completedEvents == 1,
                "AIResearch: complete a node and publish completion once");
            context.Assert(manager.GetCompletedUnlockEffectIds().Contains("effect.ai.computation"),
                "AIResearch: expose completed unlock effect IDs");
            context.Assert(manager.ApplyResearchWork(nodeId, 1m, 10).Status == AIResearchOperationStatus.AlreadyCompleted,
                "AIResearch: prevent duplicate completion");

            var durationOnly = new AIResearchManager(vanillaAdapter: new FakeVanillaAdapter());
            durationOnly.ApplyResearchWork(nodeId, 1m, 10);
            for (int week = 1; week <= 4; week++)
                durationOnly.OnDayPassed(week, 1, 1980);
            context.Assert(durationOnly.GetNodeState(nodeId).Status == ResearchNodeStatus.Active,
                "AIResearch: duration alone does not complete research without work");
        }

        private static void VanillaAndDatePrerequisites(TestRunner.TestContext context)
        {
            AIResearchCatalog catalog = new AIResearchCatalog(new[]
            {
                Definition("gated", null, 10m, 1, new[] { 59 }, new ResearchDate(2003, 2))
            });
            var adapter = new FakeVanillaAdapter { UnlockStatus = VanillaUnlockStatus.Unknown };
            var manager = new AIResearchManager(catalog, adapter);
            manager.Initialize();
            context.Assert(manager.GetNodeState("gated").Status == ResearchNodeStatus.Locked,
                "AIResearch: unresolved vanilla unlock remains locked");
            context.Assert(manager.GetNodeState("gated").LockReason.Contains("unresolved"),
                "AIResearch: report unresolved vanilla unlock");

            adapter.UnlockStatus = VanillaUnlockStatus.Unlocked;
            adapter.CurrentDate = new ResearchDate(2003, 1);
            manager.OnMonthPassed(1, 2003);
            context.Assert(manager.GetNodeState("gated").Status == ResearchNodeStatus.Locked,
                "AIResearch: enforce configured availability date");
            adapter.CurrentDate = new ResearchDate(2003, 2);
            manager.OnMonthPassed(2, 2003);
            context.Assert(manager.GetNodeState("gated").Status == ResearchNodeStatus.Available,
                "AIResearch: permit node after vanilla and date prerequisites pass");
        }

        private static void Persistence(TestRunner.TestContext context, string tempDirectory)
        {
            string saveDirectory = Path.Combine(tempDirectory, "ai-research");
            Directory.CreateDirectory(saveDirectory);
            var manager = new AIResearchManager(vanillaAdapter: new FakeVanillaAdapter());
            manager.ApplyResearchWork("ai.foundation.computation", 80m, 10);
            manager.ApplyResearchWork("ai.foundation.data-analysis", 100m, 20);
            for (int week = 1; week <= 5; week++)
                manager.OnDayPassed(week, 3, 1980);
            manager.ApplyResearchWork("ai.learning.statistical-models", 12m, 20);
            manager.ApplyResearchWork("ai.language.text-processing", 18m, 21);
            manager.OnDayPassed(1, 4, 1980);

            var coordinator = new ModManager();
            context.Assert(coordinator.RegisterSystem(manager) && coordinator.Saves.RegisteredSystemCount == 1,
                "AIResearch: ModManager registers research state for sidecar persistence");
            var identity = new SaveIdentity(1, "savegame", saveDirectory);
            PersistenceResult saved = coordinator.Saves.SaveCurrent(identity);
            context.Assert(saved.IsSuccess, "AIResearch: SaveManager writes research sidecar");

            manager.ResetState();
            PersistenceResult loaded = coordinator.Saves.LoadSave(identity);
            ResearchNodeState restored = manager.GetNodeState("ai.foundation.data-analysis");
            ResearchNodeState restoredSecond = manager.GetNodeState("ai.learning.statistical-models");
            ResearchNodeState restoredThird = manager.GetNodeState("ai.language.text-processing");
            context.Assert(loaded.IsSuccess &&
                manager.GetNodeState("ai.foundation.computation").Status == ResearchNodeStatus.Completed &&
                restored.Status == ResearchNodeStatus.Completed &&
                restoredSecond.Status == ResearchNodeStatus.Active &&
                restoredSecond.WorkCompleted == 12m && restoredSecond.WeeksElapsed == 1 &&
                restoredThird.Status == ResearchNodeStatus.Active &&
                restoredThird.WorkCompleted == 18m && restoredThird.WeeksElapsed == 1,
                "AIResearch: sidecar restores completed and multiple concurrent node progress records");
            manager.OnDayPassed(1, 4, 1980);
            context.Assert(manager.GetNodeState("ai.learning.statistical-models").WeeksElapsed == 1 &&
                manager.GetNodeState("ai.language.text-processing").WeeksElapsed == 1,
                "AIResearch: persisted weekly key prevents duplicate tick after load");

            manager.LoadData(JObject.FromObject(new
            {
                Version = 1,
                CompletedNodeIds = new string[0],
                ActiveResearchId = "ai.foundation.data-analysis",
                ActiveWorkCompleted = 30m,
                ActiveWeeksElapsed = 2,
                HasCurrentDate = true,
                CurrentYear = 1980,
                CurrentMonth = 4,
                LastProcessedWeekKey = "1980:4:1"
            }));
            ResearchNodeState migrated = manager.GetNodeState("ai.foundation.data-analysis");
            context.Assert(migrated.Status == ResearchNodeStatus.Active &&
                migrated.WorkCompleted == 30m && migrated.WeeksElapsed == 2,
                "AIResearch: schema version 1 active progress migrates to per-node state");

            manager.LoadData(JObject.FromObject(new
            {
                Version = 2,
                CompletedNodeIds = new string[0],
                NodeProgressRecords = new[]
                {
                    new ResearchNodeProgressData
                    {
                        NodeId = "ai.foundation.computation",
                        WorkCompleted = 5m,
                        WeeksElapsed = 1,
                        HasStarted = true
                    },
                    new ResearchNodeProgressData
                    {
                        NodeId = "ai.foundation.computation",
                        WorkCompleted = 7m,
                        WeeksElapsed = 2,
                        HasStarted = true
                    }
                },
                CurrentWeek = 0,
                HasCurrentDate = false
            }));
            context.Assert(manager.GetNodeState("ai.foundation.computation").Status ==
                    ResearchNodeStatus.Available,
                "AIResearch: ambiguous duplicate progress records are ignored instead of combined");

            manager.ResetState();
            context.Assert(manager.GetNodeState("ai.foundation.computation").Status == ResearchNodeStatus.Available,
                "AIResearch: reset clears completed and active state");
        }

        private static void DepartmentIdentity(TestRunner.TestContext context, string tempDirectory)
        {
            var manager = new AIResearchDepartmentManager();
            manager.Initialize();

            manager.BeginAIDepartmentSelection();
            context.Assert(manager.HasPendingAISelection, "AIResearch departments: explicit selection establishes pending context");
            context.Assert(manager.ObserveVanillaRoomSelection(2, 2),
                "AIResearch departments: verified vanilla Research Room callback preserves context");
            context.Assert(manager.BeginConstruction(2, -1, new[]
            {
                new DepartmentRoomSnapshot(10, 2)
            }), "AIResearch departments: accepted new type-2 construction starts tracking");
            IReadOnlyList<int> registered = manager.CompleteConstruction(2, new[]
            {
                new DepartmentRoomSnapshot(10, 2),
                new DepartmentRoomSnapshot(20, 2)
            });
            context.Assert(registered.Count == 1 && registered[0] == 20 && manager.IsAIDepartment(20),
                "AIResearch departments: only the newly created room receives AI identity");
            context.Assert(manager.TryGetDepartment(20, out AIResearchDepartmentRecord record) &&
                record.PhysicalRoomType == 2 && record.Kind == AIResearchDepartmentManager.DepartmentKind &&
                record.SchemaVersion == 1,
                "AIResearch departments: identity records physical type, logical kind, and schema");
            context.Assert(!manager.IsAIDepartment(10),
                "AIResearch departments: existing vanilla Research Room remains unmarked");
            context.Assert(!manager.HasPendingAISelection,
                "AIResearch departments: successful construction clears pending context");

            manager.BeginAIDepartmentSelection();
            manager.ObserveVanillaRoomSelection(2, 2);
            manager.BeginConstruction(2, -1, new[] { new DepartmentRoomSnapshot(10, 2) });
            IReadOnlyList<int> failedConstruction = manager.CompleteConstruction(2, new[]
            {
                new DepartmentRoomSnapshot(10, 2)
            });
            context.Assert(failedConstruction.Count == 0 && !manager.HasPendingAISelection &&
                !manager.IsAIDepartment(30) && manager.IsAIDepartment(20),
                "AIResearch departments: failed construction registers nothing and clears transient selection");

            manager.BeginAIDepartmentSelection();
            manager.ObserveVanillaRoomSelection(2, 2);
            manager.CancelPendingSelection();
            context.Assert(!manager.HasPendingAISelection,
                "AIResearch departments: cancellation clears pending AI selection");
            context.Assert(!manager.ObserveVanillaRoomSelection(2, 2) &&
                !manager.BeginConstruction(2, -1, new[] { new DepartmentRoomSnapshot(10, 2) }),
                "AIResearch departments: cancel then normal Research Room build cannot inherit AI context");
            context.Assert(!manager.IsAIDepartment(30) && manager.IsAIDepartment(20),
                "AIResearch departments: cancelled selection assigns no identity and preserves existing AI rooms");

            manager.BeginAIDepartmentSelection();
            manager.ObserveVanillaRoomSelection(2, 2);
            context.Assert(!manager.BeginConstruction(2, 10, new[] { new DepartmentRoomSnapshot(10, 2) }) &&
                !manager.HasPendingAISelection,
                "AIResearch departments: redesign/replacement is not assigned new AI identity");
            manager.BeginAIDepartmentSelection();
            context.Assert(!manager.ObserveVanillaRoomSelection(3, 3) &&
                !manager.HasPendingAISelection,
                "AIResearch departments: unexpected vanilla selection clears AI context");

            context.Assert(manager.RegisterCopiedDepartment(20, 21, 2) &&
                manager.IsAIDepartment(20) && manager.IsAIDepartment(21),
                "AIResearch departments: copy receives separate identity when uniquely registered");
            context.Assert(manager.BeginMove(21) && !manager.RemoveDepartment(21) &&
                manager.CompleteMove(21, 22, 2) &&
                !manager.IsAIDepartment(21) && manager.IsAIDepartment(22),
                "AIResearch departments: move transfer survives demolition callback and changed room ID");
            context.Assert(manager.BeginMove(20) && manager.CompleteMove(20, 20, 2) &&
                manager.IsAIDepartment(20),
                "AIResearch departments: move with unchanged room ID preserves identity");
            context.Assert(manager.BeginRedesign(20, new[] { new DepartmentRoomSnapshot(20, 2) }) &&
                !manager.RemoveDepartment(20) &&
                manager.CompleteRedesign(20, 2, new[] { new DepartmentRoomSnapshot(20, 2) }) &&
                manager.IsAIDepartment(20),
                "AIResearch departments: redesign retains explicit identity when the room ID stays unchanged");
            context.Assert(manager.BeginRedesign(20, new[] { new DepartmentRoomSnapshot(20, 2) }),
                "AIResearch departments: begin tracked redesign for cancellation");
            manager.CancelPendingRedesign(new[] { new DepartmentRoomSnapshot(20, 2) });
            context.Assert(manager.IsAIDepartment(20) && !manager.HasPendingRedesign,
                "AIResearch departments: cancelled redesign retains existing room identity");
            context.Assert(manager.BeginRedesign(20, new[] { new DepartmentRoomSnapshot(20, 2) }),
                "AIResearch departments: begin tracked redesign for vanished-room cleanup");
            manager.CancelPendingRedesign(Array.Empty<DepartmentRoomSnapshot>());
            context.Assert(!manager.IsAIDepartment(20),
                "AIResearch departments: failed redesign removes identity when original room no longer exists");
            manager.BeginAIDepartmentSelection();
            manager.ObserveVanillaRoomSelection(2, 2);
            manager.BeginConstruction(2, -1, new[] { new DepartmentRoomSnapshot(10, 2) });
            manager.CompleteConstruction(2, new[]
            {
                new DepartmentRoomSnapshot(10, 2),
                new DepartmentRoomSnapshot(20, 2)
            });
            context.Assert(manager.BeginRedesign(20, new[] { new DepartmentRoomSnapshot(20, 2) }) &&
                manager.CompleteRedesign(20, 2, new[] { new DepartmentRoomSnapshot(23, 2) }) &&
                !manager.IsAIDepartment(20) && manager.IsAIDepartment(23),
                "AIResearch departments: redesign transfers explicit identity to one replacement room");
            context.Assert(manager.BeginRedesign(23, new[] { new DepartmentRoomSnapshot(23, 2) }) &&
                !manager.CompleteRedesign(23, 1, new[] { new DepartmentRoomSnapshot(23, 1) }) &&
                !manager.IsAIDepartment(23),
                "AIResearch departments: redesign to another physical room type removes AI identity");
            context.Assert(manager.RemoveDepartment(22) && !manager.IsAIDepartment(22),
                "AIResearch departments: demolition removes identity by room ID");
            context.Assert(!manager.RegisterCopiedDepartment(10, 30, 2) &&
                !manager.RegisterCopiedDepartment(20, 31, 1),
                "AIResearch departments: copy rejects vanilla sources and non-type-2 results");

            manager.BeginAIDepartmentSelection();
            manager.ObserveVanillaRoomSelection(2, 2);
            manager.BeginConstruction(2, -1, new[] { new DepartmentRoomSnapshot(10, 2) });
            manager.CompleteConstruction(2, new[]
            {
                new DepartmentRoomSnapshot(10, 2),
                new DepartmentRoomSnapshot(20, 2)
            });
            JToken serialized = manager.SaveData();
            var restored = new AIResearchDepartmentManager(() => new[]
            {
                new DepartmentRoomSnapshot(20, 2),
                new DepartmentRoomSnapshot(21, 1)
            });
            restored.LoadData(serialized);
            restored.OnSaveLoaded();
            context.Assert(restored.IsAIDepartment(20) && !restored.IsAIDepartment(21) &&
                restored.Count == 1,
                "AIResearch departments: sidecar load reconciles against loaded room IDs and physical types");

            var duplicateData = new JObject
            {
                ["Version"] = 1,
                ["Departments"] = JArray.Parse(JsonConvert.SerializeObject(new[]
                {
                    new AIResearchDepartmentRecord(40, 2, "AIResearch", 1),
                    new AIResearchDepartmentRecord(40, 2, "AIResearch", 1),
                    new AIResearchDepartmentRecord(-1, 2, "AIResearch", 1),
                    new AIResearchDepartmentRecord(41, 1, "AIResearch", 1),
                    new AIResearchDepartmentRecord(42, 2, "VanillaResearch", 1)
                }))
            };
            restored.LoadData(duplicateData);
            context.Assert(restored.Count == 0 &&
                restored.ResolveIdentity(40, 2, out _, out _) == DepartmentIdentityResolution.Invalid &&
                restored.ResolveIdentity(41, 2, out _, out _) == DepartmentIdentityResolution.Invalid &&
                restored.ResolveIdentity(42, 2, out _, out _) == DepartmentIdentityResolution.Invalid,
                "AIResearch departments: sidecar load quarantines duplicate and malformed identities");

            restored.OnNewGame();
            context.Assert(restored.Count == 0 && !restored.HasPendingAISelection,
                "AIResearch departments: new game clears identities and pending selection");
            restored.LoadData(serialized);
            restored.OnShutdown();
            context.Assert(restored.IsAIDepartment(20),
                "AIResearch departments: shutdown preserves persisted in-memory identity");

            string saveDirectory = Path.Combine(tempDirectory, "ai-departments");
            Directory.CreateDirectory(saveDirectory);
            var coordinator = new ModManager();
            var persistentManager = new AIResearchDepartmentManager();
            coordinator.RegisterSystem(persistentManager);
            context.Assert(coordinator.Saves.RegisteredSystemCount == 1,
                "AIResearch departments: ModManager registers dedicated sidecar key");
            persistentManager.LoadData(serialized);
            var identity = new SaveIdentity(2, "savegame", saveDirectory);
            PersistenceResult saved = coordinator.Saves.SaveCurrent(identity);
            persistentManager.ResetState();
            PersistenceResult loaded = coordinator.Saves.LoadSave(identity);
            context.Assert(saved.IsSuccess && loaded.IsSuccess && persistentManager.IsAIDepartment(20),
                "AIResearch departments: SaveManager round-trips identity through sidecar JSON");
        }

        private static void ExpectInvalidCatalog(
            TestRunner.TestContext context,
            string name,
            IEnumerable<ResearchNodeDefinition> definitions)
        {
            bool rejected = false;
            try
            {
                new AIResearchCatalog(definitions);
            }
            catch (ArgumentException)
            {
                rejected = true;
            }

            context.Assert(rejected, name);
        }

        private static ResearchNodeDefinition Definition(
            string id,
            IEnumerable<string> prerequisites,
            decimal cost,
            int duration,
            IEnumerable<int> vanillaPrerequisites = null,
            ResearchDate? availableFrom = null)
        {
            return new ResearchNodeDefinition(
                id,
                id,
                AIResearchCategory.Foundations,
                prerequisites,
                vanillaPrerequisites,
                cost,
                duration,
                availableFrom,
                new[] { "effect." + id });
        }

        private sealed class FakeVanillaAdapter : IVanillaResearchPrerequisiteAdapter
        {
            public VanillaUnlockStatus UnlockStatus { get; set; } = VanillaUnlockStatus.Unlocked;
            public ResearchDate? CurrentDate { get; set; } = new ResearchDate(1980, 1);

            public VanillaUnlockStatus GetUnlockStatus(int vanillaUnlockId, out string reason)
            {
                reason = UnlockStatus == VanillaUnlockStatus.Unknown ? "test identifier is unresolved" : null;
                return UnlockStatus;
            }

            public bool TryGetCurrentDate(out ResearchDate currentDate)
            {
                currentDate = CurrentDate ?? default(ResearchDate);
                return CurrentDate.HasValue;
            }
        }
    }
}
