using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIStudioRuntimeComposition
    {
        public AIStudioAssignmentManager Assignments { get; }
        public IAIStudioProjectResolver ProjectResolver { get; }

        private AIStudioRuntimeComposition(
            AIStudioAssignmentManager assignments,
            IAIStudioProjectResolver projectResolver)
        {
            Assignments = assignments;
            ProjectResolver = projectResolver;
        }

        public static AIStudioRuntimeComposition Create(
            CampaignIdentityManager campaignIdentity,
            IPlayerCompanyContextProvider contextProvider,
            AIModelManager modelManager,
            AIModelCatalog modelCatalog)
        {
            if (campaignIdentity == null)
                throw new ArgumentNullException(nameof(campaignIdentity));
            if (contextProvider == null)
                throw new ArgumentNullException(nameof(contextProvider));
            if (modelManager == null)
                throw new ArgumentNullException(nameof(modelManager));
            if (modelCatalog == null)
                throw new ArgumentNullException(nameof(modelCatalog));

            var projectResolver = new VanillaAIStudioProjectResolver();
            var validator = new AIStudioEligibilityValidator(
                contextProvider,
                projectResolver,
                modelManager,
                AIStudioWorkflowSupportCatalog.CreateInitial(modelCatalog));
            var assignments = new AIStudioAssignmentManager(validator);
            campaignIdentity.AttachAIStudioAssignmentManager(assignments);
            return new AIStudioRuntimeComposition(assignments, projectResolver);
        }
    }
}
