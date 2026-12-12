using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using MGT2_OverhaulMod.Systems.AIResearch.Models;
using MGT2_OverhaulMod.Systems.AIResearch.UI;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIResearchDepartmentSelectionTests
    {
        public static void Run(TestRunner.TestContext context)
        {
            var departments = new AIResearchDepartmentManager();
            departments.LoadData(JObject.FromObject(new
            {
                Version = 1,
                Departments = new[]
                {
                    new AIResearchDepartmentRecord(10, 2, "AIResearch", 1),
                    new AIResearchDepartmentRecord(20, 2, "AIResearch", 1)
                }
            }));

            var research = new AIResearchManager(vanillaAdapter: new TestVanillaAdapter());
            research.Initialize();
            var selections = new AIResearchDepartmentSelectionManager(departments, research);

            context.Assert(
                selections.SelectProject(10, "ai.foundation.computation", 2).IsSuccess &&
                selections.SelectProject(20, "ai.foundation.data-analysis", 2).IsSuccess &&
                selections.GetSelectedNodeId(10) == "ai.foundation.computation" &&
                selections.GetSelectedNodeId(20) == "ai.foundation.data-analysis",
                "AIResearchSelection: departments keep independent selected projects");
            context.Assert(
                research.GetNodeState("ai.foundation.computation").Status == ResearchNodeStatus.Available &&
                research.GetNodeState("ai.foundation.computation").WorkCompleted == 0m,
                "AIResearchSelection: selection does not start or progress global research");
            context.Assert(
                selections.SelectProject(10, "ai.learning.neural-networks", 2).Status ==
                    AIResearchOperationStatus.NodeNotAvailable &&
                selections.SelectProject(10, "not-a-node", 2).Status ==
                    AIResearchOperationStatus.UnknownNode &&
                selections.SelectProject(99, "ai.foundation.computation", 2).Status ==
                    AIResearchOperationStatus.NodeNotAvailable,
                "AIResearchSelection: reject locked, unknown, and non-department selections");

            AIResearchProjectView selectedView = new AIResearchProjectView(
                research.GetNodeState("ai.foundation.computation"),
                true);
            AIResearchProjectView availableView = new AIResearchProjectView(
                research.GetNodeState("ai.foundation.data-analysis"),
                false);
            AIResearchProjectView lockedView = new AIResearchProjectView(
                research.GetNodeState("ai.learning.neural-networks"),
                false);
            var activeResearch = new AIResearchManager(vanillaAdapter: new TestVanillaAdapter());
            activeResearch.ApplyResearchWork("ai.foundation.computation", 1m, 10);
            AIResearchProjectView activeView = new AIResearchProjectView(
                activeResearch.GetNodeState("ai.foundation.computation"),
                false);
            AIResearchProjectView selectedActiveView = new AIResearchProjectView(
                activeResearch.GetNodeState("ai.foundation.computation"),
                true);
            var completedResearch = new AIResearchManager(vanillaAdapter: new TestVanillaAdapter());
            completedResearch.ApplyResearchWork("ai.foundation.computation", 80m, 10);
            for (int week = 1; week <= 4; week++)
                completedResearch.OnDayPassed(week, 1, 2000);
            AIResearchProjectView completedView = new AIResearchProjectView(
                completedResearch.GetNodeState("ai.foundation.computation"),
                false);
            context.Assert(
                selectedView.IsSelectedForDepartment && selectedView.CanSelect &&
                availableView.CanSelect && !lockedView.CanSelect &&
                activeView.State.Status == ResearchNodeStatus.Active && activeView.CanSelect &&
                selectedActiveView.CanSelect &&
                completedView.State.Status == ResearchNodeStatus.Completed && !completedView.CanSelect,
                "AIResearchSelection: UI view distinguishes selected, available, locked, active, and completed states");

            var activeSelectionResearch = new AIResearchManager(vanillaAdapter: new TestVanillaAdapter());
            activeSelectionResearch.ApplyResearchWork("ai.foundation.computation", 1m, 10);
            var activeSelections = new AIResearchDepartmentSelectionManager(departments, activeSelectionResearch);
            context.Assert(
                activeSelections.SelectProject(10, "ai.foundation.computation", 2).IsSuccess,
                "AIResearchSelection: department may select a globally active node");

            var retainedResearch = new AIResearchManager(vanillaAdapter: new TestVanillaAdapter());
            var retainedSelections = new AIResearchDepartmentSelectionManager(departments, retainedResearch);
            retainedSelections.SelectProject(10, "ai.foundation.computation", 2);
            retainedResearch.ApplyResearchWork("ai.foundation.computation", 80m, 10);
            for (int week = 1; week <= 4; week++)
                retainedResearch.OnDayPassed(week, 1, 2000);
            context.Assert(
                retainedResearch.GetNodeState("ai.foundation.computation").Status == ResearchNodeStatus.Completed &&
                retainedSelections.GetSelectedNodeId(10) == "ai.foundation.computation",
                "AIResearchSelection: selection remains attached and visibly completed after global completion");
            activeSelections.OnShutdown();
            retainedSelections.OnShutdown();

            JToken saved = selections.SaveData();
            selections.OnNewGame();
            selections.LoadData(saved);
            selections.OnSaveLoaded();
            context.Assert(
                selections.GetSelectedNodeId(10) == "ai.foundation.computation" &&
                selections.GetSelectedNodeId(20) == "ai.foundation.data-analysis",
                "AIResearchSelection: sidecar round-trip preserves each department choice");

            context.Assert(
                departments.BeginMove(10) && departments.CompleteMove(10, 11, 2) &&
                selections.GetSelectedNodeId(10) == null &&
                selections.GetSelectedNodeId(11) == null &&
                departments.IsAIDepartment(11),
                "AIResearchSelection: moved department gets a fresh room identity and no transferred selection");
            context.Assert(
                departments.RegisterCopiedDepartment(11, 12, 2) &&
                selections.GetSelectedNodeId(12) == null,
                "AIResearchSelection: copied department starts without a copied selection");

            selections.SelectProject(11, "ai.foundation.computation", 2);
            context.Assert(
                departments.BeginRedesign(11, new[]
                {
                    new DepartmentRoomSnapshot(11, 2),
                    new DepartmentRoomSnapshot(12, 2)
                }) &&
                departments.CompleteRedesign(11, 2, new[]
                {
                    new DepartmentRoomSnapshot(12, 2),
                    new DepartmentRoomSnapshot(13, 2)
                }) &&
                selections.GetSelectedNodeId(11) == null &&
                selections.GetSelectedNodeId(13) == null &&
                departments.IsAIDepartment(13),
                "AIResearchSelection: replacement room gets a fresh identity without inheriting the old selection");
            selections.SelectProject(13, "ai.foundation.data-analysis", 2);

            departments.RemoveDepartment(20);
            context.Assert(
                selections.GetSelectedNodeId(20) == null,
                "AIResearchSelection: demolition identity removal clears its selection");

            departments.ReconcileDepartments(new[]
            {
                new DepartmentRoomSnapshot(12, 2)
            });
            selections.OnSaveLoaded();
            context.Assert(
                selections.GetSelectedNodeId(13) == null &&
                !departments.IsAIDepartment(13),
                "AIResearchSelection: save-load reconciliation removes stale room selections");

            var conflicting = new AIResearchDepartmentManager();
            conflicting.LoadData(JObject.FromObject(new
            {
                Version = 1,
                Departments = new[]
                {
                    new AIResearchDepartmentRecord(30, 2, "AIResearch", 1),
                    new AIResearchDepartmentRecord(30, 2, "AIResearch", 1)
                }
            }));
            context.Assert(
                conflicting.ResolveIdentity(30, 2, out _, out _) == DepartmentIdentityResolution.Invalid &&
                !conflicting.IsAIDepartment(30) &&
                AIResearchUIRouter.Resolve(conflicting, 30, 2) == AIResearchUIRoute.BlockedInvalidIdentity,
                "AIResearchSelection: conflicting sidecar identities are quarantined rather than treated as valid or absent");
            var restoredConflict = new AIResearchDepartmentManager();
            restoredConflict.LoadData(conflicting.SaveData());
            context.Assert(
                restoredConflict.ResolveIdentity(30, 2, out _, out _) == DepartmentIdentityResolution.Invalid,
                "AIResearchSelection: quarantined identity conflict survives sidecar persistence");
            context.Assert(
                AIResearchUIRouter.Resolve(departments, 12, 2) == AIResearchUIRoute.CustomAIResearch &&
                AIResearchUIRouter.Resolve(departments, 99, 2) == AIResearchUIRoute.Vanilla &&
                AIResearchUIRouter.Resolve(departments, 20, 2) == AIResearchUIRoute.Vanilla,
                "AIResearchSelection: route valid AI identity to custom UI and preserve vanilla passthrough otherwise");

            selections.OnShutdown();
            conflicting.OnShutdown();
            restoredConflict.OnShutdown();
        }

        private sealed class TestVanillaAdapter : IVanillaResearchPrerequisiteAdapter
        {
            public VanillaUnlockStatus GetUnlockStatus(int vanillaUnlockId, out string reason)
            {
                reason = null;
                return VanillaUnlockStatus.Unlocked;
            }

            public bool TryGetCurrentDate(out ResearchDate currentDate)
            {
                currentDate = new ResearchDate(2000, 1);
                return true;
            }
        }
    }
}
