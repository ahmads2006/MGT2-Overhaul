using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIResearch.Models;

namespace MGT2_OverhaulMod.Systems.AIResearch
{
    public sealed class AIResearchCatalog
    {
        private readonly Dictionary<string, ResearchNodeDefinition> _definitions;
        private readonly ResearchNodeDefinition[] _orderedDefinitions;

        public IReadOnlyList<ResearchNodeDefinition> Definitions => Array.AsReadOnly(_orderedDefinitions);

        public AIResearchCatalog(IEnumerable<ResearchNodeDefinition> definitions)
        {
            if (definitions == null)
                throw new ArgumentNullException(nameof(definitions));

            _orderedDefinitions = definitions.ToArray();
            List<string> errors = Validate(_orderedDefinitions);
            if (errors.Count > 0)
                throw new ArgumentException(string.Join(Environment.NewLine, errors), nameof(definitions));

            _definitions = _orderedDefinitions.ToDictionary(node => node.Id, StringComparer.Ordinal);
        }

        public bool TryGetDefinition(string nodeId, out ResearchNodeDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(nodeId))
            {
                definition = null;
                return false;
            }

            return _definitions.TryGetValue(nodeId, out definition);
        }

        private static List<string> Validate(IReadOnlyCollection<ResearchNodeDefinition> definitions)
        {
            var errors = new List<string>();
            var byId = new Dictionary<string, ResearchNodeDefinition>(StringComparer.Ordinal);

            foreach (ResearchNodeDefinition node in definitions)
            {
                if (node == null)
                {
                    errors.Add("Catalog contains a null research definition.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(node.Id))
                {
                    errors.Add("Research node ID cannot be null or whitespace.");
                    continue;
                }

                if (byId.ContainsKey(node.Id))
                {
                    errors.Add($"Duplicate research node ID '{node.Id}'.");
                    continue;
                }
                byId.Add(node.Id, node);

                if (string.IsNullOrWhiteSpace(node.Name))
                    errors.Add($"Research node '{node.Id}' must have a name.");
                if (node.WorkCost <= 0m)
                    errors.Add($"Research node '{node.Id}' must have positive work cost.");
                if (node.MinimumDurationWeeks <= 0)
                    errors.Add($"Research node '{node.Id}' must have positive minimum duration.");
                if (node.PrerequisiteIds.Any(string.IsNullOrWhiteSpace))
                    errors.Add($"Research node '{node.Id}' contains an empty AI prerequisite ID.");
                if (node.PrerequisiteIds.Distinct(StringComparer.Ordinal).Count() != node.PrerequisiteIds.Count)
                    errors.Add($"Research node '{node.Id}' contains duplicate AI prerequisites.");
                if (node.VanillaPrerequisiteUnlockIds.Any(id => id < 0))
                    errors.Add($"Research node '{node.Id}' contains a negative vanilla unlock ID.");
                if (node.VanillaPrerequisiteUnlockIds.Distinct().Count() != node.VanillaPrerequisiteUnlockIds.Count)
                    errors.Add($"Research node '{node.Id}' contains duplicate vanilla unlock IDs.");
                if (node.UnlockEffectIds.Any(string.IsNullOrWhiteSpace))
                    errors.Add($"Research node '{node.Id}' contains an empty unlock effect ID.");
                if (node.UnlockEffectIds.Distinct(StringComparer.Ordinal).Count() != node.UnlockEffectIds.Count)
                    errors.Add($"Research node '{node.Id}' contains duplicate unlock effect IDs.");
            }

            foreach (ResearchNodeDefinition node in byId.Values)
            {
                foreach (string prerequisiteId in node.PrerequisiteIds)
                {
                    if (!byId.ContainsKey(prerequisiteId))
                        errors.Add($"Research node '{node.Id}' references unknown prerequisite '{prerequisiteId}'.");
                }
            }

            if (errors.Count > 0)
                return errors;

            var visitState = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (ResearchNodeDefinition node in definitions)
            {
                if (HasCycle(node.Id, byId, visitState))
                {
                    errors.Add($"Research prerequisite graph contains a cycle involving '{node.Id}'.");
                    break;
                }
            }

            return errors;
        }

        private static bool HasCycle(
            string nodeId,
            IReadOnlyDictionary<string, ResearchNodeDefinition> definitions,
            IDictionary<string, int> visitState)
        {
            if (visitState.TryGetValue(nodeId, out int state))
                return state == 1;

            visitState[nodeId] = 1;
            foreach (string prerequisiteId in definitions[nodeId].PrerequisiteIds)
            {
                if (HasCycle(prerequisiteId, definitions, visitState))
                    return true;
            }

            visitState[nodeId] = 2;
            return false;
        }

        public static AIResearchCatalog CreateDefault()
        {
            return new AIResearchCatalog(new[]
            {
                Node("ai.foundation.computation", "Computational Foundations", AIResearchCategory.Foundations,
                    80m, 4, null, new[] { "effect.ai.computation" }),
                Node("ai.foundation.data-analysis", "Data Analysis", AIResearchCategory.Foundations,
                    100m, 5, null, new[] { "effect.ai.data-analysis" }),
                Node("ai.learning.statistical-models", "Statistical Learning", AIResearchCategory.MachineLearning,
                    160m, 8, new[] { "ai.foundation.computation", "ai.foundation.data-analysis" },
                    new[] { "effect.ai.statistical-learning" }),
                Node("ai.learning.neural-networks", "Neural Networks", AIResearchCategory.MachineLearning,
                    240m, 12, new[] { "ai.learning.statistical-models" },
                    new[] { "effect.ai.neural-networks" }),
                Node("ai.language.text-processing", "Text Processing", AIResearchCategory.Language,
                    180m, 9, new[] { "ai.foundation.data-analysis" },
                    new[] { "effect.ai.text-processing" }),
                Node("ai.vision.pattern-recognition", "Pattern Recognition", AIResearchCategory.Vision,
                    180m, 9, new[] { "ai.learning.statistical-models" },
                    new[] { "effect.ai.pattern-recognition" }),
                Node("ai.learning.deep-learning", "Deep Learning", AIResearchCategory.MachineLearning,
                    360m, 16, new[] { "ai.learning.neural-networks", "ai.vision.pattern-recognition" },
                    new[] { "effect.ai.deep-learning" }),
                Node("ai.decision.reinforcement-learning", "Reinforcement Learning", AIResearchCategory.DecisionSystems,
                    320m, 15, new[] { "ai.learning.neural-networks" },
                    new[] { "effect.ai.reinforcement-learning" }),
                Node("ai.language.conversational-systems", "Conversational Systems", AIResearchCategory.Language,
                    420m, 20, new[] { "ai.language.text-processing", "ai.learning.deep-learning" },
                    new[] { "effect.ai.conversational-systems" })
            });
        }

        private static ResearchNodeDefinition Node(
            string id,
            string name,
            AIResearchCategory category,
            decimal workCost,
            int durationWeeks,
            string[] prerequisites,
            string[] effects)
        {
            return new ResearchNodeDefinition(
                id,
                name,
                category,
                prerequisites,
                null,
                workCost,
                durationWeeks,
                null,
                effects);
        }
    }
}
