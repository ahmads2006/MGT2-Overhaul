using System;
using MGT2_OverhaulMod.Core;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTrainingProgressionProcessor : IModSystem
    {
        private readonly AIModelManager _models;
        private readonly AIModelComputeCapacityService _computeCapacity;
        private bool _initialized;

        public string Id => "AIModels.TrainingProgression";
        public string Name => "AI Model Training Progression";
        public int Priority => 11;
        public AIModelTrainingWeekResult LastResult { get; private set; }

        public AIModelTrainingProgressionProcessor(
            AIModelManager models,
            AIModelComputeCapacityService computeCapacity)
        {
            _models = models ?? throw new ArgumentNullException(nameof(models));
            _computeCapacity = computeCapacity ??
                throw new ArgumentNullException(nameof(computeCapacity));
        }

        public void Initialize()
        {
            _initialized = true;
        }

        public void OnNewGame()
        {
            LastResult = null;
        }

        public void OnSaveLoaded()
        {
            LastResult = null;
        }

        public void OnDayPassed(int day, int month, int year)
        {
            if (!_initialized)
            {
                LastResult = AIModelTrainingWeekResult.Failure(
                    AIModelTrainingWeekStatus.Failed,
                    "The training progression processor is not initialized.");
                return;
            }

            try
            {
                var date = new AIModelGameDate(year, month, day);
                LastResult = _models.ProcessTrainingWeek(date, _computeCapacity);
                if (!LastResult.Succeeded &&
                    LastResult.Status != AIModelTrainingWeekStatus.AlreadyProcessed)
                {
                    Plugin.Log?.LogWarning(
                        $"[AIModelTrainingProgression] Weekly processing was not committed ({LastResult.Status}): {LastResult.Error}");
                }
            }
            catch (ArgumentOutOfRangeException ex)
            {
                LastResult = AIModelTrainingWeekResult.Failure(
                    AIModelTrainingWeekStatus.InvalidInput,
                    $"The weekly callback provided an invalid game date: {ex.Message}");
                Plugin.Log?.LogError($"[AIModelTrainingProgression] {LastResult.Error}");
            }
            catch (Exception ex)
            {
                LastResult = AIModelTrainingWeekResult.Failure(
                    AIModelTrainingWeekStatus.Failed,
                    $"Weekly processing failed: {ex.GetType().Name}.");
                Plugin.Log?.LogError($"[AIModelTrainingProgression] Unexpected weekly processing failure: {ex}");
            }
        }

        public void OnMonthPassed(int month, int year)
        {
        }

        public void OnSave()
        {
        }

        public void OnShutdown()
        {
            _initialized = false;
        }
    }
}
