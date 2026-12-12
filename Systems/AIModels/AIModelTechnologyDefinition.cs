using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyDefinition
    {
        private readonly string[] _applicableSpecializationIds;
        private readonly string[] _requiredResearchNodeIds;
        private readonly AIModelTechnologyDependency[] _dependencies;

        public string Id { get; }
        public string DisplayNameKey { get; }
        public string DescriptionKey { get; }
        public string CapabilityId { get; }
        public IReadOnlyList<string> ApplicableSpecializationIds =>
            Array.AsReadOnly(_applicableSpecializationIds);
        public IReadOnlyList<string> RequiredResearchNodeIds =>
            Array.AsReadOnly(_requiredResearchNodeIds);
        public IReadOnlyList<AIModelTechnologyDependency> Dependencies =>
            Array.AsReadOnly(_dependencies);
        public AIModelTechnologyProgressionType ProgressionType { get; }
        public int MaximumDevelopmentLevel { get; }
        public bool CanBeDevelopedThroughTraining { get; }

        public AIModelTechnologyDefinition(
            string id,
            string displayNameKey,
            string descriptionKey,
            string capabilityId,
            IEnumerable<string> applicableSpecializationIds,
            AIModelTechnologyProgressionType progressionType,
            int maximumDevelopmentLevel,
            IEnumerable<string> requiredResearchNodeIds = null,
            IEnumerable<AIModelTechnologyDependency> dependencies = null,
            bool canBeDevelopedThroughTraining = false)
        {
            RequireIdentifier(id, nameof(id));
            RequireIdentifier(displayNameKey, nameof(displayNameKey));
            RequireIdentifier(descriptionKey, nameof(descriptionKey));
            RequireIdentifier(capabilityId, nameof(capabilityId));
            if (!Enum.IsDefined(typeof(AIModelTechnologyProgressionType), progressionType))
                throw new ArgumentOutOfRangeException(nameof(progressionType));
            if (progressionType == AIModelTechnologyProgressionType.Binary &&
                maximumDevelopmentLevel != 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumDevelopmentLevel),
                    "Binary technologies must use canonical maximum level 1.");
            }
            if (progressionType == AIModelTechnologyProgressionType.Progressive &&
                maximumDevelopmentLevel < 2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumDevelopmentLevel),
                    "Progressive technologies must support at least two development levels.");
            }
            if (canBeDevelopedThroughTraining &&
                progressionType != AIModelTechnologyProgressionType.Progressive)
            {
                throw new ArgumentException(
                    "Only progressive technologies can be developed through training.",
                    nameof(canBeDevelopedThroughTraining));
            }

            _applicableSpecializationIds = SnapshotIdentifiers(
                applicableSpecializationIds,
                nameof(applicableSpecializationIds),
                requireAtLeastOne: true);
            _requiredResearchNodeIds = SnapshotIdentifiers(
                requiredResearchNodeIds ?? Enumerable.Empty<string>(),
                nameof(requiredResearchNodeIds),
                requireAtLeastOne: false);
            AIModelTechnologyDependency[] dependencySnapshot =
                (dependencies ?? Enumerable.Empty<AIModelTechnologyDependency>())
                    .ToArray();
            if (dependencySnapshot.Any(dependency => dependency == null) ||
                dependencySnapshot.Select(dependency => dependency.TechnologyId)
                    .Distinct(StringComparer.Ordinal).Count() != dependencySnapshot.Length)
            {
                throw new ArgumentException(
                    "Technology dependencies must be nonnull and have unique IDs.",
                    nameof(dependencies));
            }
            _dependencies = dependencySnapshot
                .OrderBy(dependency => dependency.TechnologyId, StringComparer.Ordinal)
                .ToArray();

            Id = id;
            DisplayNameKey = displayNameKey;
            DescriptionKey = descriptionKey;
            CapabilityId = capabilityId;
            ProgressionType = progressionType;
            MaximumDevelopmentLevel = maximumDevelopmentLevel;
            CanBeDevelopedThroughTraining = canBeDevelopedThroughTraining;
        }

        private static string[] SnapshotIdentifiers(
            IEnumerable<string> identifiers,
            string parameterName,
            bool requireAtLeastOne)
        {
            if (identifiers == null)
                throw new ArgumentNullException(parameterName);

            string[] snapshot = identifiers.ToArray();
            if (requireAtLeastOne && snapshot.Length == 0)
                throw new ArgumentException("At least one specialization ID is required.", parameterName);
            if (snapshot.Any(identifier => !AIModelCatalog.IsValidIdentifier(identifier)) ||
                snapshot.Distinct(StringComparer.Ordinal).Count() != snapshot.Length)
            {
                throw new ArgumentException(
                    "Identifiers must be valid and unique.",
                    parameterName);
            }

            Array.Sort(snapshot, StringComparer.Ordinal);
            return snapshot;
        }

        private static void RequireIdentifier(string value, string parameterName)
        {
            if (!AIModelCatalog.IsValidIdentifier(value))
                throw new ArgumentException("Identifier must be valid.", parameterName);
        }
    }
}
