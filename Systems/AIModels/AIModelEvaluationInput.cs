using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    internal sealed class AIModelEvaluationInput
    {
        public PlayerCompanyContextResult Context { get; }
        public AIModel Model { get; }
        public AIModelTrainingProject Project { get; }
        public AIModelDefinition Specialization { get; }
        public IReadOnlyList<AIModelConsumedContribution> Contributions { get; }

        public AIModelEvaluationInput(
            PlayerCompanyContextResult context,
            AIModel model,
            AIModelTrainingProject project,
            AIModelDefinition specialization,
            IReadOnlyList<AIModelConsumedContribution> contributions)
        {
            Context = context;
            Model = model;
            Project = project;
            Specialization = specialization;
            Contributions = contributions;
        }
    }
}
