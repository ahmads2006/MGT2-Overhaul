using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using MGT2_OverhaulMod.Systems.AIResearch.Work;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIResearchWorkTests
    {
        public static void Run(TestRunner.TestContext context)
        {
            AIResearchDepartmentManager departments = CreateDepartmentManager();
            var events = new EventBus();
            var service = new AIResearchWorkService(() => departments, events);
            service.Initialize();
            service.SetPatchInstallationStatus(true, true, true, true);

            var contributions = new List<AIResearchWorkContribution>();
            int started = 0;
            int ended = 0;
            events.Subscribe<AIResearchWorkContribution>(contributions.Add);
            events.Subscribe<AIResearchWorkSessionStartedEvent>(_ => started++);
            events.Subscribe<AIResearchWorkSessionEndedEvent>(_ => ended++);

            context.Assert(
                AIResearchWorkService.ShouldBypassVanillaResearchTaskPrerequisites(true, true) &&
                !AIResearchWorkService.ShouldBypassVanillaResearchTaskPrerequisites(false, true) &&
                !AIResearchWorkService.ShouldBypassVanillaResearchTaskPrerequisites(true, false),
                "AI researcher work: valid assigned AI departments bypass only vanilla research task prerequisites");
            context.Assert(
                AIResearchWorkService.CanExecuteDirectAIWork(
                    AIResearchWorkFrameKind.AIResearch, true, true, true) &&
                !AIResearchWorkService.CanExecuteDirectAIWork(
                    AIResearchWorkFrameKind.AIResearch, false, true, true) &&
                !AIResearchWorkService.CanExecuteDirectAIWork(
                    AIResearchWorkFrameKind.AIResearch, true, false, true) &&
                !AIResearchWorkService.CanExecuteDirectAIWork(
                    AIResearchWorkFrameKind.AIResearch, true, true, false) &&
                !AIResearchWorkService.CanExecuteDirectAIWork(
                    AIResearchWorkFrameKind.Vanilla, true, true, true),
                "AI researcher work: direct execution requires AI identity, assignment, a workstation, and vanilla scheduler availability");
            context.Assert(
                Enumerable.Range(0, 8).All(AIResearchWorkService.IsValidProfession) &&
                !AIResearchWorkService.IsValidProfession(-1) &&
                !AIResearchWorkService.IsValidProfession(8),
                "AI researcher work: all eight game professions are eligible while out-of-range values are rejected");
            context.Assert(
                AIResearchWorkService.TryCalculateBaseResearchWork(35f, 10, 0.5f, out float researcherWork) &&
                AIResearchWorkService.TryCalculateBaseResearchWork(15f, 10, 0.5f, out float otherProfessionWork) &&
                researcherWork > otherProfessionWork &&
                AIResearchWorkService.TryCalculateBaseResearchWork(35f, 20, 0.5f, out float betterWorkstationWork) &&
                betterWorkstationWork > researcherWork &&
                !AIResearchWorkService.TryCalculateBaseResearchWork(float.NaN, 10, 0.5f, out _),
                "AI researcher work: productivity follows generated research skill and vanilla workstation-quality scaling");
            float equalSkillWork = 10f;
            float researcherWithMultiplier = AIResearchWorkService.ApplyProfessionProductivityFactor(
                equalSkillWork,
                AIResearchWorkService.ResearcherProfession,
                1.25f);
            context.Assert(
                Enumerable.Range(0, 7).All(profession =>
                    AIResearchWorkService.ApplyProfessionProductivityFactor(equalSkillWork, profession, 1.25f) ==
                    equalSkillWork) &&
                researcherWithMultiplier == equalSkillWork * 1.25f &&
                AIResearchWorkService.GetProfessionProductivityFactor(8, 1.25f) == 1f,
                "AI researcher work: configured Researcher advantage is deterministic under equivalent work conditions");

            using (AIResearchWorkService.WorkFrameToken eligible =
                service.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true))
            {
                context.Assert(eligible.Kind == AIResearchWorkFrameKind.AIResearch &&
                    service.ShouldRunWorkForschung(eligible) &&
                    service.ShouldSuppressVanillaTaskWork,
                    "AI researcher work: recognized by a valid profession and persistent department identity");
                context.Assert(service.TryPublishWorkContribution(1.25f) && service.TryPublishWorkContribution(0.75f),
                    "AI researcher work: each independent work contribution is routed without vanilla task work");
            }

            context.Assert(service.CurrentWorkFrameDepth == 0 &&
                contributions.Count == 2 &&
                contributions[0].EmployeeId == 101 &&
                contributions[0].DepartmentId == 10 &&
                Math.Abs(contributions[0].WorkAmount - 1.25f) < 0.0001f &&
                Math.Abs(contributions[1].WorkAmount - 0.75f) < 0.0001f,
                "AI researcher work: frame carries employee, department, and each exact work amount");
            context.Assert(started == 1 && service.HasSession(101, 10),
                "AI researcher work: start one transient session on first routed work");

            using (AIResearchWorkService.WorkCycleToken cycle =
                       service.BeginUpdateWorkCycle(111, 10, 2, 6, 10))
            using (AIResearchWorkService.WorkFrameToken direct =
                       service.EnterResearchWork(111, 10, 2, 6, true, () => true, 10))
            {
                int before = contributions.Count;
                context.Assert(
                    service.TryPublishDirectWorkContribution(2f, 111, 10) &&
                    service.TryPublishDirectWorkContribution(2f, 111, 10) &&
                    contributions.Count == before + 1,
                    "AI researcher work: a direct work cycle publishes at most one contribution without a vanilla task component");
                cycle.Dispose(true, 10);
            }

            using (AIResearchWorkService.WorkFrameToken nonResearcher =
                service.EnterResearchWork(102, 10, 2, 6, true))
            {
                context.Assert(nonResearcher.Kind == AIResearchWorkFrameKind.AIResearch &&
                    service.ShouldRunWorkForschung(nonResearcher),
                    "AI researcher work: assigned non-Researcher can use the AI-only work path");
            }

            using (AIResearchWorkService.WorkFrameToken ordinary =
                service.EnterResearchWork(103, 20, 2, 6, true))
            {
                context.Assert(ordinary.Kind == AIResearchWorkFrameKind.Vanilla &&
                    service.ShouldRunWorkForschung(ordinary) &&
                    !service.ShouldSuppressVanillaTaskWork &&
                    !service.TryPublishWorkContribution(3f),
                    "AI researcher work: ordinary Research Room retains vanilla work unchanged");
            }

            AIResearchWorkService.WorkFrameToken outer =
                service.EnterResearchWork(104, 10, 2, AIResearchWorkService.ResearcherProfession, true);
            AIResearchWorkService.WorkFrameToken nestedVanilla =
                service.EnterResearchWork(105, 20, 2, AIResearchWorkService.ResearcherProfession, true);
            context.Assert(!service.TryPublishWorkContribution(4f),
                "AI researcher work: nested vanilla context does not inherit outer AI context");
            outer.Dispose();
            context.Assert(service.CurrentWorkFrameDepth == 1 && !service.TryPublishWorkContribution(5f),
                "AI researcher work: disposing a non-top token removes only its exact frame");
            nestedVanilla.Dispose();
            context.Assert(service.CurrentWorkFrameDepth == 0,
                "AI researcher work: nested scopes leave no leaked context");

            using (service.EnterResearchWork(109, 10, 2, AIResearchWorkService.ResearcherProfession, true))
            using (service.EnterResearchWork(110, 10, 2, AIResearchWorkService.ResearcherProfession, true))
            {
                service.TryPublishWorkContribution(6f);
            }
            context.Assert(contributions[3].EmployeeId == 110 && contributions[3].DepartmentId == 10,
                "AI researcher work: nested AI context routes to the innermost employee frame");
            service.EndEmployeeSessionForEmployee(109);
            service.EndEmployeeSessionForEmployee(110);

            bool routedFromAnotherThread = true;
            using (service.EnterResearchWork(108, 10, 2, AIResearchWorkService.ResearcherProfession, true))
            {
                var thread = new Thread(() => routedFromAnotherThread = service.TryPublishWorkContribution(9f));
                thread.Start();
                thread.Join();
                context.Assert(!routedFromAnotherThread,
                    "AI researcher work: thread-local context cannot leak to another employee thread");
            }

            try
            {
                using (service.EnterResearchWork(106, 10, 2, AIResearchWorkService.ResearcherProfession, true))
                    throw new InvalidOperationException("simulated work failure");
            }
            catch (InvalidOperationException)
            {
            }
            context.Assert(service.CurrentWorkFrameDepth == 0,
                "AI researcher work: exception unwinding disposes the exact work frame");

            AIResearchWorkService.WorkCycleToken activeCycle =
                service.BeginUpdateWorkCycle(
                    101, 10, 2, AIResearchWorkService.ResearcherProfession, 10);
            activeCycle.Dispose(true, 10);
            context.Assert(service.HasSession(101, 10),
                "AI researcher work: active department work retains its transient employee session");

            service.BeginUpdateWorkCycle(101, 20, 2, AIResearchWorkService.ResearcherProfession, 20)
                .Dispose(true, 20);
            context.Assert(!service.HasSession(101, 10) && ended == 2,
                "AI researcher work: room reassignment ends the previous department session");

            using (service.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true))
                service.TryPublishWorkContribution(1f);
            service.BeginUpdateWorkCycle(
                    101, 10, 2, AIResearchWorkService.ResearcherProfession, 10)
                .Dispose(false, 10);
            context.Assert(!service.HasSession(101, 10) && ended == 3,
                "AI researcher work: unavailable or idle work cycle ends the session");

            using (service.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true))
                service.TryPublishWorkContribution(1f);
            int endedBeforeInvalidProfession = ended;
            service.BeginUpdateWorkCycle(101, 10, 2, 8, 10).Dispose(true, 10);
            context.Assert(!service.HasSession(101, 10) && ended == endedBeforeInvalidProfession + 1,
                "AI researcher work: unsupported profession ends the employee session");

            using (service.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true))
                service.TryPublishWorkContribution(1f);
            int endedBeforeDemolition = ended;
            service.EndDepartmentSessions(10);
            context.Assert(!service.HasSession(111, 10),
                "AI researcher work: department demolition clears the direct-work employee session");
            context.Assert(ended > endedBeforeDemolition,
                "AI researcher work: department demolition publishes session-ended events");

            service.SetPatchInstallationStatus(true, false, false, true);
            context.Assert(service.ShouldSkipUpdateWork(10, 2) &&
                !service.ShouldSkipUpdateWork(20, 2),
                "AI researcher work: missing WORK_Forschung hook fails closed only for identified AI departments");
            using (AIResearchWorkService.WorkFrameToken missingInnerHook =
                service.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true))
            {
                context.Assert(!service.ShouldRunWorkForschung(missingInnerHook),
                    "AI researcher work: missing task-work hook blocks the whole AI research method");
            }

            service.SetPatchInstallationStatus(false, false, false);
            context.Assert(service.ShouldSkipUpdateWork(10, 2) &&
                !service.ShouldSkipUpdateWork(20, 2),
                "AI researcher work: missing safety patches fail closed for AI identity but preserve ordinary rooms");
            var missingManager = new AIResearchWorkService(() => null);
            using (AIResearchWorkService.WorkFrameToken unknownResearchRoom =
                missingManager.EnterResearchWork(107, 30, 2, AIResearchWorkService.ResearcherProfession, true))
            using (AIResearchWorkService.WorkFrameToken otherRoom =
                missingManager.EnterResearchWork(107, 30, 3, AIResearchWorkService.ResearcherProfession, true))
            {
                context.Assert(unknownResearchRoom.Kind == AIResearchWorkFrameKind.Blocked &&
                    otherRoom.Kind == AIResearchWorkFrameKind.Vanilla,
                    "AI researcher work: missing identity manager fails closed only for type-2 rooms");
            }

            var invalidIdentity = new AIResearchDepartmentManager();
            invalidIdentity.LoadData(JObject.FromObject(new
            {
                Version = 1,
                Departments = new[]
                {
                    new AIResearchDepartmentRecord(30, 2, "AIResearch", 1),
                    new AIResearchDepartmentRecord(30, 2, "AIResearch", 1)
                }
            }));
            var invalidIdentityService = new AIResearchWorkService(() => invalidIdentity, new EventBus());
            using (AIResearchWorkService.WorkFrameToken conflictingResearchRoom =
                invalidIdentityService.EnterResearchWork(
                    130,
                    30,
                    2,
                    AIResearchWorkService.ResearcherProfession,
                    true))
            {
                context.Assert(
                    conflictingResearchRoom.Kind == AIResearchWorkFrameKind.Blocked &&
                    !invalidIdentityService.ShouldRunWorkForschung(conflictingResearchRoom),
                    "AI researcher work: quarantined identity conflicts remain fail-closed");
            }
            invalidIdentityService.OnShutdown();

            using (service.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true))
                service.TryPublishWorkContribution(1f);
            service.EndAllSessions();
            context.Assert(service.ActiveSessionCount == 0,
                "AI researcher work: menu return clears transient work sessions");
            using (service.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true))
                service.TryPublishWorkContribution(1f);
            service.OnNewGame();
            context.Assert(service.ActiveSessionCount == 0,
                "AI researcher work: new game clears transient work sessions");
            using (service.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true))
                service.TryPublishWorkContribution(1f);
            service.OnSaveLoaded();
            context.Assert(service.ActiveSessionCount == 0,
                "AI researcher work: save load clears transient work sessions after department reconciliation");
            using (service.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true))
                service.TryPublishWorkContribution(1f);
            service.OnShutdown();
            context.Assert(service.ActiveSessionCount == 0,
                "AI researcher work: shutdown clears transient work sessions");
        }

        private static AIResearchDepartmentManager CreateDepartmentManager()
        {
            var manager = new AIResearchDepartmentManager();
            manager.BeginAIDepartmentSelection();
            manager.ObserveVanillaRoomSelection(2, 2);
            manager.BeginConstruction(2, -1, new[] { new DepartmentRoomSnapshot(20, 2) });
            manager.CompleteConstruction(2, new[]
            {
                new DepartmentRoomSnapshot(20, 2),
                new DepartmentRoomSnapshot(10, 2)
            });
            return manager;
        }
    }
}
