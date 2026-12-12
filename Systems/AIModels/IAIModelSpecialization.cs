using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public interface IAIModelSpecialization
    {
        string Id { get; }
        string DisplayNameKey { get; }
        string DescriptionKey { get; }
        IReadOnlyList<string> RequiredResearchNodeIds { get; }
        IReadOnlyDictionary<string, decimal> RelevantEmployeeSkillWeights { get; }
        TrainingResourceRequirements TrainingRequirements { get; }
        ComputeRequirements ComputeRequirements { get; }
        string EvaluationSchemaId { get; }
        IReadOnlyList<string> EvaluationCriteriaIds { get; }
        IReadOnlyList<string> FutureApplicationIds { get; }
    }
}
