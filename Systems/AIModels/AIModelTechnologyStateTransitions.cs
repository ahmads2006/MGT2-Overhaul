using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyStateTransitions
    {
        private readonly AIModelTechnologyCatalog _catalog;

        public AIModelTechnologyStateTransitions(AIModelTechnologyCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public AIModelTechnologyStateTransitionResult TryAcquire(
            string technologyId,
            AIModelTechnologyState currentState)
        {
            if (!TryResolveDefinition(technologyId, out AIModelTechnologyDefinition definition))
            {
                return Failure(
                    AIModelTechnologyStateTransitionStatus.UnknownTechnology,
                    currentState,
                    "Technology is not registered.");
            }
            if (currentState == null || !currentState.IsValidFor(definition))
            {
                return Failure(
                    AIModelTechnologyStateTransitionStatus.InvalidCurrentState,
                    currentState,
                    "Current state is missing or invalid for the registered technology.");
            }
            if (currentState.IsAcquired)
            {
                return Failure(
                    AIModelTechnologyStateTransitionStatus.AlreadyAcquired,
                    currentState,
                    $"Technology '{definition.Id}' is already acquired.");
            }

            var acquired = new AIModelTechnologyState(definition, true, 1);
            return Success(currentState, acquired);
        }

        public AIModelTechnologyStateTransitionResult TryAdvanceProgressive(
            string technologyId,
            AIModelTechnologyState currentState,
            int expectedCurrentLevel)
        {
            if (!TryResolveDefinition(technologyId, out AIModelTechnologyDefinition definition))
            {
                return Failure(
                    AIModelTechnologyStateTransitionStatus.UnknownTechnology,
                    currentState,
                    "Technology is not registered.");
            }
            if (currentState == null || !currentState.IsValidFor(definition))
            {
                return Failure(
                    AIModelTechnologyStateTransitionStatus.InvalidCurrentState,
                    currentState,
                    "Current state is missing or invalid for the registered technology.");
            }
            if (definition.ProgressionType != AIModelTechnologyProgressionType.Progressive)
            {
                return Failure(
                    AIModelTechnologyStateTransitionStatus.BinaryTechnologyCannotDevelop,
                    currentState,
                    $"Binary technology '{definition.Id}' cannot be developed.");
            }
            if (!currentState.IsAcquired)
            {
                return Failure(
                    AIModelTechnologyStateTransitionStatus.NotAcquired,
                    currentState,
                    $"Technology '{definition.Id}' must be acquired before development.");
            }
            if (expectedCurrentLevel < 1)
            {
                return Failure(
                    AIModelTechnologyStateTransitionStatus.InvalidExpectedLevel,
                    currentState,
                    "Expected development level must be positive.");
            }
            if (currentState.DevelopmentLevel != expectedCurrentLevel)
            {
                return Failure(
                    AIModelTechnologyStateTransitionStatus.StaleExpectedLevel,
                    currentState,
                    $"Expected level {expectedCurrentLevel}, but current level is {currentState.DevelopmentLevel}.");
            }
            if (currentState.DevelopmentLevel >= definition.MaximumDevelopmentLevel)
            {
                return Failure(
                    AIModelTechnologyStateTransitionStatus.MaximumLevelReached,
                    currentState,
                    $"Technology '{definition.Id}' is already at its maximum level.");
            }

            var advanced = new AIModelTechnologyState(
                definition,
                true,
                currentState.DevelopmentLevel + 1);
            return Success(currentState, advanced);
        }

        private bool TryResolveDefinition(
            string technologyId,
            out AIModelTechnologyDefinition definition)
        {
            return _catalog.TryGetDefinition(technologyId, out definition);
        }

        private static AIModelTechnologyStateTransitionResult Success(
            AIModelTechnologyState original,
            AIModelTechnologyState candidate)
        {
            return new AIModelTechnologyStateTransitionResult(
                AIModelTechnologyStateTransitionStatus.Succeeded,
                original,
                candidate,
                null);
        }

        private static AIModelTechnologyStateTransitionResult Failure(
            AIModelTechnologyStateTransitionStatus status,
            AIModelTechnologyState original,
            string error)
        {
            return new AIModelTechnologyStateTransitionResult(
                status,
                original,
                original,
                error);
        }
    }
}
