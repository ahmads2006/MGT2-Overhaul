using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIModelTechnologyStateTests
    {
        private const string Graphics = "ai-model.graphics";
        private const string BinaryId = "ai-technology.state-binary";
        private const string ProgressiveId = "ai-technology.state-progressive";

        public static void Run(TestRunner.TestContext context)
        {
            StateValidation(context);
            StateSetAvailabilityAndSnapshots(context);
            TechnologySnapshotImmutability(context);
            Transitions(context);
            RequirementEvaluatorIntegration(context);
        }

        private static void StateValidation(TestRunner.TestContext context)
        {
            AIModelTechnologyCatalog catalog = CreateCatalog();
            catalog.TryGetDefinition(BinaryId, out AIModelTechnologyDefinition binary);
            catalog.TryGetDefinition(ProgressiveId, out AIModelTechnologyDefinition progressive);

            var notAcquired = new AIModelTechnologyState(binary, false, 0);
            var acquiredBinary = new AIModelTechnologyState(binary, true, 1);
            var acquiredProgressive = new AIModelTechnologyState(progressive, true, 3);
            context.Assert(!notAcquired.IsAcquired && notAcquired.DevelopmentLevel == 0,
                "AIModelTechnologyState: valid not-acquired state has level zero");
            context.Assert(acquiredBinary.IsAcquired && acquiredBinary.DevelopmentLevel == 1,
                "AIModelTechnologyState: acquired binary state uses canonical level one");
            context.Assert(acquiredProgressive.IsAcquired &&
                    acquiredProgressive.DevelopmentLevel == 3,
                "AIModelTechnologyState: acquired progressive state retains valid level");
            context.Assert(!new AIModelTechnologyState(true, 2).IsValidFor(binary),
                "AIModelTechnologyState: binary state rejects arbitrary development level");
            context.Assert(!new AIModelTechnologyState(true, 5).IsValidFor(progressive),
                "AIModelTechnologyState: progressive state rejects levels above maximum");

            bool negativeRejected = false;
            bool acquiredZeroRejected = false;
            try
            {
                new AIModelTechnologyState(false, -1);
            }
            catch (ArgumentOutOfRangeException)
            {
                negativeRejected = true;
            }
            try
            {
                new AIModelTechnologyState(true, 0);
            }
            catch (ArgumentException)
            {
                acquiredZeroRejected = true;
            }
            context.Assert(negativeRejected && acquiredZeroRejected,
                "AIModelTechnologyState: reject negative and zero acquired levels");
        }

        private static void StateSetAvailabilityAndSnapshots(TestRunner.TestContext context)
        {
            AIModelTechnologyCatalog catalog = CreateCatalog();
            List<KeyValuePair<string, AIModelTechnologyState>> source =
                new List<KeyValuePair<string, AIModelTechnologyState>>
                {
                    Pair(ProgressiveId, new AIModelTechnologyState(true, 2)),
                    Pair(BinaryId, new AIModelTechnologyState(false, 0))
                };
            AIModelTechnologyStateSet complete = AIModelTechnologyStateSet.Create(
                source,
                catalog,
                isComplete: true);
            source.Clear();
            context.Assert(complete.IsComplete && complete.States.Count == 2,
                "AIModelTechnologyStateSet: complete state set snapshots caller records");
            context.Assert(complete.States.Keys.SequenceEqual(
                    complete.States.Keys.OrderBy(id => id, StringComparer.Ordinal)),
                "AIModelTechnologyStateSet: state lookup enumerates in stable ID order");

            bool readOnly = false;
            try
            {
                ((IDictionary<string, AIModelTechnologyState>)complete.States).Clear();
            }
            catch (NotSupportedException)
            {
                readOnly = true;
            }
            context.Assert(readOnly,
                "AIModelTechnologyStateSet: state records are exposed read-only");

            AIModelTechnologyStateSet knownEmpty = AIModelTechnologyStateSet.Create(
                Array.Empty<KeyValuePair<string, AIModelTechnologyState>>(),
                catalog,
                isComplete: true);
            AIModelTechnologyStateSet incomplete = AIModelTechnologyStateSet.Create(
                Array.Empty<KeyValuePair<string, AIModelTechnologyState>>(),
                catalog,
                isComplete: false);
            AIModelTechnologyStateSet unavailable = AIModelTechnologyStateSet.Unavailable();
            AIModelTechnologyStateSet malformed = AIModelTechnologyStateSet.Create(
                new[]
                {
                    Pair(BinaryId, new AIModelTechnologyState(true, 1)),
                    Pair(BinaryId, new AIModelTechnologyState(true, 1))
                },
                catalog,
                isComplete: true);
            AIModelTechnologyStateSet invalidLevel = AIModelTechnologyStateSet.Create(
                new[] { Pair(BinaryId, new AIModelTechnologyState(true, 2)) },
                catalog,
                isComplete: true);
            AIModelTechnologyStateSet invalidId = AIModelTechnologyStateSet.Create(
                new[] { Pair("invalid id", new AIModelTechnologyState(false, 0)) },
                catalog,
                isComplete: true);

            context.Assert(knownEmpty.Availability == AIModelTechnologyStateSetAvailability.Complete &&
                    knownEmpty.States.Count == 0 &&
                    incomplete.Availability == AIModelTechnologyStateSetAvailability.Incomplete &&
                    unavailable.Availability == AIModelTechnologyStateSetAvailability.Unavailable &&
                    malformed.Availability == AIModelTechnologyStateSetAvailability.Malformed,
                "AIModelTechnologyStateSet: empty, incomplete, unavailable, and malformed states are distinct");
            context.Assert(malformed.Error != null &&
                    invalidLevel.Availability == AIModelTechnologyStateSetAvailability.Malformed &&
                    invalidId.Availability == AIModelTechnologyStateSetAvailability.Malformed,
                "AIModelTechnologyStateSet: duplicate, invalid-level, and invalid-ID records are malformed");
            context.Assert(!knownEmpty.TryGetState(BinaryId, out _) &&
                    !incomplete.TryGetState(BinaryId, out _) &&
                    !unavailable.TryGetState(BinaryId, out _),
                "AIModelTechnologyStateSet: missing records remain lookup-absent across availability states");

            context.Assert(AIModelTechnologyStateSet.Create(
                    new[]
                    {
                        Pair("ai-technology.unknown", new AIModelTechnologyState(true, 1))
                    },
                    catalog,
                    isComplete: true).Availability ==
                    AIModelTechnologyStateSetAvailability.Malformed,
                "AIModelTechnologyStateSet: reject unregistered technology IDs");
        }

        private static void TechnologySnapshotImmutability(
            TestRunner.TestContext context)
        {
            AIModelTechnologyCatalog catalog = CreateCatalog();
            var sourceStates = new List<KeyValuePair<string, AIModelTechnologyState>>
            {
                Pair(ProgressiveId, new AIModelTechnologyState(true, 2)),
                Pair(BinaryId, new AIModelTechnologyState(false, 0))
            };
            AIModelTechnologyStateSet current = AIModelTechnologyStateSet.Create(
                sourceStates,
                catalog,
                isComplete: true);
            AIModelTechnologySnapshot snapshot = AIModelTechnologySnapshot.Capture(
                current,
                catalog,
                Graphics);
            sourceStates.Clear();

            var laterStates = AIModelTechnologyStateSet.Create(
                new[]
                {
                    Pair(ProgressiveId, new AIModelTechnologyState(true, 3)),
                    Pair(BinaryId, new AIModelTechnologyState(true, 1))
                },
                catalog,
                isComplete: true);

            bool readOnly = false;
            try
            {
                ((IDictionary<string, AIModelTechnologyState>)snapshot.States)
                    .Clear();
            }
            catch (NotSupportedException)
            {
                readOnly = true;
            }

            context.Assert(
                snapshot.Availability == AIModelTechnologySnapshotAvailability.Captured &&
                snapshot.States.Count == 2 &&
                snapshot.States[ProgressiveId].DevelopmentLevel == 2 &&
                !snapshot.States[BinaryId].IsAcquired &&
                laterStates.States[ProgressiveId].DevelopmentLevel == 3 &&
                laterStates.States[BinaryId].IsAcquired &&
                readOnly &&
                snapshot.States[ProgressiveId].DevelopmentLevel == 2 &&
                !snapshot.States[BinaryId].IsAcquired,
                "AIModelTechnologySnapshot: released state is detached and immutable after later progression");

            bool incompleteRejected = false;
            try
            {
                AIModelTechnologySnapshot.Capture(
                    AIModelTechnologyStateSet.Create(
                        Array.Empty<KeyValuePair<string, AIModelTechnologyState>>(),
                        catalog,
                        isComplete: false),
                    catalog,
                    Graphics);
            }
            catch (ArgumentException)
            {
                incompleteRejected = true;
            }
            context.Assert(
                incompleteRejected,
                "AIModelTechnologySnapshot: incomplete state cannot be captured as a released snapshot");
        }

        private static void Transitions(TestRunner.TestContext context)
        {
            AIModelTechnologyCatalog catalog = CreateCatalog();
            var transitions = new AIModelTechnologyStateTransitions(catalog);
            var binaryNotAcquired = new AIModelTechnologyState(false, 0);
            var progressiveNotAcquired = new AIModelTechnologyState(false, 0);

            AIModelTechnologyStateTransitionResult binaryAcquired =
                transitions.TryAcquire(BinaryId, binaryNotAcquired);
            AIModelTechnologyStateTransitionResult duplicateBinary =
                transitions.TryAcquire(BinaryId, binaryAcquired.State);
            AIModelTechnologyStateTransitionResult progressiveAcquired =
                transitions.TryAcquire(ProgressiveId, progressiveNotAcquired);
            context.Assert(binaryAcquired.Succeeded &&
                    binaryAcquired.State.IsAcquired &&
                    binaryAcquired.State.DevelopmentLevel == 1,
                "AIModelTechnologyTransitions: acquire binary technology");
            context.Assert(duplicateBinary.Status ==
                    AIModelTechnologyStateTransitionStatus.AlreadyAcquired &&
                    ReferenceEquals(duplicateBinary.State, binaryAcquired.State),
                "AIModelTechnologyTransitions: reject duplicate acquisition without mutation");
            context.Assert(progressiveAcquired.Succeeded &&
                    progressiveAcquired.State.DevelopmentLevel == 1,
                "AIModelTechnologyTransitions: acquire progressive technology at initial level");

            AIModelTechnologyStateTransitionResult advanced =
                transitions.TryAdvanceProgressive(ProgressiveId, progressiveAcquired.State, 1);
            AIModelTechnologyStateTransitionResult stale =
                transitions.TryAdvanceProgressive(ProgressiveId, advanced.State, 1);
            AIModelTechnologyStateTransitionResult beforeAcquisition =
                transitions.TryAdvanceProgressive(ProgressiveId, progressiveNotAcquired, 1);
            AIModelTechnologyStateTransitionResult binaryDevelopment =
                transitions.TryAdvanceProgressive(BinaryId, binaryAcquired.State, 1);
            AIModelTechnologyStateTransitionResult maximum =
                transitions.TryAdvanceProgressive(
                    ProgressiveId,
                    new AIModelTechnologyState(true, 4),
                    4);
            AIModelTechnologyStateTransitionResult invalidCurrent =
                transitions.TryAdvanceProgressive(
                    BinaryId,
                    new AIModelTechnologyState(true, 2),
                    2);
            AIModelTechnologyStateTransitionResult invalidExpected =
                transitions.TryAdvanceProgressive(
                    ProgressiveId,
                    progressiveAcquired.State,
                    0);

            context.Assert(advanced.Succeeded && advanced.State.DevelopmentLevel == 2 &&
                    advanced.OriginalState.DevelopmentLevel == 1,
                "AIModelTechnologyTransitions: advance progressive technology by exactly one level");
            context.Assert(stale.Status == AIModelTechnologyStateTransitionStatus.StaleExpectedLevel &&
                    ReferenceEquals(stale.State, advanced.State),
                "AIModelTechnologyTransitions: reject stale expected level unchanged");
            context.Assert(beforeAcquisition.Status == AIModelTechnologyStateTransitionStatus.NotAcquired &&
                    ReferenceEquals(beforeAcquisition.State, progressiveNotAcquired),
                "AIModelTechnologyTransitions: reject development before acquisition unchanged");
            context.Assert(binaryDevelopment.Status ==
                    AIModelTechnologyStateTransitionStatus.BinaryTechnologyCannotDevelop &&
                    ReferenceEquals(binaryDevelopment.State, binaryAcquired.State),
                "AIModelTechnologyTransitions: reject binary development unchanged");
            context.Assert(maximum.Status ==
                    AIModelTechnologyStateTransitionStatus.MaximumLevelReached &&
                    maximum.State.DevelopmentLevel == 4,
                "AIModelTechnologyTransitions: reject advancement beyond maximum unchanged");
            context.Assert(invalidCurrent.Status ==
                    AIModelTechnologyStateTransitionStatus.InvalidCurrentState,
                "AIModelTechnologyTransitions: reject current state invalid for registered definition");
            context.Assert(invalidExpected.Status ==
                    AIModelTechnologyStateTransitionStatus.InvalidExpectedLevel &&
                    ReferenceEquals(invalidExpected.State, progressiveAcquired.State),
                "AIModelTechnologyTransitions: reject nonpositive expected level unchanged");

            AIModelTechnologyStateTransitionResult repeat =
                transitions.TryAdvanceProgressive(ProgressiveId, progressiveAcquired.State, 1);
            context.Assert(repeat.Succeeded &&
                    repeat.State.DevelopmentLevel == advanced.State.DevelopmentLevel &&
                    progressiveAcquired.State.DevelopmentLevel == 1,
                "AIModelTechnologyTransitions: repeated transition evaluation is deterministic and pure");
        }

        private static void RequirementEvaluatorIntegration(TestRunner.TestContext context)
        {
            AIModelTechnologyCatalog catalog = CreateCatalog();
            var evaluator = new AIModelTechnologyRequirementEvaluator(catalog);
            var binaryRequirement = new AIModelTechnologyRequirement(
                "req-state-binary",
                AIModelTechnologyRequirementKind.TechnologyAcquired,
                BinaryId);
            var progressiveRequirement = new AIModelTechnologyRequirement(
                "req-state-progressive",
                AIModelTechnologyRequirementKind.TechnologyDevelopmentLevel,
                ProgressiveId,
                3);
            var stateSet = AIModelTechnologyStateSet.Create(
                new[]
                {
                    Pair(BinaryId, new AIModelTechnologyState(true, 1)),
                    Pair(ProgressiveId, new AIModelTechnologyState(true, 3))
                },
                catalog,
                isComplete: true);

            AIModelTechnologyRequirementResult binary = evaluator.EvaluateRequirement(
                binaryRequirement,
                CreateContext(catalog, stateSet));
            AIModelTechnologyRequirementResult progressive = evaluator.EvaluateRequirement(
                progressiveRequirement,
                CreateContext(catalog, stateSet));
            AIModelTechnologyRequirementResult incomplete = evaluator.EvaluateRequirement(
                binaryRequirement,
                CreateContext(
                    catalog,
                    AIModelTechnologyStateSet.Create(
                        Array.Empty<KeyValuePair<string, AIModelTechnologyState>>(),
                        catalog,
                        isComplete: false)));
            AIModelTechnologyRequirementResult knownIncomplete = evaluator.EvaluateRequirement(
                binaryRequirement,
                CreateContext(
                    catalog,
                    AIModelTechnologyStateSet.Create(
                        new[] { Pair(BinaryId, new AIModelTechnologyState(true, 1)) },
                        catalog,
                        isComplete: false)));
            AIModelTechnologyRequirementResult knownUnacquired = evaluator.EvaluateRequirement(
                binaryRequirement,
                CreateContext(
                    catalog,
                    AIModelTechnologyStateSet.Create(
                        Array.Empty<KeyValuePair<string, AIModelTechnologyState>>(),
                        catalog,
                        isComplete: true)));
            AIModelTechnologyRequirementResult unavailable = evaluator.EvaluateRequirement(
                binaryRequirement,
                CreateContext(catalog, AIModelTechnologyStateSet.Unavailable()));
            AIModelTechnologyRequirementResult malformed = evaluator.EvaluateRequirement(
                binaryRequirement,
                CreateContext(
                    catalog,
                    AIModelTechnologyStateSet.Malformed("Test malformed state.")));
            AIModelTechnologyRequirementResult invalidLegacyState = evaluator.EvaluateRequirement(
                binaryRequirement,
                new AIModelTechnologyEvaluationContext(
                    Guid.Parse("5c996595-5e1e-4e3b-a7c3-811453a764e1"),
                    17,
                    "model-test",
                    Graphics,
                    null,
                    new[] { Pair(BinaryId, new AIModelTechnologyState(true, 2)) }));

            context.Assert(binary.Satisfied && progressive.Satisfied,
                "AIModelTechnologyState H2 integration: acquired binary and progressive level requirements pass");
            context.Assert(incomplete.Status ==
                    AIModelTechnologyRequirementStatus.TechnologyStateMissing &&
                    knownIncomplete.Satisfied &&
                    unavailable.Status == AIModelTechnologyRequirementStatus.TechnologyStateMissing,
                "AIModelTechnologyState H2 integration: known incomplete entries work but absent/unavailable state is explicit");
            context.Assert(knownUnacquired.Status ==
                    AIModelTechnologyRequirementStatus.NotSatisfied,
                "AIModelTechnologyState H2 integration: missing record in complete set means not acquired");
            context.Assert(malformed.Status ==
                    AIModelTechnologyRequirementStatus.InvalidTechnologyState &&
                    invalidLegacyState.Status ==
                    AIModelTechnologyRequirementStatus.InvalidContext,
                "AIModelTechnologyState H2 integration: malformed and definition-invalid states fail closed");
        }

        private static AIModelTechnologyCatalog CreateCatalog()
        {
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            AIModelCatalog specializations = AIModelCatalog.CreateDefault(research);
            return new AIModelTechnologyCatalog(
                new[]
                {
                    Definition(
                        BinaryId,
                        AIModelTechnologyProgressionType.Binary,
                        maximumLevel: 1),
                    Definition(
                        ProgressiveId,
                        AIModelTechnologyProgressionType.Progressive,
                        maximumLevel: 4)
                },
                specializations,
                research);
        }

        private static AIModelTechnologyDefinition Definition(
            string id,
            AIModelTechnologyProgressionType progression,
            int maximumLevel)
        {
            return new AIModelTechnologyDefinition(
                id,
                "ai_technology.state_test.name",
                "ai_technology.state_test.description",
                "ai-capability.state-test",
                new[] { Graphics },
                progression,
                maximumLevel);
        }

        private static AIModelTechnologyEvaluationContext CreateContext(
            AIModelTechnologyCatalog catalog,
            AIModelTechnologyStateSet stateSet)
        {
            return new AIModelTechnologyEvaluationContext(
                Guid.Parse("5c996595-5e1e-4e3b-a7c3-811453a764e1"),
                17,
                "model-test",
                Graphics,
                null,
                null,
                stateSet);
        }

        private static KeyValuePair<string, AIModelTechnologyState> Pair(
            string id,
            AIModelTechnologyState state)
        {
            return new KeyValuePair<string, AIModelTechnologyState>(id, state);
        }
    }
}
