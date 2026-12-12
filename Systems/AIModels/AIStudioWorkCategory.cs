using System;
using System.Collections.Generic;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIStudioWorkCategory
    {
        Gameplay = 0,
        Graphics = 1,
        Audio = 2,
        Technical = 3
    }

    public sealed class AIStudioWorkflowSupportCatalog
    {
        private readonly HashSet<SpecializationWorkflow> _supported =
            new HashSet<SpecializationWorkflow>();

        public AIStudioWorkflowSupportCatalog(
            IEnumerable<KeyValuePair<string, AIStudioWorkCategory>> supportedWorkflows)
        {
            if (supportedWorkflows == null)
                throw new ArgumentNullException(nameof(supportedWorkflows));

            foreach (KeyValuePair<string, AIStudioWorkCategory> workflow in supportedWorkflows)
            {
                if (!AIModelCatalog.IsValidIdentifier(workflow.Key) ||
                    !Enum.IsDefined(typeof(AIStudioWorkCategory), workflow.Value))
                {
                    throw new ArgumentException(
                        "Workflow support entries must contain a valid specialization ID and category.",
                        nameof(supportedWorkflows));
                }

                if (!_supported.Add(new SpecializationWorkflow(workflow.Key, workflow.Value)))
                {
                    throw new ArgumentException(
                        $"Duplicate workflow support for '{workflow.Key}' and '{workflow.Value}'.",
                        nameof(supportedWorkflows));
                }
            }
        }

        public static AIStudioWorkflowSupportCatalog CreateInitial(
            AIModelCatalog specializationCatalog)
        {
            if (specializationCatalog == null)
                throw new ArgumentNullException(nameof(specializationCatalog));

            var supported = new List<KeyValuePair<string, AIStudioWorkCategory>>();
            AddIfRegistered(
                specializationCatalog,
                supported,
                "ai-model.graphics",
                AIStudioWorkCategory.Graphics);
            AddIfRegistered(
                specializationCatalog,
                supported,
                "ai-model.programming",
                AIStudioWorkCategory.Technical);
            AddIfRegistered(
                specializationCatalog,
                supported,
                "ai-model.audio",
                AIStudioWorkCategory.Audio);
            return new AIStudioWorkflowSupportCatalog(supported);
        }

        public bool Supports(string specializationId, AIStudioWorkCategory category)
        {
            return AIModelCatalog.IsValidIdentifier(specializationId) &&
                Enum.IsDefined(typeof(AIStudioWorkCategory), category) &&
                _supported.Contains(new SpecializationWorkflow(specializationId, category));
        }

        private static void AddIfRegistered(
            AIModelCatalog catalog,
            ICollection<KeyValuePair<string, AIStudioWorkCategory>> supported,
            string specializationId,
            AIStudioWorkCategory category)
        {
            if (catalog.TryGetDefinition(specializationId, out _))
                supported.Add(new KeyValuePair<string, AIStudioWorkCategory>(specializationId, category));
        }

        private struct SpecializationWorkflow : IEquatable<SpecializationWorkflow>
        {
            private readonly string _specializationId;
            private readonly AIStudioWorkCategory _category;

            public SpecializationWorkflow(
                string specializationId,
                AIStudioWorkCategory category)
            {
                _specializationId = specializationId;
                _category = category;
            }

            public bool Equals(SpecializationWorkflow other)
            {
                return _category == other._category &&
                    string.Equals(_specializationId, other._specializationId, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is SpecializationWorkflow other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((_specializationId != null
                        ? StringComparer.Ordinal.GetHashCode(_specializationId)
                        : 0) * 397) ^ (int)_category;
                }
            }
        }
    }
}
