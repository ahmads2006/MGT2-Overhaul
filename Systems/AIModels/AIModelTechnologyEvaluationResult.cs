using System;
using System.Collections.Generic;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyEvaluationResult
    {
        private readonly AIModelTechnologyRequirementResult[] _requirements;

        public AIModelTechnologyRequirementStatus Status { get; }
        public bool Satisfied => Status == AIModelTechnologyRequirementStatus.Satisfied;
        public string Error { get; }
        public IReadOnlyList<AIModelTechnologyRequirementResult> Requirements =>
            Array.AsReadOnly(_requirements);

        internal AIModelTechnologyEvaluationResult(
            IEnumerable<AIModelTechnologyRequirementResult> requirements,
            string error = null)
        {
            _requirements = (requirements ??
                Enumerable.Empty<AIModelTechnologyRequirementResult>()).ToArray();
            AIModelTechnologyRequirementResult failed = _requirements.FirstOrDefault(
                requirement => !requirement.Satisfied);
            Status = failed != null
                ? failed.Status
                : AIModelTechnologyRequirementStatus.Satisfied;
            Error = error ?? failed?.Explanation;
        }

        internal static AIModelTechnologyEvaluationResult Failure(
            AIModelTechnologyRequirementStatus status,
            string error)
        {
            return new AIModelTechnologyEvaluationResult(
                new[]
                {
                    new AIModelTechnologyRequirementResult(
                        "evaluation.context",
                        string.Empty,
                        (AIModelTechnologyRequirementKind)(-1),
                        status,
                        error)
                },
                error);
        }
    }
}
