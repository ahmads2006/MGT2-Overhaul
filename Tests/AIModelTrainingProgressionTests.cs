using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIModelTrainingProgressionTests
    {
        private static readonly Guid CampaignId =
            Guid.Parse("df88a0f4-175f-4efb-9a9e-e35d2c89084f");

        public static void Run(TestRunner.TestContext context)
        {
            RunCapacityAndAllocation(context);
            RunProgressAndConsumption(context);
            RunAtomicFailureAndContext(context);
            RunWeeklyPublicationOverflowIsAtomic(context);
            RunContributionOwnership(context);
            RunEvidenceReceiptsAndAllocationContracts(context);
            RunManagerOwnedWorkBudget(context);
            RunPersistence(context);
            RunEvaluationAndRelease(context);
        }

        private static void RunCapacityAndAllocation(TestRunner.TestContext context)
        {
            var capacity = new AIModelComputeCapacityService();
            Fixture invalidCapacity = CreateFixture(baseCapacity: 0.5m);
            AIModelTrainingWeekResult insufficient = Tick(invalidCapacity, 1);
            context.Assert(insufficient.Status == AIModelTrainingWeekStatus.Processed &&
                    insufficient.ConsumedCompute == 0m &&
                    insufficient.Projects.Single().AllocatedCompute == 0m &&
                    insufficient.Projects.Single().CompletedTrainingWeeks == 0,
                "AIModelTrainingCompute: insufficient capacity skips a project without partial allocation");

            Fixture multiple = CreateFixture();
            AddProject(multiple, "model-z", "project-z", 102);
            AIModelManager.AIModelManagerState state = multiple.Models.CaptureState();
            multiple.Models.PublishState(new AIModelManager.AIModelManagerState(
                state.Models,
                state.Projects.Reverse(),
                state.Assignments,
                state.ModelSequence,
                state.ProjectSequence,
                state.TrainingContributions,
                state.BaseComputeCapacity));
            AIModelTrainingWeekResult ordered = Tick(multiple, 1);
            context.Assert(ordered.Status == AIModelTrainingWeekStatus.Processed &&
                    ordered.Projects.Count == 2 &&
                    ordered.Projects[0].ProjectId == "project-training" &&
                    ordered.Projects[0].AllocatedCompute == 1m &&
                    ordered.Projects[1].ProjectId == "project-z" &&
                    ordered.Projects[1].AllocatedCompute == 0m &&
                    ordered.ConsumedCompute == 1m,
                "AIModelTrainingCompute: stable project-ID order makes shared capacity allocation deterministic");

            var bonusCapacity = new AIModelComputeCapacityService(
                new[] { new FixedCapacityModifier("compute-bonus", 1m) });
            context.Assert(bonusCapacity.TryCalculateCapacity(
                    1m,
                    PlayerCompanyContextResult.AvailableFor(CampaignId, 421),
                    out decimal expanded,
                    out _) &&
                    expanded == 2m,
                "AIModelTrainingCompute: registered capacity modifiers extend company capacity");

            context.Assert(!new AIModelComputeCapacityService().TryCalculateCapacity(
                    -1m,
                    PlayerCompanyContextResult.AvailableFor(CampaignId, 421),
                    out _,
                    out _),
                "AIModelTrainingCompute: reject invalid base capacity");
            context.Assert(!capacity.TryCalculateCapacity(
                    1m,
                    PlayerCompanyContextResult.Unavailable(PlayerCompanyContextStatus.CompanyUnavailable),
                    out _,
                    out _),
                "AIModelTrainingCompute: reject allocation without verified company context");

            Fixture configurable = CreateFixture();
            context.Assert(configurable.Models.TrySetBaseComputeCapacity(3m, out _) &&
                    configurable.Models.BaseComputeCapacity == 3m &&
                    !configurable.Models.TrySetBaseComputeCapacity(0m, out _),
                "AIModelTrainingCompute: base capacity can be changed only to a positive company value");
        }

        private static void RunProgressAndConsumption(TestRunner.TestContext context)
        {
            Fixture standard = CreateFixture();
            AIModelTrainingContribution accepted = AddContribution(standard, 101, 80m);
            AIModelTrainingWeekResult firstWeek = Tick(standard, 1);
            AIModelTrainingWeekResult duplicateWeek = Tick(standard, 1);
            standard.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject completed, out _);
            context.Assert(firstWeek.Status == AIModelTrainingWeekStatus.Processed &&
                    firstWeek.WorkProcessed == 1m &&
                    completed.TrainingWorkCompleted == 1m &&
                    completed.CompletedTrainingWeeks == 1 &&
                    completed.State == AIModelTrainingProjectState.TrainingCompleted &&
                    completed.Evaluation == null &&
                    duplicateWeek.Status == AIModelTrainingWeekStatus.AlreadyProcessed &&
                    standard.Models.GetConsumedContributionWork(accepted.ContributionId) == 1m &&
                    standard.Models.GetTrainingContributions().Single().ContributionValue == 80m &&
                    standard.Models.TryGetOwnedModel("model-training", out AIModel model, out _) &&
                    model.CurrentVersionNumber == 0,
                "AIModelTrainingProgression: cap work, complete after minimum duration, preserve contribution, and do not release");

            Fixture partial = CreateFixture("ai-model.progress-test", CreateProgressCatalog());
            AIModelTrainingContribution first = AddContribution(partial, 201, 80m);
            AIModelTrainingWeekResult weekOne = Tick(partial, 1);
            partial.Clock.Date = new AIModelGameDate(3, 5, 2);
            AIModelTrainingContribution second = AddContribution(partial, 201, 80m);
            var laterWeekFailure = new AIModelTrainingProgressionProcessor(
                partial.Models,
                new AIModelComputeCapacityService(
                    new[] { new ThrowingCapacityModifier() }));
            laterWeekFailure.Initialize();
            laterWeekFailure.OnDayPassed(2, 5, 3);
            partial.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject priorWeek, out _);
            context.Assert(laterWeekFailure.LastResult.Status == AIModelTrainingWeekStatus.Failed &&
                    priorWeek.TrainingWorkCompleted == 80m &&
                    partial.Models.GetConsumedContributionWork(first.ContributionId) == 80m &&
                    partial.Models.GetConsumedContributionWork(second.ContributionId) == 0m &&
                    partial.Models.LastProcessedTrainingWeek.Value.Date.Week == 1,
                "AIModelTrainingProgression: a later failed week preserves prior successful progress and consumption");
            AIModelTrainingWeekResult weekTwo = Tick(partial, 2);
            partial.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject partialProject, out _);
            context.Assert(weekOne.WorkProcessed == 80m &&
                    weekTwo.WorkProcessed == 20m &&
                    partialProject.TrainingWorkCompleted == 100m &&
                    partialProject.CompletedTrainingWeeks == 2 &&
                    partialProject.State == AIModelTrainingProjectState.TrainingCompleted &&
                    partial.Models.GetConsumedContributionWork(first.ContributionId) == 80m &&
                    partial.Models.GetConsumedContributionWork(second.ContributionId) == 20m &&
                    partial.Models.GetTrainingContributions().Count == 2 &&
                    partial.Models.GetTrainingContributions()[1].ContributionValue == 80m,
                "AIModelTrainingProgression: partially consume work only up to the requirement over multiple weeks");

            AIModelTrainingWeekResult afterCompletion = Tick(partial, 3);
            partial.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject stillCompleted, out _);
            context.Assert(afterCompletion.Projects.Count == 0 &&
                    stillCompleted.TrainingWorkCompleted == 100m &&
                    stillCompleted.State == AIModelTrainingProjectState.TrainingCompleted,
                "AIModelTrainingProgression: completed project receives no further progress");

            Fixture cancelled = CreateFixture();
            cancelled.Models.TryCancelProject("project-training", out _);
            AIModelTrainingWeekResult cancelledResult = Tick(cancelled, 1);
            cancelled.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject cancelledProject, out _);
            context.Assert(cancelledResult.Projects.Count == 0 &&
                    cancelledProject.State == AIModelTrainingProjectState.Cancelled &&
                    cancelledProject.TrainingWorkCompleted == 0m,
                "AIModelTrainingProgression: cancelled project does not progress");
        }

        private static void RunAtomicFailureAndContext(TestRunner.TestContext context)
        {
            Fixture failed = CreateFixture();
            AIModelTrainingContribution contribution = AddContribution(failed, 301, 80m);
            var throwingCapacity = new AIModelTrainingProgressionProcessor(
                failed.Models,
                new AIModelComputeCapacityService(
                    new[] { new ThrowingCapacityModifier() }));
            throwingCapacity.Initialize();
            throwingCapacity.OnDayPassed(1, 5, 3);
            failed.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject unchanged, out _);
            context.Assert(throwingCapacity.LastResult.Status == AIModelTrainingWeekStatus.Failed &&
                    unchanged.TrainingWorkCompleted == 0m &&
                    failed.Models.GetConsumedContributionWork(contribution.ContributionId) == 0m &&
                    !failed.Models.LastProcessedTrainingWeek.HasValue,
                "AIModelTrainingProgression: failed capacity calculation commits neither progress nor idempotency marker");

            AIModelTrainingWeekResult retried = Tick(failed, 1);
            context.Assert(retried.Status == AIModelTrainingWeekStatus.Processed &&
                    retried.WorkProcessed == 1m &&
                    failed.Models.GetConsumedContributionWork(contribution.ContributionId) == 1m,
                "AIModelTrainingProgression: retry after an uncommitted failure processes the same week safely");

            Fixture unavailable = CreateFixture();
            unavailable.Context.Current = PlayerCompanyContextResult.Unavailable(
                PlayerCompanyContextStatus.CompanyUnavailable);
            AIModelTrainingWeekResult noContext = Tick(unavailable, 1);
            context.Assert(noContext.Status == AIModelTrainingWeekStatus.ContextUnavailable &&
                    !unavailable.Models.LastProcessedTrainingWeek.HasValue,
                "AIModelTrainingProgression: unavailable player-company context is a non-mutating rejection");

            Fixture staging = CreateFixture();
            AIModelTrainingContribution stagedContribution = AddContribution(staging, 351, 80m);
            AddProject(staging, "model-z", "project-z", 102);
            AIModelManager.AIModelManagerState before = staging.Models.CaptureState();
            AIModelTrainingProject invalidSecondProject = AIModelTrainingProject.Restore(
                "project-z",
                "model-z",
                CampaignId.ToString("D"),
                "421",
                AIModelTrainingProjectKind.InitialDevelopment,
                null,
                AIModelTrainingProjectState.Training,
                null,
                2m,
                0);
            AIModelTrainingProject[] invalidProjects = before.Projects
                .Select(project => project.ProjectId == "project-z"
                    ? invalidSecondProject
                    : project)
                .ToArray();
            staging.Models.PublishState(new AIModelManager.AIModelManagerState(
                before.Models,
                invalidProjects,
                before.Assignments,
                before.ModelSequence,
                before.ProjectSequence,
                before.TrainingContributions,
                before.BaseComputeCapacity));
            AIModelTrainingWeekResult stagedFailure = Tick(staging, 1);
            staging.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject notPartiallyUpdated, out _);
            context.Assert(stagedFailure.Status == AIModelTrainingWeekStatus.Failed &&
                    notPartiallyUpdated.TrainingWorkCompleted == 0m &&
                    staging.Models.GetConsumedContributionWork(stagedContribution.ContributionId) == 0m &&
                    !staging.Models.LastProcessedTrainingWeek.HasValue,
                "AIModelTrainingProgression: a later project failure rolls back earlier staged progress and consumption");

            AIModelTrainingProject validSecondProject = AIModelTrainingProject.Restore(
                "project-z",
                "model-z",
                CampaignId.ToString("D"),
                "421",
                AIModelTrainingProjectKind.InitialDevelopment,
                null,
                AIModelTrainingProjectState.Training,
                null);
            staging.Models.PublishState(new AIModelManager.AIModelManagerState(
                before.Models,
                before.Projects.Select(project => project.ProjectId == "project-z"
                    ? validSecondProject
                    : project),
                before.Assignments,
                before.ModelSequence,
                before.ProjectSequence,
                before.TrainingContributions,
                before.BaseComputeCapacity));
            AIModelTrainingWeekResult stagedRetry = Tick(staging, 1);
            context.Assert(stagedRetry.Status == AIModelTrainingWeekStatus.Processed &&
                    stagedRetry.WorkProcessed == 1m &&
                    staging.Models.GetConsumedContributionWork(stagedContribution.ContributionId) == 1m,
                "AIModelTrainingProgression: staged transaction retries cleanly after correcting invalid state");
        }

        private static void RunWeeklyPublicationOverflowIsAtomic(
            TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            AIModelTrainingContribution contribution = AddContribution(
                fixture,
                361,
                80m);
            AIModelTaskAssignment activeTask =
                fixture.Models.Assignments.GetActiveTask_NoLock(101);
            var maxRevisionTask = new AIModelTaskAssignment(
                activeTask.Identity,
                activeTask.State,
                activeTask.Reason,
                activeTask.DepartmentId,
                long.MaxValue);
            fixture.Models.Assignments.RestoreTasks(
                fixture.Models.Assignments.CaptureTasks()
                    .Select(task => task.Identity.TaskId == activeTask.Identity.TaskId
                        ? maxRevisionTask
                        : task)
                    .ToArray());

            fixture.Models.TryGetOwnedProject(
                "project-training",
                out AIModelTrainingProject beforeProject,
                out _);
            fixture.Models.Assignments.TryGetTask(
                activeTask.Identity.TaskId,
                out AIModelTaskAssignment beforeTask);
            Dictionary<int, string> beforeAssignments =
                fixture.Models.Assignments.CaptureAssignments();
            decimal beforeConsumption = fixture.Models.GetConsumedContributionWork(
                contribution.ContributionId);
            AIModelTrainingWeekIdentity? beforeWeek =
                fixture.Models.LastProcessedTrainingWeek;

            AIModelTrainingWeekResult failed = Tick(fixture, 1);

            fixture.Models.TryGetOwnedProject(
                "project-training",
                out AIModelTrainingProject afterFailureProject,
                out _);
            fixture.Models.Assignments.TryGetTask(
                activeTask.Identity.TaskId,
                out AIModelTaskAssignment afterFailureTask);
            Dictionary<int, string> afterFailureAssignments =
                fixture.Models.Assignments.CaptureAssignments();
            context.Assert(failed.Status == AIModelTrainingWeekStatus.Failed &&
                    afterFailureProject.TrainingWorkCompleted ==
                        beforeProject.TrainingWorkCompleted &&
                    afterFailureProject.CompletedTrainingWeeks ==
                        beforeProject.CompletedTrainingWeeks &&
                    afterFailureProject.State == beforeProject.State &&
                    fixture.Models.GetConsumedContributionWork(
                        contribution.ContributionId) == beforeConsumption &&
                    afterFailureTask.State == beforeTask.State &&
                    afterFailureTask.Revision == beforeTask.Revision &&
                    afterFailureTask.DepartmentId == beforeTask.DepartmentId &&
                    beforeAssignments.Count == 1 &&
                    afterFailureAssignments.Count == beforeAssignments.Count &&
                    afterFailureAssignments.TryGetValue(101, out string afterFailureProjectId) &&
                    beforeAssignments.TryGetValue(101, out string beforeProjectId) &&
                    afterFailureProjectId == beforeProjectId &&
                    fixture.Models.LastProcessedTrainingWeek == beforeWeek &&
                    afterFailureTask.Revision == long.MaxValue,
                "AIModelTrainingProgression: task revision overflow publishes no weekly state");

            var correctedTask = new AIModelTaskAssignment(
                beforeTask.Identity,
                AIModelTaskLifecycleState.Active,
                AIModelTaskLifecycleReason.None,
                beforeTask.DepartmentId,
                1);
            fixture.Models.Assignments.RestoreTasks(
                fixture.Models.Assignments.CaptureTasks()
                    .Select(task => task.Identity.TaskId == correctedTask.Identity.TaskId
                        ? correctedTask
                        : task)
                    .ToArray());

            AIModelTrainingWeekResult retry = Tick(fixture, 1);
            AIModelTrainingWeekIdentity expectedWeek = new AIModelTrainingWeekIdentity(
                CampaignId.ToString("D"),
                "421",
                new AIModelGameDate(3, 5, 1));
            fixture.Models.TryGetOwnedProject(
                "project-training",
                out AIModelTrainingProject completedProject,
                out _);
            fixture.Models.Assignments.TryGetTask(
                correctedTask.Identity.TaskId,
                out AIModelTaskAssignment completedTask);
            AIModelTrainingWeekResult duplicate = Tick(fixture, 1);
            fixture.Models.TryGetOwnedProject(
                "project-training",
                out AIModelTrainingProject afterDuplicateProject,
                out _);

            context.Assert(retry.Status == AIModelTrainingWeekStatus.Processed &&
                    retry.WorkProcessed == 1m &&
                    completedProject.TrainingWorkCompleted == 1m &&
                    completedProject.State == AIModelTrainingProjectState.TrainingCompleted &&
                    fixture.Models.GetConsumedContributionWork(
                        contribution.ContributionId) == 1m &&
                    completedTask.State == AIModelTaskLifecycleState.Completed &&
                    completedTask.Revision == 3 &&
                    !completedTask.DepartmentId.HasValue &&
                    fixture.Models.Assignments.CaptureAssignments().Count == 0 &&
                    fixture.Models.LastProcessedTrainingWeek.HasValue &&
                    fixture.Models.LastProcessedTrainingWeek.Value == expectedWeek &&
                    duplicate.Status == AIModelTrainingWeekStatus.AlreadyProcessed &&
                    afterDuplicateProject.TrainingWorkCompleted ==
                        completedProject.TrainingWorkCompleted &&
                    afterDuplicateProject.CompletedTrainingWeeks ==
                        completedProject.CompletedTrainingWeeks &&
                    afterDuplicateProject.State == completedProject.State &&
                    fixture.Models.GetConsumedContributionWork(
                        contribution.ContributionId) == 1m &&
                    fixture.Models.LastProcessedTrainingWeek.Value == expectedWeek,
                "AIModelTrainingProgression: corrected task retries the same week once and rejects replay");
        }

        private static void RunContributionOwnership(TestRunner.TestContext context)
        {
            Fixture wrongProject = CreateFixture();
            AIModelTrainingContribution source = AddContribution(wrongProject, 371, 80m);
            AIModelTrainingContribution redirected = CopyContribution(
                source,
                projectId: "another-project");
            AIModelManager.AIModelManagerState before = wrongProject.Models.CaptureState();
            wrongProject.Models.PublishState(new AIModelManager.AIModelManagerState(
                before.Models,
                before.Projects,
                before.Assignments,
                before.ModelSequence,
                before.ProjectSequence,
                new[] { redirected },
                before.BaseComputeCapacity));
            AIModelTrainingWeekResult ignoredWrongProject = Tick(wrongProject, 1);
            context.Assert(ignoredWrongProject.Status == AIModelTrainingWeekStatus.Processed &&
                    ignoredWrongProject.WorkProcessed == 0m &&
                    wrongProject.Models.GetConsumedContributionWork(redirected.ContributionId) == 0m,
                "AIModelTrainingProgression: contribution for another project is never consumed");

            Fixture wrongCampaign = CreateFixture();
            AIModelTrainingContribution campaignSource = AddContribution(wrongCampaign, 372, 80m);
            AIModelTrainingContribution foreignCampaign = CopyContribution(
                campaignSource,
                campaignId: Guid.NewGuid().ToString("D"));
            InjectContributions(wrongCampaign, new[] { foreignCampaign });
            AIModelTrainingWeekResult campaignRejected = Tick(wrongCampaign, 1);
            wrongCampaign.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject campaignProject, out _);
            context.Assert(campaignRejected.Status == AIModelTrainingWeekStatus.Failed &&
                    campaignProject.TrainingWorkCompleted == 0m &&
                    wrongCampaign.Models.GetConsumedContributionWork(foreignCampaign.ContributionId) == 0m &&
                    !wrongCampaign.Models.LastProcessedTrainingWeek.HasValue,
                "AIModelTrainingProgression: foreign campaign contribution fails the whole weekly transaction");

            Fixture wrongCompany = CreateFixture();
            AIModelTrainingContribution companySource = AddContribution(wrongCompany, 373, 80m);
            AIModelTrainingContribution foreignCompany = CopyContribution(
                companySource,
                ownerCompanyId: "422");
            InjectContributions(wrongCompany, new[] { foreignCompany });
            AIModelTrainingWeekResult companyRejected = Tick(wrongCompany, 1);
            wrongCompany.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject companyProject, out _);
            context.Assert(companyRejected.Status == AIModelTrainingWeekStatus.Failed &&
                    companyProject.TrainingWorkCompleted == 0m &&
                    wrongCompany.Models.GetConsumedContributionWork(foreignCompany.ContributionId) == 0m &&
                    !wrongCompany.Models.LastProcessedTrainingWeek.HasValue,
                "AIModelTrainingProgression: foreign company contribution fails the whole weekly transaction");
        }

        private static void RunEvidenceReceiptsAndAllocationContracts(
            TestRunner.TestContext context)
        {
            Fixture evidenceFixture = CreateFixture();
            AIModelTrainingContribution accepted = AddContribution(
                evidenceFixture,
                371,
                80m);
            context.Assert(!evidenceFixture.Models.TryCreateTrainingEvidenceReceipt(
                    accepted.ContributionId,
                    out _,
                    out _),
                "AIModelWorkEvidence: accepted but unconsumed contribution cannot issue a receipt");

            Tick(evidenceFixture, 1);
            context.Assert(evidenceFixture.Models.TryCreateTrainingEvidenceReceipt(
                    accepted.ContributionId,
                    out AIModelTrainingEvidenceReceipt receipt,
                    out _) &&
                    receipt.ConsumedWorkAmount == 1m &&
                    receipt.ConsumedWorkAmount != accepted.ContributionValue &&
                    receipt.CampaignId == accepted.CampaignId &&
                    receipt.OwnerCompanyId == accepted.OwnerCompanyId &&
                    receipt.ModelId == accepted.ModelId &&
                    receipt.TrainingProjectId == accepted.TrainingProjectId &&
                    receipt.SpecializationId == accepted.SpecializationId &&
                    receipt.SourceVersionNumber == accepted.SourceVersionNumber &&
                    evidenceFixture.Models.IsCurrentTrainingEvidenceReceipt(receipt),
                "AIModelWorkEvidence: manager receipt reports actual consumed work and authoritative contribution identity");
            context.Assert(!evidenceFixture.Models.TryCreateTrainingEvidenceReceipt(
                    Guid.NewGuid(),
                    out _,
                    out _),
                "AIModelWorkEvidence: unknown contribution ID is rejected");
            context.Assert(
                    RejectTamperedReceipt(
                        campaignId: Guid.Parse("a28b25dd-497e-40be-b896-611371a5a008").ToString("D")) &&
                    RejectTamperedReceipt(ownerCompanyId: "422") &&
                    RejectTamperedReceipt(modelId: "model-other") &&
                    RejectTamperedReceipt(projectId: "project-other") &&
                    RejectTamperedReceipt(specializationId: "ai-model.programming") &&
                    RejectTamperedReceipt(sourceVersionNumber: 1),
                "AIModelWorkEvidence: reject mismatched campaign, company, model, project, specialization, and source version");
            context.Assert(RejectTamperedReceipt(consumedWork: -1m),
                "AIModelWorkEvidence: invalid negative consumed-work ledger quantity is rejected");

            evidenceFixture.Context.Current = PlayerCompanyContextResult.AvailableFor(
                CampaignId,
                422);
            context.Assert(!evidenceFixture.Models.TryCreateTrainingEvidenceReceipt(
                    accepted.ContributionId,
                    out _,
                    out _) &&
                    !evidenceFixture.Models.IsCurrentTrainingEvidenceReceipt(receipt),
                "AIModelWorkEvidence: current company mismatch rejects receipt and invalidates ownership check");
            evidenceFixture.Context.Current = PlayerCompanyContextResult.AvailableFor(
                CampaignId,
                421);
            Tick(evidenceFixture, 2);
            context.Assert(!evidenceFixture.Models.IsCurrentTrainingEvidenceReceipt(receipt),
                "AIModelWorkEvidence: weekly ledger revision makes prior receipts stale");

            Fixture allocationFixture = CreateFixture();
            AIModelTrainingContribution allocationContribution = AddContribution(
                allocationFixture,
                381,
                80m);
            var week = new AIModelTrainingWeekIdentity(
                CampaignId.ToString("D"),
                "421",
                new AIModelGameDate(3, 5, 1));
            var offerList = new List<AIModelAutomaticWorkAllocationOffer>
            {
                new AIModelAutomaticWorkAllocationOffer(
                    allocationContribution,
                    10m,
                    10m)
            };
            var destinationList = new List<AIModelAutomaticWorkAllocationDestination>
            {
                new AIModelAutomaticWorkAllocationDestination(
                    AIModelWorkAllocationDestinationType.Training,
                    "project-training",
                    null,
                    6m,
                    6m),
                new AIModelAutomaticWorkAllocationDestination(
                    AIModelWorkAllocationDestinationType.TechnologyDevelopment,
                    "project-training",
                    "objective-one",
                    10m,
                    0m)
            };
            var input = new AIModelAutomaticWorkAllocationInput(
                week,
                allocationContribution.ModelId,
                allocationContribution.SpecializationId,
                allocationContribution.SourceVersionNumber,
                null,
                offerList,
                destinationList,
                0);
            offerList.Clear();
            destinationList.Clear();
            var decisions = new[]
            {
                new AIModelAutomaticWorkAllocationDecision(
                    allocationContribution.ContributionId,
                    AIModelWorkAllocationDestinationType.Training,
                    "project-training",
                    null,
                    6m),
                new AIModelAutomaticWorkAllocationDecision(
                    allocationContribution.ContributionId,
                    AIModelWorkAllocationDestinationType.TechnologyDevelopment,
                    "project-training",
                    "objective-one",
                    4m)
            };
            AIModelAutomaticWorkAllocationResult allocationResult =
                AIModelAutomaticWorkAllocationResult.Success(
                    "ai-model-allocation.test",
                    1,
                    decisions);
            var emptyLedger = new AIModelWorkAllocationLedger();
            Guid operationId = Guid.Parse("5d8a2519-7ed2-49e1-b487-f7af2e235827");
            AIModelAutomaticWorkAllocationStatus status = emptyLedger.TryStage(
                0,
                operationId,
                input,
                allocationResult,
                out AIModelWorkAllocationLedger staged,
                out _);
            context.Assert(status == AIModelAutomaticWorkAllocationStatus.Applied &&
                    staged.Revision == 1 &&
                    staged.Entries.Count == 2 &&
                    staged.Entries.Sum(entry => entry.Amount) == 10m &&
                    staged.Entries.Select(entry => entry.DestinationType).Distinct().Count() == 2 &&
                    staged.Entries.All(entry =>
                        entry.CampaignId == CampaignId.ToString("D") &&
                        entry.OwnerCompanyId == "421" &&
                        entry.ModelId == allocationContribution.ModelId &&
                        entry.OperationId == operationId) &&
                    emptyLedger.Revision == 0 &&
                    emptyLedger.Entries.Count == 0,
                "AIModelAutomaticWorkAllocation: immutable staging splits a finite offer across exclusive destinations");
            AIModelAutomaticWorkAllocationStatus deterministicStatus = emptyLedger.TryStage(
                0,
                operationId,
                input,
                allocationResult,
                out AIModelWorkAllocationLedger deterministicCandidate,
                out _);
            context.Assert(deterministicStatus == AIModelAutomaticWorkAllocationStatus.Applied &&
                    staged.Entries.Select(entry => entry.AllocationId)
                        .SequenceEqual(deterministicCandidate.Entries.Select(entry => entry.AllocationId)),
                "AIModelAutomaticWorkAllocation: identical input and operation produce deterministic allocation IDs");

            AIModelAutomaticWorkAllocationStatus retryStatus = staged.TryStage(
                staged.Revision,
                operationId,
                input,
                allocationResult,
                out AIModelWorkAllocationLedger retryCandidate,
                out _);
            context.Assert(retryStatus == AIModelAutomaticWorkAllocationStatus.AlreadyApplied &&
                    ReferenceEquals(retryCandidate, staged),
                "AIModelAutomaticWorkAllocation: repeated operation ID is idempotent");
            context.Assert(staged.TryStage(
                    staged.Revision,
                    operationId,
                    input,
                    AIModelAutomaticWorkAllocationResult.Success(
                        "ai-model-allocation.test",
                        1,
                        new[]
                        {
                            new AIModelAutomaticWorkAllocationDecision(
                                allocationContribution.ContributionId,
                                AIModelWorkAllocationDestinationType.Training,
                                "project-training",
                                null,
                                1m)
                        }),
                    out _,
                    out _) == AIModelAutomaticWorkAllocationStatus.DuplicateOperation,
                "AIModelAutomaticWorkAllocation: operation ID cannot be replayed with different allocations");

            AIModelAutomaticWorkAllocationResult overAllocated =
                AIModelAutomaticWorkAllocationResult.Success(
                    "ai-model-allocation.test",
                    1,
                    new[]
                    {
                        decisions[0],
                        new AIModelAutomaticWorkAllocationDecision(
                            allocationContribution.ContributionId,
                            AIModelWorkAllocationDestinationType.TechnologyDevelopment,
                            "project-training",
                            "objective-one",
                            5m)
                    });
            AIModelAutomaticWorkAllocationStatus overAllocatedStatus = emptyLedger.TryStage(
                0,
                Guid.NewGuid(),
                input,
                overAllocated,
                out AIModelWorkAllocationLedger rejected,
                out _);
            context.Assert(overAllocatedStatus == AIModelAutomaticWorkAllocationStatus.InvalidDecision &&
                    rejected == null &&
                    emptyLedger.Revision == 0,
                "AIModelAutomaticWorkAllocation: competing objectives cannot over-allocate one offer and failure is atomic");

            var competingObjectivesInput = new AIModelAutomaticWorkAllocationInput(
                week,
                allocationContribution.ModelId,
                allocationContribution.SpecializationId,
                allocationContribution.SourceVersionNumber,
                null,
                new[]
                {
                    new AIModelAutomaticWorkAllocationOffer(
                        allocationContribution,
                        10m,
                        10m)
                },
                new[]
                {
                    new AIModelAutomaticWorkAllocationDestination(
                        AIModelWorkAllocationDestinationType.TechnologyDevelopment,
                        "project-training",
                        "objective-one",
                        10m,
                        0m),
                    new AIModelAutomaticWorkAllocationDestination(
                        AIModelWorkAllocationDestinationType.TechnologyDevelopment,
                        "project-training",
                        "objective-two",
                        10m,
                        0m)
                },
                0);
            AIModelAutomaticWorkAllocationStatus competingStatus = emptyLedger.TryStage(
                0,
                Guid.NewGuid(),
                competingObjectivesInput,
                AIModelAutomaticWorkAllocationResult.Success(
                    "ai-model-allocation.test",
                    1,
                    new[]
                    {
                        new AIModelAutomaticWorkAllocationDecision(
                            allocationContribution.ContributionId,
                            AIModelWorkAllocationDestinationType.TechnologyDevelopment,
                            "project-training",
                            "objective-one",
                            6m),
                        new AIModelAutomaticWorkAllocationDecision(
                            allocationContribution.ContributionId,
                            AIModelWorkAllocationDestinationType.TechnologyDevelopment,
                            "project-training",
                            "objective-two",
                            5m)
                    }),
                out _,
                out _);
            context.Assert(competingStatus == AIModelAutomaticWorkAllocationStatus.InvalidDecision,
                "AIModelAutomaticWorkAllocation: multiple objectives cannot double-allocate the same contribution");

            Fixture capacityFixture = CreateFixture();
            AIModelTrainingContribution capacityContributionOne = AddContribution(
                capacityFixture,
                401,
                80m);
            AIModelTrainingContribution capacityContributionTwo = AddContribution(
                capacityFixture,
                402,
                80m);
            var capacityInput = new AIModelAutomaticWorkAllocationInput(
                week,
                capacityContributionOne.ModelId,
                capacityContributionOne.SpecializationId,
                capacityContributionOne.SourceVersionNumber,
                null,
                new[]
                {
                    new AIModelAutomaticWorkAllocationOffer(
                        capacityContributionOne,
                        4m,
                        4m),
                    new AIModelAutomaticWorkAllocationOffer(
                        capacityContributionTwo,
                        4m,
                        4m)
                },
                new[]
                {
                    new AIModelAutomaticWorkAllocationDestination(
                        AIModelWorkAllocationDestinationType.Training,
                        "project-training",
                        null,
                        10m,
                        6m)
                },
                0);
            AIModelAutomaticWorkAllocationStatus capacityStatus = emptyLedger.TryStage(
                0,
                Guid.NewGuid(),
                capacityInput,
                AIModelAutomaticWorkAllocationResult.Success(
                    "ai-model-allocation.test",
                    1,
                    new[]
                    {
                        new AIModelAutomaticWorkAllocationDecision(
                            capacityContributionOne.ContributionId,
                            AIModelWorkAllocationDestinationType.Training,
                            "project-training",
                            null,
                            4m),
                        new AIModelAutomaticWorkAllocationDecision(
                            capacityContributionTwo.ContributionId,
                            AIModelWorkAllocationDestinationType.Training,
                            "project-training",
                            null,
                            4m)
                    }),
                out _,
                out _);
            context.Assert(capacityStatus == AIModelAutomaticWorkAllocationStatus.InvalidDecision,
                "AIModelAutomaticWorkAllocation: aggregate training work cannot exceed available capacity");

            var laterOfferInput = new AIModelAutomaticWorkAllocationInput(
                week,
                allocationContribution.ModelId,
                allocationContribution.SpecializationId,
                allocationContribution.SourceVersionNumber,
                null,
                new[]
                {
                    new AIModelAutomaticWorkAllocationOffer(
                        allocationContribution,
                        1m,
                        10m)
                },
                new[]
                {
                    new AIModelAutomaticWorkAllocationDestination(
                        AIModelWorkAllocationDestinationType.TechnologyDevelopment,
                        "project-training",
                        "objective-one",
                        10m,
                        0m)
                },
                staged.Revision);
            context.Assert(staged.TryStage(
                    staged.Revision,
                    Guid.NewGuid(),
                    laterOfferInput,
                    AIModelAutomaticWorkAllocationResult.Success(
                        "ai-model-allocation.test",
                        1,
                        new[]
                        {
                            new AIModelAutomaticWorkAllocationDecision(
                                allocationContribution.ContributionId,
                                AIModelWorkAllocationDestinationType.TechnologyDevelopment,
                                "project-training",
                                "objective-one",
                                1m)
                        }),
                    out _,
                    out _) == AIModelAutomaticWorkAllocationStatus.InvalidDecision &&
                    staged.Entries.Sum(entry => entry.Amount) == 10m,
                "AIModelAutomaticWorkAllocation: cumulative ledger prevents spending a contribution twice across operations");

            var staleInput = new AIModelAutomaticWorkAllocationInput(
                week,
                allocationContribution.ModelId,
                allocationContribution.SpecializationId,
                allocationContribution.SourceVersionNumber,
                null,
                new[]
                {
                    new AIModelAutomaticWorkAllocationOffer(
                        allocationContribution,
                        10m,
                        10m)
                },
                new[]
                {
                    new AIModelAutomaticWorkAllocationDestination(
                        AIModelWorkAllocationDestinationType.Training,
                        "project-training",
                        null,
                        10m,
                        10m)
                },
                1);
            context.Assert(emptyLedger.TryStage(
                    0,
                    Guid.NewGuid(),
                    staleInput,
                    AIModelAutomaticWorkAllocationResult.Success(
                        "ai-model-allocation.test",
                        1,
                        new[]
                        {
                            new AIModelAutomaticWorkAllocationDecision(
                                allocationContribution.ContributionId,
                                AIModelWorkAllocationDestinationType.Training,
                                "project-training",
                                null,
                                1m)
                        }),
                    out _,
                    out _) == AIModelAutomaticWorkAllocationStatus.StaleLedger,
                "AIModelAutomaticWorkAllocation: stale input revision is rejected");

            var registry = new AIModelAutomaticWorkAllocationPolicyRegistry();
            var policy = new FixedAutomaticAllocationPolicy(
                Array.Empty<AIModelAutomaticWorkAllocationDecision>());
            context.Assert(!registry.TryResolve(
                    policy.Id,
                    policy.Version,
                    out _) &&
                    registry.TryRegister(policy, out _) &&
                    !registry.TryRegister(policy, out _) &&
                    registry.TryResolve(policy.Id, policy.Version, out _) &&
                    !registry.TryResolve(policy.Id, policy.Version + 1, out _),
                "AIModelAutomaticWorkAllocation: missing policy fails closed and registry resolves exact unique versions");
        }

        private static bool RejectTamperedReceipt(
            string campaignId = null,
            string ownerCompanyId = null,
            string modelId = null,
            string projectId = null,
            string specializationId = null,
            int? sourceVersionNumber = null,
            decimal? consumedWork = null)
        {
            Fixture fixture = CreateFixture();
            AIModelTrainingContribution source = AddContribution(fixture, 391, 80m);
            Tick(fixture, 1);
            AIModelManager.AIModelManagerState before = fixture.Models.CaptureState();
            AIModelTrainingContribution altered = AIModelTrainingContribution.Restore(
                source.ContributionId,
                campaignId ?? source.CampaignId,
                ownerCompanyId ?? source.OwnerCompanyId,
                source.EmployeeId,
                source.DepartmentId,
                projectId ?? source.TrainingProjectId,
                sourceVersionNumber ?? source.SourceVersionNumber,
                modelId ?? source.ModelId,
                specializationId ?? source.SpecializationId,
                source.ContributionDate,
                source.SkillSnapshot,
                source.ContributionValue,
                source.SourceEventId + ".tampered",
                source.ProcessorVersion);
            fixture.Models.PublishState(new AIModelManager.AIModelManagerState(
                before.Models,
                before.Projects,
                before.Assignments,
                before.ModelSequence,
                before.ProjectSequence,
                new[] { altered },
                before.BaseComputeCapacity,
                before.LastProcessedTrainingWeek,
                new Dictionary<Guid, decimal>
                {
                    [source.ContributionId] = consumedWork ?? 1m
                }));
            return !fixture.Models.TryCreateTrainingEvidenceReceipt(
                source.ContributionId,
                out _,
                out _);
        }

        private static void RunManagerOwnedWorkBudget(
            TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture(
                "ai-model.progress-test",
                CreateProgressCatalog());
            AIModelTrainingContribution contribution = AddContribution(
                fixture,
                411,
                80m);
            var weekIdentity = new AIModelTrainingWeekIdentity(
                CampaignId.ToString("D"),
                "421",
                new AIModelGameDate(3, 5, 1));
            context.Assert(fixture.Models.TryCaptureWorkBudget(
                    weekIdentity,
                    out AIModelWorkBudgetSnapshot before,
                    out _) &&
                    before.Entries.Count == 1 &&
                    before.Entries[0].ContributionId == contribution.ContributionId &&
                    before.Entries[0].AvailableWork == 80m &&
                    before.Entries[0].ReservedWork == 0m &&
                    before.Entries[0].ConsumedTrainingWork == 0m,
                "AIModelWorkBudget: accepted work is available before either destination consumes it");

            var input = new AIModelAutomaticWorkAllocationInput(
                weekIdentity,
                contribution.ModelId,
                contribution.SpecializationId,
                contribution.SourceVersionNumber,
                null,
                new[]
                {
                    new AIModelAutomaticWorkAllocationOffer(
                        contribution,
                        10m,
                        before.Entries[0].AvailableWork)
                },
                new[]
                {
                    new AIModelAutomaticWorkAllocationDestination(
                        AIModelWorkAllocationDestinationType.Training,
                        contribution.TrainingProjectId,
                        null,
                        100m,
                        100m)
                },
                before.AllocationLedgerRevision,
                before.ConsumptionLedgerRevision);
            var registry = new AIModelAutomaticWorkAllocationPolicyRegistry();
            var allocationPolicy = new FixedAutomaticAllocationPolicy(
                new[]
                {
                    new AIModelAutomaticWorkAllocationDecision(
                        contribution.ContributionId,
                        AIModelWorkAllocationDestinationType.Training,
                        contribution.TrainingProjectId,
                        null,
                        10m)
                });
            context.Assert(registry.TryRegister(allocationPolicy, out _),
                "AIModelWorkBudget: register exact-version test policy");
            Guid operationId = Guid.Parse("93640a53-0bb2-45f1-b7ad-9a3eecf75830");
            AIModelAutomaticWorkAllocationStatus stagedStatus =
                fixture.Models.TryStageAutomaticWorkAllocations(
                    operationId,
                    input,
                    registry,
                    allocationPolicy.Id,
                    allocationPolicy.Version,
                    out AIModelWorkAllocationLedger candidate,
                    out _);
            AIModelAutomaticWorkAllocationStatus forkStatus =
                fixture.Models.TryStageAutomaticWorkAllocations(
                    Guid.Parse("a0e61e26-5725-4772-bde8-e4f419624956"),
                    input,
                    registry,
                    allocationPolicy.Id,
                    allocationPolicy.Version,
                    out AIModelWorkAllocationLedger forkCandidate,
                    out _);
            AIModelAutomaticWorkAllocationStatus publishStatus =
                fixture.Models.TryCommitWorkAllocationCandidate(
                    before.AllocationLedgerRevision,
                    candidate,
                    out _);
            context.Assert(stagedStatus == AIModelAutomaticWorkAllocationStatus.Applied &&
                    forkStatus == AIModelAutomaticWorkAllocationStatus.Applied &&
                    candidate.Entries.Count == 1 &&
                    forkCandidate.Entries.Count == 1 &&
                    publishStatus == AIModelAutomaticWorkAllocationStatus.WeeklyIntegrationRequired &&
                    fixture.Models.CaptureWorkAllocationLedger().Revision == 0 &&
                    fixture.Models.CaptureWorkAllocationLedger().Entries.Count == 0,
                "AIModelWorkBudget: manager serializes candidate staging and forbids fork publication outside joint weekly commit");

            Tick(fixture, 1);
            var nextWeek = new AIModelTrainingWeekIdentity(
                CampaignId.ToString("D"),
                "421",
                new AIModelGameDate(3, 5, 2));
            context.Assert(fixture.Models.TryCaptureWorkBudget(
                    nextWeek,
                    out AIModelWorkBudgetSnapshot afterTraining,
                    out _) &&
                    afterTraining.Entries.Count == 1 &&
                    afterTraining.Entries[0].AvailableWork == 0m &&
                    afterTraining.Entries[0].ConsumedTrainingWork == 80m &&
                    afterTraining.Entries[0].ReservedWork == 0m &&
                    fixture.Models.TryStageAutomaticWorkAllocations(
                        operationId,
                        input,
                        registry,
                        allocationPolicy.Id,
                        allocationPolicy.Version,
                        out _,
                        out _) == AIModelAutomaticWorkAllocationStatus.StaleLedger,
                "AIModelWorkBudget: consumed training work is excluded and pre-consumption input becomes stale");

            Fixture fullyConsumed = CreateFixture(
                "ai-model.progress-test",
                CreateProgressCatalog());
            AIModelTrainingContribution consumedContribution = AddContribution(
                fullyConsumed,
                412,
                80m);
            Tick(fullyConsumed, 1);
            context.Assert(fullyConsumed.Models.TryCaptureWorkBudget(
                    weekIdentity,
                    out AIModelWorkBudgetSnapshot consumedBudget,
                    out _) &&
                    consumedBudget.Entries.Single().ContributionId ==
                        consumedContribution.ContributionId &&
                    consumedBudget.Entries.Single().AvailableWork == 0m &&
                    consumedBudget.Entries.Single().ConsumedTrainingWork == 80m,
                "AIModelWorkBudget: historical fully consumed training work cannot be recreated as available budget");
        }

        private static void RunPersistence(TestRunner.TestContext context)
        {
            Fixture source = CreateFixture("ai-model.progress-test", CreateProgressCatalog());
            AIModelTrainingContribution contribution = AddContribution(source, 401, 80m);
            AIModelTrainingWeekResult processed = Tick(source, 1);
            JObject payload = (JObject)source.Identity.SaveData();
            context.Assert(processed.Status == AIModelTrainingWeekStatus.Processed &&
                    (int)payload["ModelData"]["StateVersion"] == 8 &&
                    (decimal)payload["ModelData"]["BaseComputeCapacity"] == 1m &&
                    (decimal)payload["ModelData"]["TrainingContributionConsumption"][0]["ConsumedWork"] == 80m &&
                    (decimal)payload["ModelData"]["Projects"][0]["TrainingWorkCompleted"] == 80m &&
                    payload["ModelData"]["LastProcessedTrainingWeek"]["Date"]["Week"].Value<int>() == 1,
                "AIModelTrainingProgressionPersistence: payload stores capacity, progress, consumption, and week identity");

            Fixture restored = CreateFixture("ai-model.progress-test", CreateProgressCatalog());
            restored.Identity.LoadData(payload);
            restored.Models.OnSaveLoaded();
            restored.Progression.OnDayPassed(1, 5, 3);
            restored.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject restoredProject, out _);
            context.Assert(restored.Identity.CampaignId == CampaignId &&
                    restored.Models.BaseComputeCapacity == 1m &&
                    restored.Models.GetConsumedContributionWork(contribution.ContributionId) == 80m &&
                    restoredProject.TrainingWorkCompleted == 80m &&
                    restored.Progression.LastResult.Status == AIModelTrainingWeekStatus.AlreadyProcessed,
                "AIModelTrainingProgressionPersistence: round trip preserves progress and prevents replay");

            JObject legacy = (JObject)payload.DeepClone();
            JObject legacyState = (JObject)legacy["ModelData"];
            legacyState["StateVersion"] = 3;
            legacyState.Property("BaseComputeCapacity").Remove();
            legacyState.Property("LastProcessedTrainingWeek").Remove();
            legacyState.Property("TrainingContributionConsumption").Remove();
            foreach (JObject project in (JArray)legacyState["Projects"])
            {
                project.Property("TrainingWorkCompleted").Remove();
                project.Property("CompletedTrainingWeeks").Remove();
            }

            Fixture migrated = CreateFixture(
                "ai-model.progress-test",
                CreateProgressCatalog(),
                baseCapacity: 2m);
            migrated.Identity.LoadData(legacy);
            migrated.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject migratedProject, out _);
            context.Assert(migrated.Identity.CampaignId == CampaignId &&
                    migrated.Models.BaseComputeCapacity == 2m &&
                    migrated.Models.GetTrainingContributions().Count == 1 &&
                    migrated.Models.GetConsumedContributionWork(contribution.ContributionId) == 0m &&
                    migratedProject.TrainingWorkCompleted == 0m &&
                    !migrated.Models.LastProcessedTrainingWeek.HasValue,
                "AIModelTrainingProgressionPersistence: v3 migration preserves D-C/D data and initializes empty progression state");

            JObject legacyV4 = (JObject)payload.DeepClone();
            legacyV4["ModelData"]["StateVersion"] = 4;
            Fixture restoredV4 = CreateFixture(
                "ai-model.progress-test",
                CreateProgressCatalog());
            restoredV4.Identity.LoadData(legacyV4);
            restoredV4.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject v4Project, out _);
            context.Assert(restoredV4.Identity.CampaignId == CampaignId &&
                    restoredV4.Models.BaseComputeCapacity == 1m &&
                    restoredV4.Models.GetConsumedContributionWork(contribution.ContributionId) == 80m &&
                    v4Project.TrainingWorkCompleted == 80m &&
                    restoredV4.Models.LastProcessedTrainingWeek.Value.Date.Week == 1,
                "AIModelTrainingProgressionPersistence: v4 migration preserves completed 6D-E state");

            JObject malformed = (JObject)payload.DeepClone();
            malformed["ModelData"]["TrainingContributionConsumption"][0]["ConsumedWork"] = 999m;
            Fixture rejected = CreateFixture("ai-model.progress-test", CreateProgressCatalog());
            rejected.Identity.LoadData(payload);
            rejected.Identity.LoadData(malformed);
            context.Assert(rejected.Identity.CampaignId == CampaignId &&
                    rejected.Models.GetConsumedContributionWork(contribution.ContributionId) == 80m &&
                    JToken.DeepEquals(rejected.Identity.SaveData(), malformed),
                "AIModelTrainingProgressionPersistence: inconsistent consumption leaves active ledger unchanged");
        }

        private static void RunEvaluationAndRelease(TestRunner.TestContext context)
        {
            AIModelCatalog builtIns = AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            foreach (AIModelDefinition specialization in builtIns.Definitions)
            {
                Fixture fixture = CreateFixture(specialization.Id, builtIns);
                AddContribution(fixture, 501, 80m);
                AIModelTrainingWeekResult progress = Tick(fixture, 1);
                var evaluationService = new AIModelEvaluationService(
                    fixture.Models,
                    dateProvider: () => new AIModelGameDate(3, 5, 1));
                AIModelEvaluationOutcome evaluation = evaluationService.EvaluateProject("project-training");
                context.Assert(progress.Status == AIModelTrainingWeekStatus.Processed &&
                        evaluation.Status == AIModelEvaluationStatus.EvaluatedPassed &&
                        evaluation.Evaluation.SpecializationId == specialization.Id &&
                        evaluation.Evaluation.EvaluatorSchemaVersion == specialization.EvaluationSchemaId &&
                        evaluation.Evaluation.CriterionResults.Count == specialization.EvaluationCriteria.Count &&
                        evaluation.Evaluation.CriterionResults.All(result => result.Passed),
                    $"AIModelEvaluation: evaluate registered specialization '{specialization.Id}' through its declared criteria");
            }

            Fixture passedFixture = CreateFixture();
            AddContribution(passedFixture, 511, 50m);
            Tick(passedFixture, 1);
            var service = new AIModelEvaluationService(
                passedFixture.Models,
                dateProvider: () => new AIModelGameDate(3, 5, 1));
            AIModelEvaluationOutcome passed = service.EvaluateProject("project-training");
            AIModelEvaluationOutcome repeated = service.EvaluateProject("project-training");
            AIModelEvaluationOutcome released = service.ReleaseProject("project-training");
            AIModelEvaluationOutcome repeatedRelease = service.ReleaseProject("project-training");
            passedFixture.Models.TryGetOwnedModel("model-training", out AIModel releasedModel, out _);
            passedFixture.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject releasedProject, out _);
            context.Assert(passed.Status == AIModelEvaluationStatus.EvaluatedPassed &&
                    passed.Evaluation.OverallResult == 50m &&
                    passed.Evaluation.CriterionResults.Single().MinimumScore == 50m &&
                    repeated.Status == AIModelEvaluationStatus.AlreadyEvaluated &&
                    repeated.Evaluation.ResultId == passed.Evaluation.ResultId &&
                    released.Status == AIModelEvaluationStatus.Released &&
                    released.Version.VersionNumber == 1 &&
                    released.Version.PreviousVersionId == null &&
                    released.Version.VersionId == AIModelVersion.CreateVersionId("model-training", 1) &&
                    repeatedRelease.Status == AIModelEvaluationStatus.Released &&
                    repeatedRelease.Version.VersionId == released.Version.VersionId &&
                    releasedModel.Versions.Count == 1 &&
                    releasedProject.State == AIModelTrainingProjectState.Released,
                "AIModelEvaluation: threshold boundary, immutable one-shot result, and idempotent initial release");

            JObject releasedPayload = (JObject)passedFixture.Identity.SaveData();
            Fixture restoredReleased = CreateFixture();
            restoredReleased.Identity.LoadData(releasedPayload);
            restoredReleased.Models.TryGetOwnedModel("model-training", out AIModel roundTripModel, out _);
            restoredReleased.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject roundTripProject, out _);
            context.Assert(restoredReleased.Identity.CampaignId == CampaignId &&
                    roundTripModel.Versions.Count == 1 &&
                    roundTripModel.Versions[0].VersionId == released.Version.VersionId &&
                    roundTripProject.Evaluation.ResultId == passed.Evaluation.ResultId &&
                    roundTripProject.Evaluation.CampaignId == CampaignId.ToString("D") &&
                    roundTripProject.Evaluation.CriterionResults.Single().MinimumScore == 50m,
                "AIModelEvaluationPersistence: restore immutable evaluation provenance and released version identity");

            Fixture failedFixture = CreateFixture();
            AddContribution(failedFixture, 512, 49m);
            Tick(failedFixture, 1);
            var failingService = new AIModelEvaluationService(
                failedFixture.Models,
                new FixedMetricProvider(new Dictionary<string, decimal>
                {
                    [AIModelContributionSkillMetricProvider.ContributionSkillScoreMetric] = 49m
                }),
                () => new AIModelGameDate(3, 5, 1));
            AIModelEvaluationOutcome failed = failingService.EvaluateProject("project-training");
            AIModelEvaluationOutcome failedRepeat = failingService.EvaluateProject("project-training");
            AIModelEvaluationOutcome failedRelease = failingService.ReleaseProject("project-training");
            failedFixture.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject failedProject, out _);
            context.Assert(failed.Status == AIModelEvaluationStatus.EvaluatedFailed &&
                    failedProject.State == AIModelTrainingProjectState.EvaluationFailed &&
                    failedProject.Evaluation.ResultId == failed.Evaluation.ResultId &&
                    !failed.Evaluation.Passed &&
                    failedRepeat.Status == AIModelEvaluationStatus.AlreadyEvaluated &&
                    failedRepeat.Evaluation.ResultId == failed.Evaluation.ResultId &&
                    failedRelease.Status == AIModelEvaluationStatus.ReleaseConflict &&
                    failedFixture.Models.TryGetOwnedModel("model-training", out AIModel failedModel, out _) &&
                    failedModel.CurrentVersionNumber == 0,
                "AIModelEvaluation: retain failed result, reject retry overwrite, and forbid failed release");

            Fixture incomplete = CreateFixture();
            AIModelEvaluationOutcome incompleteResult =
                new AIModelEvaluationService(incomplete.Models).EvaluateProject("project-training");
            context.Assert(incompleteResult.Status == AIModelEvaluationStatus.InvalidProject &&
                    incomplete.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject active, out _) &&
                    active.Evaluation == null,
                "AIModelEvaluation: active incomplete project is rejected without mutation");

            Fixture missingMetric = CreateFixture(
                "ai-model.criteria-test",
                CreateCriteriaCatalog());
            AddContribution(missingMetric, 513, 80m);
            Tick(missingMetric, 1);
            var missingMetricService = new AIModelEvaluationService(
                missingMetric.Models,
                new FixedMetricProvider(new Dictionary<string, decimal>
                {
                    ["quality.score"] = 80m
                }));
            AIModelEvaluationOutcome invalidCriteria =
                missingMetricService.EvaluateProject("project-training");
            missingMetric.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject stillEligible, out _);
            context.Assert(invalidCriteria.Status == AIModelEvaluationStatus.InvalidSpecialization &&
                    stillEligible.State == AIModelTrainingProjectState.TrainingCompleted &&
                    stillEligible.Evaluation == null,
                "AIModelEvaluation: missing declared metric cannot silently pass or mutate project state");

            Fixture weighted = CreateFixture(
                "ai-model.criteria-test",
                CreateCriteriaCatalog());
            AddContribution(weighted, 514, 80m);
            Tick(weighted, 1);
            var weightedService = new AIModelEvaluationService(
                weighted.Models,
                new FixedMetricProvider(new Dictionary<string, decimal>
                {
                    ["accuracy.score"] = 80m,
                    ["latency.score"] = 40m
                }));
            AIModelEvaluationOutcome weightedResult =
                weightedService.EvaluateProject("project-training");
            context.Assert(weightedResult.Status == AIModelEvaluationStatus.EvaluatedFailed &&
                    weightedResult.Evaluation.OverallResult == 70m &&
                    weightedResult.Evaluation.CriterionResults.Count == 2 &&
                    weightedResult.Evaluation.CriterionResults.Count(result => result.Passed) == 1,
                "AIModelEvaluation: weighted overall score is deterministic while every criterion must pass");

            Fixture foreign = CreateFixture();
            AddContribution(foreign, 515, 80m);
            Tick(foreign, 1);
            foreign.Context.Current = PlayerCompanyContextResult.AvailableFor(CampaignId, 422);
            AIModelEvaluationOutcome foreignResult =
                new AIModelEvaluationService(foreign.Models).EvaluateProject("project-training");
            context.Assert(foreignResult.Status == AIModelEvaluationStatus.OwnershipMismatch &&
                    foreign.Models.GetTrainingContributions().Count == 1,
                "AIModelEvaluation: mismatched company context cannot evaluate a completed project");

            Fixture improvement = CreateFixture();
            AddContribution(improvement, 516, 80m);
            Tick(improvement, 1);
            var improvementService = new AIModelEvaluationService(
                improvement.Models,
                dateProvider: () => new AIModelGameDate(3, 5, 1));
            AIModelEvaluationOutcome initialEvaluation =
                improvementService.EvaluateProject("project-training");
            AIModelEvaluationOutcome initialRelease =
                improvementService.ReleaseProject("project-training");
            context.Assert(initialRelease.Status == AIModelEvaluationStatus.Released &&
                    improvement.Models.TryCreateImprovementProject(
                        "project-improvement",
                        "model-training",
                        out AIModelTrainingProject createdImprovement,
                        out _) &&
                    createdImprovement.SourceVersionNumber == 1 &&
                    improvement.Models.Assignments.TryAssign(
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        "project-improvement",
                        out _) &&
                    improvement.Models.TryPrepareProject("project-improvement", out _) &&
                    improvement.Models.TryStartProjectTraining("project-improvement", out _),
                "AIModelVersion: prepare improvement from the exact current released version");
            improvement.Clock.Date = new AIModelGameDate(3, 5, 2);
            AddContribution(improvement, 517, 90m);
            Tick(improvement, 2);
            AIModelEvaluationOutcome improvedEvaluation =
                improvementService.EvaluateProject("project-improvement");
            AIModelEvaluationOutcome improvedRelease =
                improvementService.ReleaseProject("project-improvement");
            improvement.Models.TryGetOwnedModel("model-training", out AIModel improvedModel, out _);
            context.Assert(improvedEvaluation.Status == AIModelEvaluationStatus.EvaluatedPassed &&
                    improvedRelease.Status == AIModelEvaluationStatus.Released &&
                    improvedRelease.Version.VersionNumber == 2 &&
                    improvedRelease.Version.PreviousVersionNumber == 1 &&
                    improvedRelease.Version.PreviousVersionId == initialRelease.Version.VersionId &&
                    improvedModel.Versions.Count == 2 &&
                    improvedModel.Versions[0].VersionId == initialRelease.Version.VersionId &&
                    improvedModel.Versions[0].EvaluationResultId == initialEvaluation.Evaluation.ResultId,
                "AIModelVersion: improvement release appends version 2 and preserves immutable version 1");
        }

        private static AIModelTrainingContribution AddContribution(
            Fixture fixture,
            int employeeId,
            decimal skillValue,
            int departmentId = 101)
        {
            fixture.Clock.Date = new AIModelGameDate(3, 5, fixture.Clock.Date.Week);
            AIModelTrainingContributionResult result =
                fixture.Contributions.ProcessWorkContribution(
                    employeeId,
                    3,
                    departmentId,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    departmentId,
                    () => true,
                    skillId => fixture.Catalog.TryGetDefinition(
                        fixture.SpecializationId,
                        out AIModelDefinition specialization) &&
                        specialization.RelevantEmployeeSkillWeights.ContainsKey(skillId)
                        ? skillValue
                        : (decimal?)null);
            if (!result.IsAccepted)
                throw new InvalidOperationException(result.Message);
            return result.Contribution;
        }

        private static AIModelTrainingContribution CopyContribution(
            AIModelTrainingContribution source,
            string projectId = null,
            string campaignId = null,
            string ownerCompanyId = null)
        {
            return AIModelTrainingContribution.Restore(
                Guid.NewGuid(),
                campaignId ?? source.CampaignId,
                ownerCompanyId ?? source.OwnerCompanyId,
                source.EmployeeId,
                source.DepartmentId,
                projectId ?? source.TrainingProjectId,
                source.SourceVersionNumber,
                source.ModelId,
                source.SpecializationId,
                source.ContributionDate,
                source.SkillSnapshot,
                source.ContributionValue,
                source.SourceEventId + ".tampered",
                source.ProcessorVersion);
        }

        private static void InjectContributions(
            Fixture fixture,
            IEnumerable<AIModelTrainingContribution> contributions)
        {
            AIModelManager.AIModelManagerState before = fixture.Models.CaptureState();
            fixture.Models.PublishState(new AIModelManager.AIModelManagerState(
                before.Models,
                before.Projects,
                before.Assignments,
                before.ModelSequence,
                before.ProjectSequence,
                contributions,
                before.BaseComputeCapacity));
        }

        private static AIModelTrainingWeekResult Tick(Fixture fixture, int week)
        {
            fixture.Clock.Date = new AIModelGameDate(3, 5, week);
            fixture.Progression.OnDayPassed(week, 5, 3);
            return fixture.Progression.LastResult;
        }

        private static void AddProject(
            Fixture fixture,
            string modelId,
            string projectId,
            int departmentId)
        {
            if (!fixture.Models.TryCreateModel(
                    modelId,
                    fixture.SpecializationId,
                    out _,
                    out string modelError))
                throw new InvalidOperationException(modelError);
            if (!fixture.Models.TryCreateInitialProject(
                    projectId,
                    modelId,
                    out _,
                    out string projectError))
                throw new InvalidOperationException(projectError);
            if (!fixture.Models.Assignments.TryAssign(
                    departmentId,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    projectId,
                    out string assignmentError))
                throw new InvalidOperationException(assignmentError);
            if (!fixture.Models.TryPrepareProject(projectId, out string prepareError))
                throw new InvalidOperationException(prepareError);
            if (!fixture.Models.TryStartProjectTraining(projectId, out string startError))
                throw new InvalidOperationException(startError);
        }

        private static Fixture CreateFixture(
            string specializationId = "ai-model.graphics",
            AIModelCatalog catalog = null,
            decimal baseCapacity = 1m)
        {
            catalog = catalog ?? AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            var context = new MutableContext
            {
                Current = PlayerCompanyContextResult.AvailableFor(CampaignId, 421)
            };
            var clock = new MutableClock { Date = new AIModelGameDate(3, 5, 1) };
            var departments = new AIResearchDepartmentManager();
            departments.LoadData(new JObject
            {
                ["Version"] = 1,
                ["Departments"] = new JArray(
                    DepartmentRecord(101),
                    DepartmentRecord(102)),
                ["InvalidDepartmentIds"] = new JObject()
            });
            var identity = new CampaignIdentityManager(
                () => PlayerCompanyIdentityValidationResult.AvailableFor(421),
                () => CampaignId);
            var models = new AIModelManager(
                () => context.Current,
                catalog,
                new AIModelPrerequisiteChecker(new StaticPrerequisites()),
                departments,
                () => clock.Date,
                baseCapacity);
            identity.AttachModelManager(models);
            identity.OnNewGame();
            context.Current = PlayerCompanyContextResult.AvailableFor(
                identity.CampaignId.Value,
                421);

            if (!models.TryCreateModel(
                    "model-training",
                    specializationId,
                    out _,
                    out string modelError))
                throw new InvalidOperationException(modelError);
            if (!models.TryCreateInitialProject(
                    "project-training",
                    "model-training",
                    out _,
                    out string projectError))
                throw new InvalidOperationException(projectError);
            if (!models.Assignments.TryAssign(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    "project-training",
                    out string assignmentError))
                throw new InvalidOperationException(assignmentError);
            if (!models.TryPrepareProject("project-training", out string prepareError))
                throw new InvalidOperationException(prepareError);
            if (!models.TryStartProjectTraining("project-training", out string startError))
                throw new InvalidOperationException(startError);

            var router = new AIModelTrainingWorkRouter(
                () => context.Current,
                models,
                catalog,
                departments);
            var contributions = new AIModelTrainingContributionProcessor(
                router,
                models,
                () => clock.Date);
            contributions.Initialize();
            var progression = new AIModelTrainingProgressionProcessor(
                models,
                new AIModelComputeCapacityService());
            progression.Initialize();
            return new Fixture(
                identity,
                context,
                clock,
                catalog,
                models,
                contributions,
                progression,
                specializationId);
        }

        private static AIModelCatalog CreateProgressCatalog()
        {
            AIModelCatalog catalog = AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            var definition = new AIModelDefinition(
                new AIModelType("ai-model.progress-test", "ai_model.type.progress_test"),
                new[] { "ai.foundation.computation" },
                new[]
                {
                    new KeyValuePair<string, decimal>(AIModelSkillIds.Graphics, 1m)
                },
                new TrainingResourceRequirements(100m, 2),
                new ComputeRequirements(1m),
                "ai_model.description.progress_test",
                "ai-model.evaluation.test.v1",
                new[] { "quality.score" },
                new[] { "ai-application.test" });
            if (!catalog.TryRegister(definition, out string error))
                throw new InvalidOperationException(error);
            return catalog;
        }

        private static AIModelCatalog CreateCriteriaCatalog()
        {
            AIModelCatalog catalog = AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            var definition = new AIModelDefinition(
                new AIModelType("ai-model.criteria-test", "ai_model.type.criteria_test"),
                new[] { "ai.foundation.computation" },
                new[]
                {
                    new KeyValuePair<string, decimal>(AIModelSkillIds.Graphics, 1m)
                },
                new TrainingResourceRequirements(1m, 1),
                new ComputeRequirements(1m),
                "ai_model.description.criteria_test",
                "ai-model.evaluation.criteria-test.v1",
                new[] { "accuracy.score", "latency.score" },
                new[] { "ai-application.criteria-test" },
                new[]
                {
                    new AIModelEvaluationCriterionDefinition("accuracy.score", 3m, 50m),
                    new AIModelEvaluationCriterionDefinition("latency.score", 1m, 50m)
                });
            if (!catalog.TryRegister(definition, out string error))
                throw new InvalidOperationException(error);
            return catalog;
        }

        private static JObject DepartmentRecord(int id)
        {
            return new JObject
            {
                ["RoomId"] = id,
                ["PhysicalRoomType"] = AIResearchDepartmentManager.ResearchRoomPhysicalType,
                ["Kind"] = AIResearchDepartmentManager.DepartmentKind,
                ["SchemaVersion"] = 1
            };
        }

        private sealed class Fixture
        {
            public CampaignIdentityManager Identity { get; }
            public MutableContext Context { get; }
            public MutableClock Clock { get; }
            public AIModelCatalog Catalog { get; }
            public AIModelManager Models { get; }
            public AIModelTrainingContributionProcessor Contributions { get; }
            public AIModelTrainingProgressionProcessor Progression { get; }
            public string SpecializationId { get; }

            public Fixture(
                CampaignIdentityManager identity,
                MutableContext context,
                MutableClock clock,
                AIModelCatalog catalog,
                AIModelManager models,
                AIModelTrainingContributionProcessor contributions,
                AIModelTrainingProgressionProcessor progression,
                string specializationId)
            {
                Identity = identity;
                Context = context;
                Clock = clock;
                Catalog = catalog;
                Models = models;
                Contributions = contributions;
                Progression = progression;
                SpecializationId = specializationId;
            }
        }

        private sealed class MutableContext
        {
            public PlayerCompanyContextResult Current { get; set; }
        }

        private sealed class MutableClock
        {
            public AIModelGameDate Date { get; set; }
        }

        private sealed class StaticPrerequisites : IAIResearchPrerequisiteProvider
        {
            public bool IsAvailable => true;
            public AIResearchPrerequisiteStatus GetNodeStatus(string researchNodeId) =>
                AIResearchPrerequisiteStatus.Completed;
        }

        private sealed class FixedCapacityModifier : IAIModelComputeCapacityModifier
        {
            private readonly decimal _delta;

            public string Id { get; }

            public FixedCapacityModifier(string id, decimal delta)
            {
                Id = id;
                _delta = delta;
            }

            public decimal GetCapacityDelta(PlayerCompanyContextResult context) => _delta;
        }

        private sealed class ThrowingCapacityModifier : IAIModelComputeCapacityModifier
        {
            public string Id => "compute-throws";

            public decimal GetCapacityDelta(PlayerCompanyContextResult context)
            {
                throw new InvalidOperationException("test failure");
            }
        }

        private sealed class FixedMetricProvider : IAIModelEvaluationMetricProvider
        {
            private readonly IReadOnlyDictionary<string, decimal> _metrics;

            public FixedMetricProvider(IReadOnlyDictionary<string, decimal> metrics)
            {
                _metrics = metrics;
            }

            public bool TryGetMetric(
                string criterionId,
                AIModel model,
                AIModelTrainingProject project,
                IReadOnlyList<AIModelConsumedContribution> contributions,
                out decimal metric,
                out string error)
            {
                error = null;
                return _metrics.TryGetValue(criterionId, out metric);
            }

        }

        private sealed class FixedAutomaticAllocationPolicy :
            IAIModelAutomaticWorkAllocationPolicy
        {
            public string Id => "ai-model-allocation.test";
            public int Version => 1;
            private readonly IReadOnlyList<AIModelAutomaticWorkAllocationDecision> _decisions;

            public FixedAutomaticAllocationPolicy(
                IEnumerable<AIModelAutomaticWorkAllocationDecision> decisions)
            {
                _decisions = Array.AsReadOnly(decisions.ToArray());
            }

            public AIModelAutomaticWorkAllocationResult Evaluate(
                AIModelAutomaticWorkAllocationInput input)
            {
                return AIModelAutomaticWorkAllocationResult.Success(
                    Id,
                    Version,
                    _decisions);
            }
        }
    }
}
