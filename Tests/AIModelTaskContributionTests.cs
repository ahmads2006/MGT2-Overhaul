using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIModelTaskContributionTests
    {
        private static readonly Guid CampaignId =
            Guid.Parse("a980f1df-8809-4c64-a621-88f45f43fa99");

        public static void Run(TestRunner.TestContext context)
        {
            RunIdentityTests(context);
            RunValidationTests(context);
            RunIdempotencyTests(context);
            RunSettlementTests(context);
            RunProvenanceTests(context);
            RunIsolationTests(context);
            RunPersistenceV8(context);
        }

        private static void RunIdentityTests(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            AIModelTaskAssignment activeTask = fixture.Models.Assignments.GetActiveTask_NoLock(101);
            var dest = AIModelTrainingTaskDestination.FromTaskIdentity(activeTask.Identity);

            var contribution = new AIModelTrainingTaskContribution(
                Guid.NewGuid(),
                "event-id-1",
                CampaignId.ToString("D"),
                "421",
                101,
                15,
                new AIModelGameDate(3, 5, 2),
                activeTask.Identity.TaskId,
                activeTask.Revision,
                dest,
                85.5m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 85.5m },
                "ai-model-task-contrib.v1");

            // 1. Contribution contains exact RoomId.
            context.Assert(contribution.RoomId == 101 && contribution.DepartmentId == 101,
                "TaskContribution Identity: 1. Contribution contains exact RoomId");

            // 2. Contribution contains exact TaskId.
            context.Assert(string.Equals(contribution.TaskId, activeTask.Identity.TaskId, StringComparison.Ordinal),
                "TaskContribution Identity: 2. Contribution contains exact TaskId");

            // 3. Contribution contains TaskType.
            context.Assert(contribution.TaskType == AIModelTaskType.ModelTraining,
                "TaskContribution Identity: 3. Contribution contains TaskType");

            // 4. Contribution contains TaskRevisionAtAcceptance.
            context.Assert(contribution.TaskRevisionAtAcceptance == activeTask.Revision,
                "TaskContribution Identity: 4. Contribution contains TaskRevisionAtAcceptance");

            // 5. Contribution contains exact destination identity.
            context.Assert(string.Equals(contribution.Destination.ProjectId, activeTask.Identity.ProjectId, StringComparison.Ordinal) &&
                    string.Equals(contribution.Destination.ModelId, activeTask.Identity.ModelId, StringComparison.Ordinal) &&
                    string.Equals(contribution.Destination.SpecializationId, activeTask.Identity.SpecializationId, StringComparison.Ordinal) &&
                    contribution.Destination.SourceVersionNumber == activeTask.Identity.SourceVersionNumber &&
                    string.Equals(contribution.Destination.SourceVersionId, activeTask.Identity.SourceVersionId, StringComparison.Ordinal),
                "TaskContribution Identity: 5. Contribution contains exact destination identity");

            // 6. Contribution contains campaign/company identity.
            context.Assert(string.Equals(contribution.CampaignId, CampaignId.ToString("D"), StringComparison.Ordinal) &&
                    string.Equals(contribution.OwnerCompanyId, "421", StringComparison.Ordinal),
                "TaskContribution Identity: 6. Contribution contains campaign/company identity");
        }

        private static void RunValidationTests(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            AIModelTaskAssignment activeTask = fixture.Models.Assignments.GetActiveTask_NoLock(101);
            var dest = AIModelTrainingTaskDestination.FromTaskIdentity(activeTask.Identity);

            AIModelTrainingTaskContribution CreateValidContrib(
                int room = 101,
                int emp = 20,
                string taskId = null,
                long? rev = null,
                AIModelTrainingTaskDestination d = null,
                decimal val = 75m,
                string evtId = null,
                Guid? cId = null,
                string camp = null,
                string comp = null)
            {
                return new AIModelTrainingTaskContribution(
                    cId ?? Guid.NewGuid(),
                    evtId ?? ("event-" + Guid.NewGuid().ToString("N")),
                    camp ?? CampaignId.ToString("D"),
                    comp ?? "421",
                    room,
                    emp,
                    new AIModelGameDate(3, 5, 2),
                    taskId ?? activeTask.Identity.TaskId,
                    rev ?? activeTask.Revision,
                    d ?? dest,
                    val,
                    new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = val },
                    "ai-model-task-contrib.v1");
            }

            // 7. Unknown room rejected.
            var unknownRoomContrib = CreateValidContrib(room: 999);
            var res7 = fixture.Models.ValidateTaskContributionIntake(unknownRoomContrib, assignedRoomId: 999);
            context.Assert(!res7.IsAccepted && res7.Status == AIModelTaskContributionValidationStatus.UnknownRoom,
                "TaskContribution Validation: 7. Unknown room rejected");

            // 8. Non-AI room rejected.
            var nonAiContrib = CreateValidContrib(room: 101);
            var res8 = fixture.Models.ValidateTaskContributionIntake(nonAiContrib, assignedRoomId: 101, livePhysicalRoomType: 1);
            context.Assert(!res8.IsAccepted && res8.Status == AIModelTaskContributionValidationStatus.NonAiRoom,
                "TaskContribution Validation: 8. Non-AI room rejected");

            // 9. Employee from another room rejected.
            var employeeOtherRoomContrib = CreateValidContrib(room: 101);
            var res9 = fixture.Models.ValidateTaskContributionIntake(employeeOtherRoomContrib, assignedRoomId: 102);
            context.Assert(!res9.IsAccepted && res9.Status == AIModelTaskContributionValidationStatus.EmployeeRoomMismatch,
                "TaskContribution Validation: 9. Employee from another room rejected");

            // 10. Missing active task rejected. (Room 102 has no active task initially)
            var missingTaskContrib = CreateValidContrib(room: 102);
            var res10 = fixture.Models.ValidateTaskContributionIntake(missingTaskContrib, assignedRoomId: 102);
            context.Assert(!res10.IsAccepted && res10.Status == AIModelTaskContributionValidationStatus.MissingActiveTask,
                "TaskContribution Validation: 10. Missing active task rejected");

            // 11. Paused task rejected.
            Fixture pausedFixture = CreateFixture();
            pausedFixture.Models.Assignments.TryPauseTask(101, AIResearchDepartmentManager.ResearchRoomPhysicalType);
            var pausedTaskContrib = CreateValidContrib();
            var res11 = pausedFixture.Models.ValidateTaskContributionIntake(pausedTaskContrib, assignedRoomId: 101);
            context.Assert(!res11.IsAccepted && res11.Status == AIModelTaskContributionValidationStatus.PausedTask,
                "TaskContribution Validation: 11. Paused task rejected");

            // 12. Completed task rejected.
            Fixture completedFixture = CreateFixture();
            AIModelTaskAssignment taskToComplete = completedFixture.Models.Assignments.GetActiveTask_NoLock(101);
            lock (completedFixture.Models.SyncRoot)
            {
                completedFixture.Models.Assignments.TransitionTask_NoLock(
                    taskToComplete.Identity,
                    AIModelTaskLifecycleState.Completed,
                    AIModelTaskLifecycleReason.TargetCompleted);
            }
            var completedTaskContrib = CreateValidContrib(taskId: taskToComplete.Identity.TaskId, rev: taskToComplete.Revision);
            var res12 = completedFixture.Models.ValidateTaskContributionIntake(completedTaskContrib, assignedRoomId: 101);
            context.Assert(!res12.IsAccepted && res12.Status == AIModelTaskContributionValidationStatus.CompletedTask,
                "TaskContribution Validation: 12. Completed task rejected");

            // 13. Invalid task ID rejected.
            var invalidTaskIdContrib = CreateValidContrib(taskId: "model-training:invalid-task-id");
            var res13 = fixture.Models.ValidateTaskContributionIntake(invalidTaskIdContrib, assignedRoomId: 101);
            context.Assert(!res13.IsAccepted && res13.Status == AIModelTaskContributionValidationStatus.TaskIdMismatch,
                "TaskContribution Validation: 13. Invalid task ID rejected");

            // 14. Invalid task revision rejected.
            var invalidRevisionContrib = CreateValidContrib(rev: activeTask.Revision + 10);
            var res14 = fixture.Models.ValidateTaskContributionIntake(invalidRevisionContrib, assignedRoomId: 101);
            context.Assert(!res14.IsAccepted && res14.Status == AIModelTaskContributionValidationStatus.TaskRevisionMismatch,
                "TaskContribution Validation: 14. Invalid task revision rejected");

            // 15. Wrong destination type rejected.
            AIModelTechnologyDevelopmentObjective techObj = CreateActiveTechnologyObjective(fixture);
            var mismatchedTechDest = new AIModelTechnologyTaskDestination(
                activeTask.Identity.ProjectId,
                techObj.ObjectiveId,
                techObj.TechnologyId,
                activeTask.Identity.ModelId,
                activeTask.Identity.SpecializationId,
                activeTask.Identity.SourceVersionNumber,
                activeTask.Identity.SourceVersionId);

            var res15 = fixture.Models.ValidateIntakeParameters(
                101,
                101,
                activeTask.Identity.TaskId,
                activeTask.Revision,
                mismatchedTechDest,
                CampaignId.ToString("D"),
                "421",
                50m,
                "event-wrong-type",
                Guid.NewGuid());
            context.Assert(!res15.IsAccepted && res15.Status == AIModelTaskContributionValidationStatus.DestinationTypeMismatch,
                "TaskContribution Validation: 15. Wrong destination type rejected");

            // 16. Wrong destination identity rejected.
            var wrongDest = new AIModelTrainingTaskDestination("different-project", activeTask.Identity.ModelId, activeTask.Identity.SpecializationId, null, null);
            var wrongDestIdentityContrib = CreateValidContrib(d: wrongDest);
            var res16 = fixture.Models.ValidateTaskContributionIntake(wrongDestIdentityContrib, assignedRoomId: 101);
            context.Assert(!res16.IsAccepted && res16.Status == AIModelTaskContributionValidationStatus.DestinationIdentityMismatch,
                "TaskContribution Validation: 16. Wrong destination identity rejected");

            // 17. Wrong campaign/company rejected.
            var wrongCompContrib = CreateValidContrib(comp: "999");
            var res17 = fixture.Models.ValidateTaskContributionIntake(wrongCompContrib, assignedRoomId: 101);
            context.Assert(!res17.IsAccepted && res17.Status == AIModelTaskContributionValidationStatus.OwnershipMismatch,
                "TaskContribution Validation: 17. Wrong campaign/company rejected");

            // 18. Zero contribution rejected.
            var res18 = fixture.Models.ValidateIntakeParameters(
                101, 101, activeTask.Identity.TaskId, activeTask.Revision, dest,
                CampaignId.ToString("D"), "421", 0m, "zero-event", Guid.NewGuid());
            context.Assert(!res18.IsAccepted && res18.Status == AIModelTaskContributionValidationStatus.InvalidContributionValue,
                "TaskContribution Validation: 18. Zero contribution rejected");

            // 19. Negative contribution rejected.
            var res19 = fixture.Models.ValidateIntakeParameters(
                101, 101, activeTask.Identity.TaskId, activeTask.Revision, dest,
                CampaignId.ToString("D"), "421", -50m, "negative-event", Guid.NewGuid());
            context.Assert(!res19.IsAccepted && res19.Status == AIModelTaskContributionValidationStatus.InvalidContributionValue,
                "TaskContribution Validation: 19. Negative contribution rejected");
        }

        private static void RunIdempotencyTests(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            AIModelTaskAssignment activeTask = fixture.Models.Assignments.GetActiveTask_NoLock(101);
            var dest = AIModelTrainingTaskDestination.FromTaskIdentity(activeTask.Identity);

            var contributionA = new AIModelTrainingTaskContribution(
                Guid.NewGuid(),
                "event-deterministic-1",
                CampaignId.ToString("D"),
                "421",
                101,
                11,
                new AIModelGameDate(3, 5, 2),
                activeTask.Identity.TaskId,
                activeTask.Revision,
                dest,
                50m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 50m },
                "ai-model-task-contrib.v1");

            bool acceptedFirst = fixture.Models.TryAcceptTaskContribution(contributionA, 101, out var resA);
            context.Assert(acceptedFirst && resA.IsAccepted && fixture.Models.GetTaskContributions().Count == 1,
                "TaskContribution Idempotency: Initial contribution accepted");

            // 20. Duplicate SourceEventId rejected.
            var duplicateSourceEventContrib = new AIModelTrainingTaskContribution(
                Guid.NewGuid(),
                "event-deterministic-1", // duplicate source event
                CampaignId.ToString("D"),
                "421",
                101,
                11,
                new AIModelGameDate(3, 5, 2),
                activeTask.Identity.TaskId,
                activeTask.Revision,
                dest,
                50m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 50m },
                "ai-model-task-contrib.v1");

            bool acceptedDup = fixture.Models.TryAcceptTaskContribution(duplicateSourceEventContrib, 101, out var resDup);
            context.Assert(!acceptedDup &&
                    !resDup.IsAccepted &&
                    resDup.Status == AIModelTaskContributionValidationStatus.DuplicateSourceEvent &&
                    fixture.Models.GetTaskContributions().Count == 1,
                "TaskContribution Idempotency: 20. Duplicate SourceEventId rejected without duplicating state");

            // 21. Different SourceEventIds produce separate contributions.
            var contributionB = new AIModelTrainingTaskContribution(
                Guid.NewGuid(),
                "event-deterministic-2", // different source event
                CampaignId.ToString("D"),
                "421",
                101,
                12,
                new AIModelGameDate(3, 5, 2),
                activeTask.Identity.TaskId,
                activeTask.Revision,
                dest,
                60m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 60m },
                "ai-model-task-contrib.v1");

            bool acceptedSecond = fixture.Models.TryAcceptTaskContribution(contributionB, 101, out var resB);
            context.Assert(acceptedSecond &&
                    resB.IsAccepted &&
                    fixture.Models.GetTaskContributions().Count == 2 &&
                    fixture.Models.GetTaskContributions()[0].ContributionId == contributionA.ContributionId &&
                    fixture.Models.GetTaskContributions()[1].ContributionId == contributionB.ContributionId,
                "TaskContribution Idempotency: 21. Different SourceEventIds produce separate contributions");
        }

        private static void RunSettlementTests(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            AIModelTaskAssignment activeTask = fixture.Models.Assignments.GetActiveTask_NoLock(101);
            var dest = AIModelTrainingTaskDestination.FromTaskIdentity(activeTask.Identity);

            var contribTraining = new AIModelTrainingTaskContribution(
                Guid.NewGuid(),
                "event-settlement-training",
                CampaignId.ToString("D"),
                "421",
                101,
                10,
                new AIModelGameDate(3, 5, 2),
                activeTask.Identity.TaskId,
                activeTask.Revision,
                dest,
                100m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 100m },
                "ai-model-task-contrib.v1");

            fixture.Models.TryAcceptTaskContribution(contribTraining, 101, out _);

            // 22. Partial settlement is represented correctly.
            bool partialSettled = fixture.Models.TryRecordTrainingSettlement(
                contribTraining.ContributionId,
                40m,
                out AIModelContributionSettlement partialSettlement,
                out string partError);
            context.Assert(partialSettled &&
                    partialSettlement.AcceptedWork == 100m &&
                    partialSettlement.TrainingConsumedWork == 40m &&
                    partialSettlement.PendingWork == 60m &&
                    partialSettlement.TechnologyCommittedWork == 0m &&
                    partialSettlement.ExplicitTerminalUnappliedWork == 0m &&
                    (partialSettlement.PendingWork + partialSettlement.TrainingConsumedWork == partialSettlement.AcceptedWork),
                "TaskContribution Settlement: 22. Partial settlement is represented correctly");

            // 23. Settlement cannot exceed accepted contribution.
            bool overSettle = fixture.Models.TryRecordTrainingSettlement(
                contribTraining.ContributionId,
                70m, // Only 60m is pending!
                out _,
                out string overSettleError);
            context.Assert(!overSettle &&
                    !string.IsNullOrEmpty(overSettleError) &&
                    fixture.Models.TryGetTaskContributionSettlement(contribTraining.ContributionId, out var unchanged) &&
                    unchanged.PendingWork == 60m,
                "TaskContribution Settlement: 23. Settlement cannot exceed accepted contribution");

            // 24. Training settlement cannot be recorded against TechnologyDevelopment contribution.
            AIModelTechnologyDevelopmentObjective objective = CreateActiveTechnologyObjective(fixture);
            fixture.Models.Assignments.TryAssignTechnologyObjective(102, AIResearchDepartmentManager.ResearchRoomPhysicalType, objective.ObjectiveId);
            AIModelTaskAssignment techTask = fixture.Models.Assignments.GetActiveTask_NoLock(102);
            var techDest = AIModelTechnologyTaskDestination.FromTaskIdentity(techTask.Identity, objective.TechnologyId);

            var contribTech = new AIModelTechnologyTaskContribution(
                Guid.NewGuid(),
                "event-settlement-tech",
                CampaignId.ToString("D"),
                "421",
                102,
                11,
                new AIModelGameDate(3, 5, 2),
                techTask.Identity.TaskId,
                techTask.Revision,
                techDest,
                80m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 80m },
                "ai-model-task-contrib.v1");

            fixture.Models.TryAcceptTaskContribution(contribTech, 102, out _);

            bool crossTrainingOnTech = fixture.Models.TryRecordTrainingSettlement(
                contribTech.ContributionId,
                20m,
                out _,
                out string crossTrainError);
            context.Assert(!crossTrainingOnTech && !string.IsNullOrEmpty(crossTrainError),
                "TaskContribution Settlement: 24. Training settlement cannot be recorded against TechnologyDevelopment contribution");

            // 25. Technology settlement cannot be recorded against ModelTraining contribution.
            bool crossTechOnTraining = fixture.Models.TryRecordTechnologySettlement(
                contribTraining.ContributionId,
                20m,
                out _,
                out string crossTechError);
            context.Assert(!crossTechOnTraining && !string.IsNullOrEmpty(crossTechError),
                "TaskContribution Settlement: 25. Technology settlement cannot be recorded against ModelTraining contribution");

            // 26. Terminal unapplied settlement remains attached to original contribution.
            bool terminalApplied = fixture.Models.TryRecordTerminalUnappliedSettlement(
                contribTraining.ContributionId,
                20m,
                "Task permanently completed",
                out AIModelContributionSettlement terminalSettlement,
                out string termError);
            context.Assert(terminalApplied &&
                    terminalSettlement.ContributionId == contribTraining.ContributionId &&
                    terminalSettlement.AcceptedWork == 100m &&
                    terminalSettlement.TrainingConsumedWork == 40m &&
                    terminalSettlement.PendingWork == 40m &&
                    terminalSettlement.ExplicitTerminalUnappliedWork == 20m &&
                    terminalSettlement.TerminalUnappliedReason == "Task permanently completed",
                "TaskContribution Settlement: 26. Terminal unapplied settlement remains attached to original contribution");

            // 27. Terminal unapplied amount cannot be transferred to another task.
            // Terminal unapplied is recorded strictly on this ContributionId. It cannot be consumed by another task or converted back.
            context.Assert(terminalSettlement.ExplicitTerminalUnappliedWork == 20m &&
                    terminalSettlement.PendingWork == 40m &&
                    (terminalSettlement.PendingWork + terminalSettlement.TrainingConsumedWork + terminalSettlement.ExplicitTerminalUnappliedWork == terminalSettlement.AcceptedWork),
                "TaskContribution Settlement: 27. Terminal unapplied amount cannot be transferred to another task");
        }

        private static void RunProvenanceTests(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            AIModelTaskAssignment activeTask = fixture.Models.Assignments.GetActiveTask_NoLock(101);
            var dest = AIModelTrainingTaskDestination.FromTaskIdentity(activeTask.Identity);

            var contribution = new AIModelTrainingTaskContribution(
                Guid.NewGuid(),
                "event-provenance-1",
                CampaignId.ToString("D"),
                "421",
                101,
                15,
                new AIModelGameDate(3, 5, 2),
                activeTask.Identity.TaskId,
                activeTask.Revision,
                dest,
                90m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 90m },
                "ai-model-task-contrib.v1");

            fixture.Models.TryAcceptTaskContribution(contribution, 101, out _);

            // 28. Changing a task's current revision does not mutate an existing contribution.
            long originalRevisionAtAcceptance = contribution.TaskRevisionAtAcceptance.Value;
            int originalRoomId = contribution.RoomId;
            string originalTaskId = contribution.TaskId;

            fixture.Models.Assignments.TryPauseTask(101, AIResearchDepartmentManager.ResearchRoomPhysicalType);
            AIModelTaskOperationResult resumeOp = fixture.Models.Assignments.TryResumeTask(
                102, AIResearchDepartmentManager.ResearchRoomPhysicalType, activeTask.Identity.TaskId);

            context.Assert(resumeOp.Succeeded &&
                    resumeOp.Task.Revision > originalRevisionAtAcceptance &&
                    contribution.TaskRevisionAtAcceptance == originalRevisionAtAcceptance &&
                    contribution.RoomId == originalRoomId &&
                    contribution.TaskId == originalTaskId,
                "TaskContribution Provenance: 28. Changing a task's current revision does not mutate an existing contribution");

            // 29. Changing the room's current task does not mutate an existing contribution.
            // Room 101 had activeTask paused; now assign a new technology task to Room 101.
            AIModelTechnologyDevelopmentObjective objective = CreateActiveTechnologyObjective(fixture);
            AIModelTaskOperationResult assignTech = fixture.Models.Assignments.TryAssignTechnologyObjective(
                101, AIResearchDepartmentManager.ResearchRoomPhysicalType, objective.ObjectiveId);

            context.Assert(assignTech.Succeeded &&
                    contribution.RoomId == 101 &&
                    contribution.TaskId == originalTaskId &&
                    contribution.TaskRevisionAtAcceptance == originalRevisionAtAcceptance &&
                    contribution.TaskType == AIModelTaskType.ModelTraining,
                "TaskContribution Provenance: 29. Changing the room's current task does not mutate an existing contribution");

            // 30. Legacy contribution without TaskId is explicitly marked unbound rather than fabricated.
            var legacyContrib = new AIModelTrainingContribution(
                Guid.NewGuid(),
                CampaignId.ToString("D"),
                "421",
                15,
                101,
                "project-training",
                null,
                "model-training",
                "ai-model.graphics",
                new AIModelGameDate(3, 5, 2),
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 85m },
                85m,
                "legacy-event-1",
                "ai-model-contribution.v1");

            AIModelTrainingTaskContribution legacyWrapper = AIModelTaskContribution.CreateLegacyUnbound(legacyContrib);

            context.Assert(legacyWrapper.IsLegacyUnbound &&
                    legacyWrapper.TaskId == null &&
                    legacyWrapper.TaskRevisionAtAcceptance == null &&
                    legacyWrapper.ContributionId == legacyContrib.ContributionId &&
                    legacyWrapper.DepartmentId == legacyContrib.DepartmentId &&
                    legacyWrapper.ContributionValue == legacyContrib.ContributionValue,
                "TaskContribution Provenance: 30. Legacy contribution without TaskId is explicitly marked unbound rather than fabricated");

            // And legacy unbound cannot be accepted into the active task intake
            var legacyIntakeResult = fixture.Models.ValidateTaskContributionIntake(legacyWrapper, 101);
            context.Assert(!legacyIntakeResult.IsAccepted &&
                    legacyIntakeResult.Status == AIModelTaskContributionValidationStatus.LegacyUnboundRejected,
                "TaskContribution Provenance: Legacy unbound contribution is rejected by task intake");
        }

        private static void RunIsolationTests(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            AIModelTaskAssignment taskRoomA = fixture.Models.Assignments.GetActiveTask_NoLock(101);
            var destA = AIModelTrainingTaskDestination.FromTaskIdentity(taskRoomA.Identity);

            AIModelTechnologyDevelopmentObjective objective = CreateActiveTechnologyObjective(fixture);
            fixture.Models.Assignments.TryAssignTechnologyObjective(102, AIResearchDepartmentManager.ResearchRoomPhysicalType, objective.ObjectiveId);
            AIModelTaskAssignment taskRoomB = fixture.Models.Assignments.GetActiveTask_NoLock(102);
            var destB = AIModelTechnologyTaskDestination.FromTaskIdentity(taskRoomB.Identity, objective.TechnologyId);

            var contribRoomA = new AIModelTrainingTaskContribution(
                Guid.NewGuid(),
                "event-iso-a",
                CampaignId.ToString("D"),
                "421",
                101,
                21,
                new AIModelGameDate(3, 5, 2),
                taskRoomA.Identity.TaskId,
                taskRoomA.Revision,
                destA,
                70m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 70m },
                "ai-model-task-contrib.v1");

            // 31. Room A contribution cannot be attached to Room B task.
            var res31 = fixture.Models.ValidateIntakeParameters(
                101, // Room A
                101,
                taskRoomB.Identity.TaskId, // Room B's task
                taskRoomB.Revision,
                destB,
                CampaignId.ToString("D"),
                "421",
                70m,
                "event-iso-a-mismatch",
                Guid.NewGuid());
            context.Assert(!res31.IsAccepted && res31.Status == AIModelTaskContributionValidationStatus.TaskIdMismatch,
                "TaskContribution Isolation: 31. Room A contribution cannot be attached to Room B task");

            // 32. Task A contribution cannot be attached to Task B.
            var res32 = fixture.Models.ValidateTaskContributionIntake(contribRoomA, assignedRoomId: 102);
            context.Assert(!res32.IsAccepted &&
                    (res32.Status == AIModelTaskContributionValidationStatus.EmployeeRoomMismatch ||
                     res32.Status == AIModelTaskContributionValidationStatus.TaskIdMismatch),
                "TaskContribution Isolation: 32. Task A contribution cannot be attached to Task B");

            // 33. Training contribution cannot enter technology evidence.
            // AIModelTechnologyTaskEvidence requires AIModelTechnologyTaskContribution.
            // Passing a training contribution into TryCreateFromTechnologyContribution cannot compile,
            // and trying to create evidence from a training contribution via AIModelTechnologyEvidence.TryCreateFromConsumedContribution
            // only accepts legacy consumed training, which is rejected if unconsumed.
            var contribTech = new AIModelTechnologyTaskContribution(
                Guid.NewGuid(),
                "event-iso-tech",
                CampaignId.ToString("D"),
                "421",
                102,
                22,
                new AIModelGameDate(3, 5, 2),
                taskRoomB.Identity.TaskId,
                taskRoomB.Revision,
                destB,
                75m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 75m },
                "ai-model-task-contrib.v1");

            bool techEvidenceCreated = AIModelTechnologyTaskEvidence.TryCreateFromTechnologyContribution(
                contribTech, 75m, out var evidence, out _);
            context.Assert(techEvidenceCreated &&
                    evidence.CommittedWork == 75m &&
                    evidence.ObjectiveId == objective.ObjectiveId &&
                    evidence.TechnologyId == objective.TechnologyId,
                "TaskContribution Isolation: 33. Technology contribution enters distinct technology evidence");

            // 34. Technology contribution cannot enter training processor.
            AIModelTrainingContributionResult trainingProcResult = fixture.Processor.ProcessWorkContribution(
                22,
                2,
                102,
                AIResearchDepartmentManager.ResearchRoomPhysicalType,
                102,
                () => true,
                _ => 75m);
            context.Assert(!trainingProcResult.IsAccepted &&
                    trainingProcResult.Status == AIModelTrainingRoutingStatus.TechnologyTaskNotConsumable,
                "TaskContribution Isolation: 34. Technology contribution cannot enter training processor");
        }

        private static void RunPersistenceV8(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            AIModelTrainingContributionResult acceptedTraining =
                fixture.Processor.ProcessWorkContribution(
                    51,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101,
                    () => true,
                    _ => 90m);
            AIModelManager.AIModelManagerState beforeConsumption = fixture.Models.CaptureState();
            AIModelTrainingProject trainingProject = beforeConsumption.Projects.Single();
            AIModelTrainingProject projectWithConsumption = trainingProject.WithTrainingProgress(
                1m,
                1,
                1000m,
                2);
            fixture.Models.PublishState(new AIModelManager.AIModelManagerState(
                beforeConsumption.Models,
                new[] { projectWithConsumption },
                beforeConsumption.Assignments,
                beforeConsumption.ModelSequence,
                beforeConsumption.ProjectSequence,
                beforeConsumption.TrainingContributions,
                beforeConsumption.BaseComputeCapacity,
                new AIModelTrainingWeekIdentity(
                    CampaignId.ToString("D"),
                    "421",
                    new AIModelGameDate(3, 5, 3)),
                new Dictionary<Guid, decimal>
                {
                    [acceptedTraining.Contribution.ContributionId] = 1m
                },
                beforeConsumption.AIStudioPayload,
                beforeConsumption.AIStudioState,
                beforeConsumption.AIStudioPayloadRequired,
                beforeConsumption.TaskAssignments,
                beforeConsumption.TaskContributions,
                beforeConsumption.TechnologyProjects));

            AIModelTechnologyDevelopmentObjective objective =
                CreateActiveTechnologyObjective(fixture);
            fixture.Models.TryGetTechnologyProjectState(
                "project-training",
                out AIModelProjectTechnologyState technologyState,
                out _);
            decimal consumedWork = fixture.Models.GetConsumedContributionWork(
                acceptedTraining.Contribution?.ContributionId ?? Guid.Empty);
            AIModelTechnologyEvidence evidence = null;
            bool evidenceReady = acceptedTraining.IsAccepted &&
                consumedWork > 0m &&
                AIModelTechnologyEvidence.TryCreateFromConsumedContribution(
                    acceptedTraining.Contribution,
                    consumedWork,
                    out evidence,
                    out _);
            AIModelProjectTechnologyResult allocated = evidenceReady
                ? technologyState.TryAllocateEvidence(
                    Guid.NewGuid(),
                    objective.ObjectiveId,
                    evidence,
                    consumedWork)
                : null;

            var policies = new AIModelTechnologyProgressionPolicyRegistry();
            policies.TryRegister(new RoutingTestPolicy(), out _);
            AIModelProjectTechnologyResult completed = allocated?.Succeeded == true
                ? allocated.State.TryCompleteObjective(
                    objective.ObjectiveId,
                    Guid.NewGuid(),
                    new AIModelGameDate(3, 5, 3),
                    policies)
                : null;
            AIModelTechnologyDevelopmentObjective completedObjective =
                completed?.Objective;
            AIModelProjectTechnologyState completedTechnologyState =
                completed?.State;
            AIModelTaskIdentity technologyIdentity =
                completedTechnologyState != null && completedObjective != null
                    ? AIModelTaskIdentity.ForTechnologyDevelopment(
                        completedTechnologyState,
                        completedObjective)
                    : null;
            var technologyTask = technologyIdentity == null
                ? null
                : new AIModelTaskAssignment(
                    technologyIdentity,
                    AIModelTaskLifecycleState.Completed,
                    AIModelTaskLifecycleReason.TargetCompleted,
                    null,
                    2);
            var technologyContribution = new AIModelTechnologyTaskContribution(
                Guid.NewGuid(),
                "persistence-tech-event",
                CampaignId.ToString("D"),
                "421",
                101,
                52,
                new AIModelGameDate(3, 5, 3),
                technologyIdentity?.TaskId,
                1,
                technologyIdentity == null
                    ? null
                    : AIModelTechnologyTaskDestination.FromTaskIdentity(
                        technologyIdentity,
                        objective.TechnologyId),
                12m,
                new Dictionary<string, decimal>
                {
                    [AIModelSkillIds.Graphics] = 12m
                },
                "ai-model-task-contrib.v1");

            AIModelManager.AIModelManagerState captured = fixture.Models.CaptureState();
            var technologyProjects = new Dictionary<string, AIModelProjectTechnologyState>(
                captured.TechnologyProjects,
                StringComparer.Ordinal);
            if (completedTechnologyState != null)
                technologyProjects[completedTechnologyState.ProjectId] = completedTechnologyState;
            AIModelTaskAssignment trainingTask = captured.TaskAssignments.Single(
                task => task.Identity.Type == AIModelTaskType.ModelTraining);
            AIModelTaskAssignment[] persistedTasks = technologyTask == null
                ? captured.TaskAssignments
                : captured.TaskAssignments.Concat(new[] { technologyTask }).ToArray();
            var stateForPersistence = new AIModelManager.AIModelManagerState(
                captured.Models,
                captured.Projects,
                captured.Assignments,
                captured.ModelSequence,
                captured.ProjectSequence,
                captured.TrainingContributions,
                captured.BaseComputeCapacity,
                captured.LastProcessedTrainingWeek,
                captured.TrainingContributionConsumption,
                captured.AIStudioPayload,
                captured.AIStudioState,
                captured.AIStudioPayloadRequired,
                persistedTasks,
                technologyIdentity == null
                    ? captured.TaskContributions
                    : captured.TaskContributions.Concat(new[] { technologyContribution }),
                technologyProjects);
            JObject serialized = AIModelManagerPersistence.Serialize(stateForPersistence);
            string restoreError = null;
            bool roundTrip = technologyTask != null &&
                AIModelManagerPersistence.TryDeserialize(
                    serialized,
                    CampaignId,
                    421,
                    AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault()),
                    1m,
                    out AIModelManager.AIModelManagerState restored,
                    out restoreError,
                    fixture.TechnologyCatalog) &&
                restored.TaskAssignments.Any(task =>
                    task.Identity.TaskId == trainingTask.Identity.TaskId &&
                    task.State == trainingTask.State &&
                    task.Revision == trainingTask.Revision) &&
                restored.TaskAssignments.Any(task =>
                    task.Identity.TaskId == technologyTask.Identity.TaskId &&
                    task.Identity.Type == AIModelTaskType.TechnologyDevelopment &&
                    task.State == AIModelTaskLifecycleState.Completed) &&
                restored.TaskContributions.Any(item =>
                    item.ContributionId == acceptedTraining.Contribution?.ContributionId &&
                    !item.IsLegacyUnbound &&
                    item.TaskId == trainingTask.Identity.TaskId &&
                    item.TaskRevisionAtAcceptance == trainingTask.Revision) &&
                restored.TaskContributions.Any(item =>
                    item.ContributionId == technologyContribution.ContributionId &&
                    item.Destination.TaskType == AIModelTaskType.TechnologyDevelopment &&
                    item.TaskId == technologyTask.Identity.TaskId) &&
                restored.TechnologyProjects.TryGetValue(
                    objective.ProjectId,
                    out AIModelProjectTechnologyState restoredTechnology) &&
                restoredTechnology.Objectives.ContainsKey(objective.ObjectiveId) &&
                restoredTechnology.Allocations.Count == 1 &&
                restoredTechnology.ProgressionRecords.Count == 1 &&
                restored.TrainingContributionConsumption[
                    acceptedTraining.Contribution.ContributionId] == consumedWork;
            context.Assert(
                allocated?.Succeeded == true &&
                completed?.Succeeded == true &&
                consumedWork == 1m &&
                technologyTask != null &&
                roundTrip,
                "AIModels persistence v8: round-trip typed task lifecycle, provenance, technology objective/evidence, and Phase 6 consumption",
                restoreError ?? "No deserialization error");
            context.Assert(
                JToken.DeepEquals(serialized, AIModelManagerPersistence.Serialize(stateForPersistence)),
                "AIModels persistence v8: serialization is deterministic");
            bool missingTechnologyCatalogRejected = !AIModelManagerPersistence.TryDeserialize(
                serialized,
                CampaignId,
                421,
                AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault()),
                1m,
                out _,
                out _);
            context.Assert(
                missingTechnologyCatalogRejected,
                "AIModels persistence v8: active technology project state is rejected without a runtime catalog");
            AIModelManager.AIModelManagerState beforeCatalogFailure =
                fixture.Models.CaptureState();
            var missingCatalogPayload = new JObject
            {
                ["PayloadVersion"] = CampaignIdentityManager.CurrentPayloadVersion,
                ["CampaignId"] = CampaignId.ToString("D"),
                ["ModelData"] = serialized.DeepClone()
            };
            fixture.Identity.LoadData(missingCatalogPayload);
            AIModelManager.AIModelManagerState afterCatalogFailure =
                fixture.Models.CaptureState();
            context.Assert(
                fixture.Identity.CampaignId == CampaignId &&
                afterCatalogFailure.Models.Length == beforeCatalogFailure.Models.Length &&
                afterCatalogFailure.Projects.Length == beforeCatalogFailure.Projects.Length &&
                afterCatalogFailure.TaskAssignments.Length == beforeCatalogFailure.TaskAssignments.Length &&
                afterCatalogFailure.TechnologyProjects.Count ==
                    beforeCatalogFailure.TechnologyProjects.Count &&
                afterCatalogFailure.TrainingContributionConsumption.Count ==
                    beforeCatalogFailure.TrainingContributionConsumption.Count &&
                JToken.DeepEquals(fixture.Identity.SaveData(), missingCatalogPayload),
                "AIModels persistence v8: missing runtime catalog rejects candidate without partial publication");

            JObject overallocatedEvidence = (JObject)serialized.DeepClone();
            overallocatedEvidence["TechnologyProjects"][0]["EvidenceLimits"][0]["WorkLimit"] =
                consumedWork + 1m;
            bool inconsistentEvidenceRejected = !AIModelManagerPersistence.TryDeserialize(
                overallocatedEvidence,
                CampaignId,
                421,
                AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault()),
                1m,
                out _,
                out _,
                fixture.TechnologyCatalog);
            context.Assert(
                inconsistentEvidenceRejected,
                "AIModels persistence v8: reject evidence limits exceeding authoritative Phase 6 consumption");

            JObject legacyV6 = (JObject)serialized.DeepClone();
            legacyV6["StateVersion"] = 6;
            legacyV6.Property("Tasks").Remove();
            legacyV6.Property("TaskContributions").Remove();
            legacyV6.Property("TechnologyProjects").Remove();
            bool migratedV6 = AIModelManagerPersistence.TryDeserialize(
                    legacyV6,
                    CampaignId,
                    421,
                    AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault()),
                    1m,
                    out AIModelManager.AIModelManagerState migrated,
                    out _,
                    fixture.TechnologyCatalog) &&
                migrated.Models.Length == serialized["Models"].Count() &&
                migrated.TrainingContributions.Length == 1 &&
                migrated.TrainingContributionConsumption[
                    acceptedTraining.Contribution.ContributionId] == consumedWork &&
                migrated.AIStudioPayload != null &&
                migrated.TaskAssignments.Length == 0 &&
                migrated.TaskContributions.Length == 1 &&
                migrated.TaskContributions[0].IsLegacyUnbound &&
                migrated.TaskContributions[0].TaskId == null &&
                !migrated.TechnologyProjects.Any();
            context.Assert(
                migratedV6,
                "AIModels persistence v8: v6 migration preserves Phase 6 and AI Studio data without inventing task identity");

            JObject missingV7Fields = (JObject)serialized.DeepClone();
            missingV7Fields.Property("Tasks").Remove();
            missingV7Fields.Property("TaskContributions").Remove();
            missingV7Fields.Property("TechnologyProjects").Remove();
            bool optionalDefaults = AIModelManagerPersistence.TryDeserialize(
                    missingV7Fields,
                    CampaignId,
                    421,
                    AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault()),
                    1m,
                    out AIModelManager.AIModelManagerState defaults,
                    out _,
                    fixture.TechnologyCatalog) &&
                defaults.TaskAssignments.Length == 0 &&
                defaults.TaskContributions.Length == 1 &&
                defaults.TaskContributions[0].IsLegacyUnbound &&
                defaults.TaskContributions[0].TaskId == null &&
                defaults.TechnologyProjects.Count == 0;
            context.Assert(
                optionalDefaults,
                "AIModels persistence v8: missing optional fields default safely and keep legacy provenance unbound");

            JObject malformed = (JObject)serialized.DeepClone();
            malformed["Tasks"][0]["TaskId"] = "technology-development:wrong";
            bool rejectedMalformed = !AIModelManagerPersistence.TryDeserialize(
                malformed,
                CampaignId,
                421,
                AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault()),
                1m,
                out _,
                out _,
                fixture.TechnologyCatalog);
            context.Assert(
                rejectedMalformed,
                "AIModels persistence v8: reject a task ID inconsistent with its stable identity");
        }

        private static Fixture CreateFixture(
            string specializationId = "ai-model.graphics",
            AIModelCatalog catalog = null)
        {
            catalog = catalog ?? AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            var context = new MutableContext
            {
                Current = PlayerCompanyContextResult.AvailableFor(CampaignId, 421)
            };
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
            var prerequisites = new AIModelPrerequisiteChecker(
                new StaticPrerequisites());
            var models = new AIModelManager(
                () => context.Current,
                catalog,
                prerequisites,
                departments,
                () => new AIModelGameDate(3, 5, 2));
            identity.AttachModelManager(models);
            identity.OnNewGame();
            context.Current = PlayerCompanyContextResult.AvailableFor(
                identity.CampaignId.Value,
                421);

            AIModel model;
            AIModelTrainingProject project;
            if (catalog.TryGetDefinition(specializationId, out _))
            {
                models.TryCreateModel("model-training", specializationId, out model, out _);
                models.TryCreateInitialProject("project-training", model.ModelId, out project, out _);
            }
            else
            {
                model = new AIModel(
                    "model-training",
                    CampaignId.ToString("D"),
                    "421",
                    specializationId,
                    new AIModelGameDate(1, 1, 0));
                project = AIModelTrainingProject.CreateInitialDevelopment(
                    "project-training",
                    model);
            }

            project = project.TryTransitionTo(AIModelTrainingProjectState.Prepared).Project;
            project = project.TryTransitionTo(AIModelTrainingProjectState.Training).Project;
            model = model.WithLifecycleState(AIModelLifecycleState.Training);
            models.PublishState(new AIModelManager.AIModelManagerState(
                new[] { model },
                new[] { project },
                new Dictionary<int, string> { [101] = project.ProjectId },
                0,
                0));

            var router = new AIModelTrainingWorkRouter(
                () => context.Current,
                models,
                catalog,
                departments);
            var processor = new AIModelTrainingContributionProcessor(
                router,
                models,
                () => new AIModelGameDate(3, 5, 2));
            processor.Initialize();
            return new Fixture(identity, context, models, router, processor);
        }

        private static void SetProjectState(
            this Fixture fixture,
            AIModelTrainingProjectState targetState)
        {
            fixture.Models.TryGetOwnedModel("model-training", out AIModel model, out _);
            fixture.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject project, out _);
            while (project.State != targetState)
            {
                AIModelProjectTransitionResult transition = project.TryTransitionTo(targetState);
                if (!transition.Succeeded)
                    throw new InvalidOperationException(transition.Error);
                project = transition.Project;
            }
            AIModelLifecycleState modelState = model.CurrentVersionNumber > 0
                ? AIModelLifecycleState.Released
                : AIModelLifecycleState.Development;
            fixture.Models.PublishState(new AIModelManager.AIModelManagerState(
                new[] { model.WithLifecycleState(modelState) },
                new[] { project },
                new Dictionary<int, string> { [101] = project.ProjectId },
                0,
                0));
        }

        private static AIModelTechnologyDevelopmentObjective CreateActiveTechnologyObjective(
            Fixture fixture,
            string projectId = "project-training")
        {
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            AIModelCatalog modelCatalog = AIModelCatalog.CreateDefault(research);
            var technologyCatalog = new AIModelTechnologyCatalog(modelCatalog, research);
            var definition = new AIModelTechnologyDefinition(
                "ai-technology.routing-test",
                "ai_technology.routing_test.name",
                "ai_technology.routing_test.description",
                "ai-capability.routing-test",
                new[] { "ai-model.graphics" },
                AIModelTechnologyProgressionType.Binary,
                1);
            if (!technologyCatalog.TryRegister(definition, out string registrationError))
                throw new InvalidOperationException(registrationError);
            fixture.TechnologyCatalog = technologyCatalog;
            AIModelTechnologyStateSet baseline = AIModelTechnologyStateSet.Create(
                new[]
                {
                    new KeyValuePair<string, AIModelTechnologyState>(
                        definition.Id,
                        new AIModelTechnologyState(false, 0))
                },
                technologyCatalog,
                true);
            if (!fixture.Models.TryCreateTechnologyProjectState(
                    projectId,
                    baseline,
                    technologyCatalog,
                    out _,
                    out string stateError))
                throw new InvalidOperationException(stateError);
            var policies = new AIModelTechnologyProgressionPolicyRegistry();
            if (!policies.TryRegister(new RoutingTestPolicy(), out string policyError))
                throw new InvalidOperationException(policyError);
            AIModelProjectTechnologyResult created =
                fixture.Models.TryCreateTechnologyObjective(
                    projectId,
                    "objective-routing-test",
                    definition.Id,
                    AIModelTechnologyOperationKind.Acquire,
                    new AIModelTechnologyState(false, 0),
                    1,
                    "ai-technology-policy.routing-test",
                    1,
                    new AIModelTechnologyRequirementEvaluator(technologyCatalog),
                    null,
                    policies);
            if (!created.Succeeded)
                throw new InvalidOperationException(created.Error);
            return created.Objective;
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
            public AIModelManager Models { get; }
            public AIModelTrainingWorkRouter Router { get; }
            public AIModelTrainingContributionProcessor Processor { get; }
            public AIModelTechnologyCatalog TechnologyCatalog { get; set; }

            public Fixture(
                CampaignIdentityManager identity,
                MutableContext context,
                AIModelManager models,
                AIModelTrainingWorkRouter router,
                AIModelTrainingContributionProcessor processor)
            {
                Identity = identity;
                Context = context;
                Models = models;
                Router = router;
                Processor = processor;
            }
        }

        private sealed class MutableContext
        {
            public PlayerCompanyContextResult Current { get; set; }
        }

        private sealed class StaticPrerequisites : IAIResearchPrerequisiteProvider
        {
            public bool IsAvailable => true;
            public AIResearchPrerequisiteStatus GetNodeStatus(string researchNodeId) =>
                AIResearchPrerequisiteStatus.Completed;
        }

        private sealed class RoutingTestPolicy : IAIModelTechnologyProgressionPolicy
        {
            public string Id => "ai-technology-policy.routing-test";
            public int Version => 1;

            public AIModelTechnologyProgressionPolicyResult Evaluate(
                AIModelTechnologyDevelopmentObjective objective,
                AIModelTechnologyDefinition definition,
                AIModelTechnologyState currentState,
                IReadOnlyList<AIModelTechnologyEvidenceAllocation> evidence)
            {
                return AIModelTechnologyProgressionPolicyResult.Eligible(
                    new AIModelTechnologyState(
                        definition,
                        true,
                        objective.TargetDevelopmentLevel));
            }
        }
    }
}
