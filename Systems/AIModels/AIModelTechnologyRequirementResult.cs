namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTechnologyRequirementStatus
    {
        Satisfied,
        NotSatisfied,
        ResearchStateUnavailable,
        TechnologyStateMissing,
        UnknownRequirementReference,
        IncompatibleSpecialization,
        InvalidTechnologyState,
        InvalidRequirement,
        InvalidContext,
        UnsupportedRequirementKind
    }

    public sealed class AIModelTechnologyRequirementResult
    {
        public string RequirementId { get; }
        public string ReferenceId { get; }
        public AIModelTechnologyRequirementKind RequirementKind { get; }
        public AIModelTechnologyRequirementStatus Status { get; }
        public bool Satisfied => Status == AIModelTechnologyRequirementStatus.Satisfied;
        public string Explanation { get; }

        internal AIModelTechnologyRequirementResult(
            string requirementId,
            string referenceId,
            AIModelTechnologyRequirementKind requirementKind,
            AIModelTechnologyRequirementStatus status,
            string explanation)
        {
            RequirementId = requirementId;
            ReferenceId = referenceId;
            RequirementKind = requirementKind;
            Status = status;
            Explanation = explanation;
        }
    }
}
