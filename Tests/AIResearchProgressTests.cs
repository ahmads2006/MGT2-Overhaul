using System;
using System.Globalization;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using MGT2_OverhaulMod.Systems.AIResearch.Events;
using MGT2_OverhaulMod.Systems.AIResearch.Models;
using MGT2_OverhaulMod.Systems.AIResearch.Work;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIResearchProgressTests
    {
        public static void Run(TestRunner.TestContext context)
        {
            WorkAmountConversion(context);
            ContributionPipeline(context);
            ProcessorUnavailable(context);
            ProgressCapsAndEvents(context);
        }

        private static void WorkAmountConversion(TestRunner.TestContext context)
        {
            context.Assert(
                AIResearchProgressProcessor.TryConvertWorkAmount(1.25f, out decimal converted) &&
                converted == decimal.Parse("1.25", CultureInfo.InvariantCulture),
                "AIResearchProgress: finite float work converts deterministically through invariant decimal text");
            context.Assert(
                !AIResearchProgressProcessor.TryConvertWorkAmount(0f, out _) &&
                !AIResearchProgressProcessor.TryConvertWorkAmount(float.NaN, out _) &&
                !AIResearchProgressProcessor.TryConvertWorkAmount(float.PositiveInfinity, out _),
                "AIResearchProgress: reject zero, NaN, and infinite work amounts");
        }

        private static void ContributionPipeline(TestRunner.TestContext context)
        {
            AIResearchDepartmentManager departments = CreateDepartments();
            var events = new EventBus();
            var research = new AIResearchManager(vanillaAdapter: new TestVanillaAdapter(), events: events);
            var selections = new AIResearchDepartmentSelectionManager(departments, research);
            AIResearchWorkContribution changedSelectionContribution = null;
            events.Subscribe<AIResearchWorkContribution>(contribution =>
            {
                if (contribution.DepartmentId != 30)
                    return;

                changedSelectionContribution = contribution;
                selections.SelectProject(30, "ai.foundation.data-analysis", 2);
            });
            AIResearchProgressProcessor processor = null;
            var work = new AIResearchWorkService(
                () => departments,
                events,
                () => processor,
                () => selections);
            processor = new AIResearchProgressProcessor(
                departments,
                selections,
                research,
                events,
                work.ContributionEpoch);

            research.Initialize();
            processor.Initialize();
            work.Initialize();
            work.SetPatchInstallationStatus(true, true, true, true);

            context.Assert(processor.IsAvailable && work.IsContributionProcessorAvailable,
                "AIResearchProgress: processor subscription is available before routing work");
            context.Assert(
                selections.SelectProject(10, "ai.foundation.computation", 2).IsSuccess &&
                selections.SelectProject(20, "ai.foundation.data-analysis", 2).IsSuccess &&
                selections.SelectProject(30, "ai.foundation.computation", 2).IsSuccess,
                "AIResearchProgress: departments retain independent project selections");

            using (work.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true, () => true))
            {
                context.Assert(work.TryPublishWorkContribution(20f) && work.TryPublishWorkContribution(10f),
                    "AIResearchProgress: distinct task-work calls in one employee cycle are separately handled");
            }

            using (work.EnterResearchWork(202, 20, 2, AIResearchWorkService.ResearcherProfession, true, () => true))
                work.TryPublishWorkContribution(7f);

            context.Assert(
                research.GetNodeState("ai.foundation.computation").WorkCompleted == 30m &&
                research.GetNodeState("ai.foundation.data-analysis").WorkCompleted == 7m &&
                processor.AcceptedCount == 3,
                "AIResearchProgress: separate nodes receive each exact contribution amount concurrently");

            for (int profession = 0; profession <= 7; profession++)
            {
                using (work.EnterResearchWork(
                    300 + profession,
                    10,
                    2,
                    profession,
                    true,
                    () => true))
                {
                    work.TryPublishWorkContribution(1f);
                }
            }
            context.Assert(
                research.GetNodeState("ai.foundation.computation").WorkCompleted == 38m &&
                processor.AcceptedCount == 11,
                "AIResearchProgress: every game profession contributes to the department's selected node");

            int acceptedSkillSideEffects = 0;
            using (work.EnterResearchWork(404, 30, 2, 6, true, () => true))
                work.TryPublishWorkContribution(4f, () => acceptedSkillSideEffects++);
            context.Assert(
                changedSelectionContribution?.ResearchNodeId == "ai.foundation.computation" &&
                changedSelectionContribution.ProcessingStatus == AIResearchContributionStatus.Applied &&
                selections.GetSelectedNodeId(30) == "ai.foundation.data-analysis" &&
                research.GetNodeState("ai.foundation.computation").WorkCompleted == 42m &&
                research.GetNodeState("ai.foundation.data-analysis").WorkCompleted == 7m,
                "AIResearchProgress: a selection change before processing never redirects the published node");
            context.Assert(acceptedSkillSideEffects == 1,
                "AIResearchProgress: accepted contribution applies its deferred employee side effect once");

            context.Assert(selections.SelectProject(20, "ai.foundation.computation", 2).IsSuccess,
                "AIResearchProgress: another department may select a globally active node");
            using (work.EnterResearchWork(202, 20, 2, AIResearchWorkService.ResearcherProfession, true, () => true))
                work.TryPublishWorkContribution(15f);
            context.Assert(
                research.GetNodeState("ai.foundation.computation").WorkCompleted == 57m &&
                research.GetNodeState("ai.foundation.data-analysis").WorkCompleted == 7m,
                "AIResearchProgress: departments selecting the same node pool global progress");

            var duplicate = new AIResearchWorkContribution(
                work.ContributionEpoch,
                1,
                101,
                10,
                20f,
                AIResearchWorkService.ResearcherProfession,
                2,
                true,
                () => true,
                "ai.foundation.computation",
                () => acceptedSkillSideEffects++);
            events.Publish(duplicate);
            context.Assert(
                duplicate.ProcessingStatus == AIResearchContributionStatus.Duplicate &&
                research.GetNodeState("ai.foundation.computation").WorkCompleted == 57m &&
                processor.DuplicateCount == 1 &&
                acceptedSkillSideEffects == 1,
                "AIResearchProgress: replayed contribution ID never changes progress twice");

            bool stillEligible = false;
            using (work.EnterResearchWork(
                       101,
                       10,
                       2,
                       AIResearchWorkService.ResearcherProfession,
                       true,
                       () => stillEligible))
                work.TryPublishWorkContribution(100f, () => acceptedSkillSideEffects++);
            context.Assert(
                processor.RejectedCount == 1 &&
                research.GetNodeState("ai.foundation.computation").WorkCompleted == 57m &&
                acceptedSkillSideEffects == 1,
                "AIResearchProgress: stale researcher assignment is revalidated and rejected");

            var unknownNode = new AIResearchWorkContribution(
                work.ContributionEpoch,
                5000,
                405,
                10,
                5f,
                AIResearchWorkService.ResearcherProfession,
                2,
                true,
                () => true,
                "ai.unknown.node",
                () => acceptedSkillSideEffects++);
            events.Publish(unknownNode);
            var unavailableNode = new AIResearchWorkContribution(
                work.ContributionEpoch,
                5001,
                406,
                10,
                5f,
                AIResearchWorkService.ResearcherProfession,
                2,
                true,
                () => true,
                "ai.learning.statistical-models",
                () => acceptedSkillSideEffects++);
            events.Publish(unavailableNode);
            context.Assert(
                unknownNode.ProcessingStatus == AIResearchContributionStatus.Rejected &&
                unavailableNode.ProcessingStatus == AIResearchContributionStatus.Rejected &&
                research.GetNodeState("ai.foundation.computation").WorkCompleted == 57m &&
                research.GetNodeState("ai.learning.statistical-models").WorkCompleted == 0m &&
                acceptedSkillSideEffects == 1,
                "AIResearchProgress: unknown or prerequisite-locked published nodes are rejected without redirect or employee side effect");

            using (work.EnterResearchWork(101, 10, 2, AIResearchWorkService.ResearcherProfession, true, () => true))
            {
                for (int i = 0; i < 4100; i++)
                    work.TryPublishWorkContribution(0.0001f);
            }
            decimal boundedProgress = research.GetNodeState("ai.foundation.computation").WorkCompleted;
            var oldReplay = new AIResearchWorkContribution(
                work.ContributionEpoch,
                1,
                101,
                10,
                20f,
                AIResearchWorkService.ResearcherProfession,
                2,
                true,
                () => true,
                "ai.foundation.computation",
                () => acceptedSkillSideEffects++);
            events.Publish(oldReplay);
            context.Assert(
                processor.TrackedContributionCount <= 4096 &&
                oldReplay.ProcessingStatus == AIResearchContributionStatus.Rejected &&
                research.GetNodeState("ai.foundation.computation").WorkCompleted == boundedProgress &&
                acceptedSkillSideEffects == 1,
                "AIResearchProgress: bounded replay window rejects an evicted ID without reapplying it");

            work.OnShutdown();
            processor.OnShutdown();
            selections.OnShutdown();
        }

        private static void ProcessorUnavailable(TestRunner.TestContext context)
        {
            AIResearchDepartmentManager departments = CreateDepartments();
            var events = new EventBus();
            int emitted = 0;
            events.Subscribe<AIResearchWorkContribution>(_ => emitted++);
            var work = new AIResearchWorkService(() => departments, events, () => null);
            work.Initialize();
            work.SetPatchInstallationStatus(true, true, true, true);
            using (AIResearchWorkService.WorkFrameToken frame = work.EnterResearchWork(
                       303, 10, 2, AIResearchWorkService.ResearcherProfession, true, () => true))
            {
                context.Assert(!work.ShouldRunWorkForschung(frame),
                    "AIResearchProgress: unavailable processor blocks AI WORK_Forschung");
                int skillSideEffects = 0;
                context.Assert(work.TryPublishWorkContribution(5f, () => skillSideEffects++),
                    "AIResearchProgress: lower-level AI work remains suppressed if reached without a processor");
                work.TryPublishWorkContribution(0f, () => skillSideEffects++);
                context.Assert(skillSideEffects == 0,
                    "AIResearchProgress: unavailable processor and invalid work do not apply employee side effects");
            }

            context.Assert(
                !work.IsContributionProcessorAvailable &&
                work.UnavailableContributionCount == 2 &&
                emitted == 0,
                "AIResearchProgress: unavailable processor is observable and no contribution is falsely reported");
            work.OnShutdown();
        }

        private static void ProgressCapsAndEvents(TestRunner.TestContext context)
        {
            var events = new EventBus();
            int started = 0;
            int progress = 0;
            int completed = 0;
            int availabilityChanges = 0;
            events.Subscribe<AIResearchStartedEvent>(_ => started++);
            events.Subscribe<AIResearchProgressChangedEvent>(_ => progress++);
            events.Subscribe<AIResearchCompletedEvent>(_ => completed++);
            events.Subscribe<AIResearchAvailabilityChangedEvent>(_ => availabilityChanges++);

            var research = new AIResearchManager(vanillaAdapter: new TestVanillaAdapter(), events: events);
            context.Assert(research.ApplyResearchWork("ai.foundation.computation", 1000m, 10).IsSuccess &&
                research.GetNodeState("ai.foundation.computation").WorkCompleted == 80m &&
                research.GetNodeState("ai.foundation.computation").Status == ResearchNodeStatus.Active,
                "AIResearchProgress: progress is clamped to work cost and waits for minimum duration");
            context.Assert(research.ApplyResearchWork("ai.foundation.computation", 1m, 20).Status ==
                    AIResearchOperationStatus.NodeNotAvailable,
                "AIResearchProgress: work beyond the cap is rejected rather than transferred");
            context.Assert(started == 1 && progress == 1 && completed == 0,
                "AIResearchProgress: one start and one committed progress event, no premature completion");

            for (int week = 1; week <= 4; week++)
            {
                research.OnDayPassed(week, 1, 1980);
                research.OnDayPassed(week, 1, 1980);
            }

            context.Assert(
                research.GetNodeState("ai.foundation.computation").Status == ResearchNodeStatus.Completed &&
                completed == 1 &&
                availabilityChanges > 0,
                "AIResearchProgress: weekly idempotency, exact-once completion, and prerequisite availability updates");
            research.OnDayPassed(5, 1, 1980);
            context.Assert(completed == 1,
                "AIResearchProgress: completed node is not completed or published again");
        }

        private static AIResearchDepartmentManager CreateDepartments()
        {
            var manager = new AIResearchDepartmentManager();
            manager.LoadData(JObject.FromObject(new
            {
                Version = 1,
                Departments = new[]
                {
                    new AIResearchDepartmentRecord(10, 2, "AIResearch", 1),
                    new AIResearchDepartmentRecord(20, 2, "AIResearch", 1),
                    new AIResearchDepartmentRecord(30, 2, "AIResearch", 1)
                }
            }));
            return manager;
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
                currentDate = new ResearchDate(1980, 1);
                return true;
            }
        }
    }
}
