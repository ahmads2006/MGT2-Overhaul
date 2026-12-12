using System;
using System.Collections.Generic;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModel
    {
        private readonly AIModelVersion[] _versions;

        public string ModelId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string TypeId { get; }
        public AIModelGameDate CreatedDate { get; }
        public AIModelLifecycleState LifecycleState { get; }
        public IReadOnlyList<AIModelVersion> Versions => Array.AsReadOnly(_versions);
        public int CurrentVersionNumber => _versions.Length == 0 ? 0 : _versions[_versions.Length - 1].VersionNumber;

        public AIModel(
            string modelId,
            string campaignId,
            string ownerCompanyId,
            string typeId,
            IEnumerable<AIModelVersion> versions = null)
            : this(
                modelId,
                campaignId,
                ownerCompanyId,
                typeId,
                new AIModelGameDate(1, 1, 0),
                null,
                versions)
        {
        }

        public AIModel(
            string modelId,
            string campaignId,
            string ownerCompanyId,
            string typeId,
            AIModelGameDate createdDate,
            IEnumerable<AIModelVersion> versions = null)
            : this(
                modelId,
                campaignId,
                ownerCompanyId,
                typeId,
                createdDate,
                null,
                versions)
        {
        }

        public AIModel(
            string modelId,
            string campaignId,
            string ownerCompanyId,
            string typeId,
            AIModelGameDate createdDate,
            AIModelLifecycleState? lifecycleState,
            IEnumerable<AIModelVersion> versions = null)
        {
            RequireIdentifier(modelId, nameof(modelId));
            RequireIdentifier(campaignId, nameof(campaignId));
            RequireIdentifier(ownerCompanyId, nameof(ownerCompanyId));
            if (!AIModelCatalog.IsValidIdentifier(typeId))
                throw new ArgumentException($"Invalid model specialization ID '{typeId}'.", nameof(typeId));

            ModelId = modelId;
            CampaignId = campaignId;
            OwnerCompanyId = ownerCompanyId;
            TypeId = typeId;
            if (createdDate.Year < 1)
                throw new ArgumentException("Model creation date must be valid.", nameof(createdDate));
            CreatedDate = createdDate;
            _versions = (versions ?? Enumerable.Empty<AIModelVersion>())
                .OrderBy(version => version?.VersionNumber ?? 0)
                .ToArray();

            for (int i = 0; i < _versions.Length; i++)
            {
                AIModelVersion version = _versions[i];
                if (version == null ||
                    !string.Equals(version.ModelId, ModelId, StringComparison.Ordinal) ||
                    version.VersionNumber != i + 1)
                {
                    throw new ArgumentException(
                        "Model versions must belong to this model and form a contiguous sequence starting at 1.",
                        nameof(versions));
                }
            }
            LifecycleState = lifecycleState ??
                (_versions.Length > 0
                    ? AIModelLifecycleState.Released
                    : AIModelLifecycleState.Development);
            if (!Enum.IsDefined(typeof(AIModelLifecycleState), LifecycleState) ||
                (_versions.Length > 0 && LifecycleState == AIModelLifecycleState.Development) ||
                (_versions.Length == 0 && LifecycleState == AIModelLifecycleState.Released))
                throw new ArgumentException("Model lifecycle state conflicts with its released version history.", nameof(lifecycleState));
        }

        public AIModel WithReleasedVersion(AIModelVersion version)
        {
            if (version == null)
                throw new ArgumentNullException(nameof(version));
            if (!string.Equals(version.ModelId, ModelId, StringComparison.Ordinal) ||
                version.VersionNumber != CurrentVersionNumber + 1)
            {
                throw new ArgumentException(
                    "Released version must belong to this model and immediately follow its current version.",
                    nameof(version));
            }

            return new AIModel(
                ModelId,
                CampaignId,
                OwnerCompanyId,
                TypeId,
                CreatedDate,
                AIModelLifecycleState.Released,
                _versions.Concat(new[] { version }));
        }

        internal AIModel WithLifecycleState(AIModelLifecycleState lifecycleState)
        {
            return new AIModel(
                ModelId,
                CampaignId,
                OwnerCompanyId,
                TypeId,
                CreatedDate,
                lifecycleState,
                _versions);
        }

        internal static void RequireIdentifier(string value, string parameterName)
        {
            if (!AIModelCatalog.IsValidIdentifier(value))
                throw new ArgumentException($"'{value}' is not a valid stable identifier.", parameterName);
        }
    }
}
