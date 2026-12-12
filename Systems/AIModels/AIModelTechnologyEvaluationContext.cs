using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyEvaluationContext
    {
        private readonly ReadOnlyDictionary<string, AIResearchPrerequisiteStatus> _researchStates;
        private readonly ReadOnlyDictionary<string, AIModelTechnologyState> _technologyStates;

        public Guid CampaignId { get; }
        public int OwnerCompanyId { get; }
        public string TargetModelId { get; }
        public string TargetSpecializationId { get; }
        public bool HasResearchState { get; }
        public bool HasTechnologyState { get; }
        public AIModelTechnologyStateSet TechnologyStateSet { get; }
        public bool IsValid { get; }
        public string ValidationError { get; }
        public IReadOnlyDictionary<string, AIResearchPrerequisiteStatus> ResearchStates =>
            _researchStates;
        public IReadOnlyDictionary<string, AIModelTechnologyState> TechnologyStates =>
            _technologyStates;

        public AIModelTechnologyEvaluationContext(
            Guid campaignId,
            int ownerCompanyId,
            string targetModelId,
            string targetSpecializationId,
            IEnumerable<KeyValuePair<string, AIResearchPrerequisiteStatus>> researchStates,
            IEnumerable<KeyValuePair<string, AIModelTechnologyState>> technologyStates)
            : this(
                campaignId,
                ownerCompanyId,
                targetModelId,
                targetSpecializationId,
                researchStates,
                technologyStates,
                null)
        {
        }

        public AIModelTechnologyEvaluationContext(
            Guid campaignId,
            int ownerCompanyId,
            string targetModelId,
            string targetSpecializationId,
            IEnumerable<KeyValuePair<string, AIResearchPrerequisiteStatus>> researchStates,
            IEnumerable<KeyValuePair<string, AIModelTechnologyState>> technologyStates,
            AIModelTechnologyStateSet technologyStateSet)
        {
            CampaignId = campaignId;
            OwnerCompanyId = ownerCompanyId;
            TargetModelId = targetModelId;
            TargetSpecializationId = targetSpecializationId;
            TechnologyStateSet = technologyStateSet;
            HasResearchState = researchStates != null;
            HasTechnologyState = technologyStates != null || technologyStateSet != null;

            if (technologyStates != null && technologyStateSet != null)
            {
                IsValid = false;
                ValidationError = "Supply either raw technology states or a validated state set, not both.";
                _researchStates = EmptyReadOnlyDictionary<AIResearchPrerequisiteStatus>();
                _technologyStates = EmptyReadOnlyDictionary<AIModelTechnologyState>();
                return;
            }

            if (campaignId == Guid.Empty ||
                ownerCompanyId <= 0 ||
                !AIModelCatalog.IsValidIdentifier(targetModelId) ||
                !AIModelCatalog.IsValidIdentifier(targetSpecializationId))
            {
                IsValid = false;
                ValidationError = "Campaign, owner, model, or specialization identity is invalid.";
                _researchStates = EmptyReadOnlyDictionary<AIResearchPrerequisiteStatus>();
                _technologyStates = EmptyReadOnlyDictionary<AIModelTechnologyState>();
                return;
            }

            if (!TrySnapshotResearchStates(
                    researchStates,
                    out Dictionary<string, AIResearchPrerequisiteStatus> researchSnapshot,
                    out string error))
            {
                IsValid = false;
                ValidationError = error;
                _researchStates = EmptyReadOnlyDictionary<AIResearchPrerequisiteStatus>();
                _technologyStates = EmptyReadOnlyDictionary<AIModelTechnologyState>();
                return;
            }

            if (!TrySnapshotTechnologyStates(
                    technologyStateSet?.States ?? technologyStates,
                    out Dictionary<string, AIModelTechnologyState> technologySnapshot,
                    out error))
            {
                IsValid = false;
                ValidationError = error;
                _researchStates = EmptyReadOnlyDictionary<AIResearchPrerequisiteStatus>();
                _technologyStates = EmptyReadOnlyDictionary<AIModelTechnologyState>();
                return;
            }

            _researchStates = new ReadOnlyDictionary<string, AIResearchPrerequisiteStatus>(
                researchSnapshot);
            _technologyStates = new ReadOnlyDictionary<string, AIModelTechnologyState>(
                technologySnapshot);
            IsValid = true;
        }

        private static bool TrySnapshotResearchStates(
            IEnumerable<KeyValuePair<string, AIResearchPrerequisiteStatus>> states,
            out Dictionary<string, AIResearchPrerequisiteStatus> snapshot,
            out string error)
        {
            snapshot = new Dictionary<string, AIResearchPrerequisiteStatus>(
                StringComparer.Ordinal);
            error = null;
            if (states == null)
                return true;

            foreach (KeyValuePair<string, AIResearchPrerequisiteStatus> state in states)
            {
                if (!AIModelCatalog.IsValidIdentifier(state.Key) ||
                    !Enum.IsDefined(typeof(AIResearchPrerequisiteStatus), state.Value) ||
                    !snapshot.TryAddCompat(state.Key, state.Value))
                {
                    error = "Research state contains an invalid or duplicate entry.";
                    return false;
                }
            }

            return true;
        }

        private static bool TrySnapshotTechnologyStates(
            IEnumerable<KeyValuePair<string, AIModelTechnologyState>> states,
            out Dictionary<string, AIModelTechnologyState> snapshot,
            out string error)
        {
            snapshot = new Dictionary<string, AIModelTechnologyState>(
                StringComparer.Ordinal);
            error = null;
            if (states == null)
                return true;

            foreach (KeyValuePair<string, AIModelTechnologyState> state in states)
            {
                if (!AIModelCatalog.IsValidIdentifier(state.Key) ||
                    state.Value == null ||
                    !snapshot.TryAddCompat(state.Key, state.Value))
                {
                    error = "Technology state contains an invalid, null, or duplicate entry.";
                    return false;
                }
            }

            return true;
        }

        private static ReadOnlyDictionary<string, TValue> EmptyReadOnlyDictionary<TValue>()
        {
            return new ReadOnlyDictionary<string, TValue>(
                new Dictionary<string, TValue>(StringComparer.Ordinal));
        }
    }
}
