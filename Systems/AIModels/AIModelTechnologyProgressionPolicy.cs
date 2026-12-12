using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTechnologyProgressionPolicyStatus
    {
        Eligible,
        InsufficientEvidence,
        Invalid
    }

    public sealed class AIModelTechnologyProgressionPolicyResult
    {
        public AIModelTechnologyProgressionPolicyStatus Status { get; }
        public bool IsEligible =>
            Status == AIModelTechnologyProgressionPolicyStatus.Eligible;
        public AIModelTechnologyState ProposedState { get; }
        public string Error { get; }

        private AIModelTechnologyProgressionPolicyResult(
            AIModelTechnologyProgressionPolicyStatus status,
            AIModelTechnologyState proposedState,
            string error)
        {
            Status = status;
            ProposedState = proposedState;
            Error = error;
        }

        public static AIModelTechnologyProgressionPolicyResult Eligible(
            AIModelTechnologyState proposedState)
        {
            if (proposedState == null)
                throw new ArgumentNullException(nameof(proposedState));
            return new AIModelTechnologyProgressionPolicyResult(
                AIModelTechnologyProgressionPolicyStatus.Eligible,
                proposedState,
                null);
        }

        public static AIModelTechnologyProgressionPolicyResult InsufficientEvidence(
            string explanation)
        {
            return new AIModelTechnologyProgressionPolicyResult(
                AIModelTechnologyProgressionPolicyStatus.InsufficientEvidence,
                null,
                explanation ?? "Policy evidence is insufficient.");
        }

        public static AIModelTechnologyProgressionPolicyResult Invalid(string error)
        {
            return new AIModelTechnologyProgressionPolicyResult(
                AIModelTechnologyProgressionPolicyStatus.Invalid,
                null,
                error ?? "Policy evaluation is invalid.");
        }
    }

    public interface IAIModelTechnologyProgressionPolicy
    {
        string Id { get; }
        int Version { get; }

        AIModelTechnologyProgressionPolicyResult Evaluate(
            AIModelTechnologyDevelopmentObjective objective,
            AIModelTechnologyDefinition definition,
            AIModelTechnologyState currentState,
            IReadOnlyList<AIModelTechnologyEvidenceAllocation> evidence);
    }

    public sealed class AIModelTechnologyProgressionPolicyRegistry
    {
        private readonly object _lock = new object();
        private readonly Dictionary<string, RegisteredPolicy> _policies =
            new Dictionary<string, RegisteredPolicy>(StringComparer.Ordinal);

        public bool TryRegister(
            IAIModelTechnologyProgressionPolicy policy,
            out string error)
        {
            error = null;
            if (policy == null)
            {
                error = "Progression policy is required.";
                return false;
            }

            string policyId = policy.Id;
            int policyVersion = policy.Version;
            if (!AIModelCatalog.IsValidIdentifier(policyId) || policyVersion <= 0)
            {
                error = "Progression policy must have a valid ID and positive version.";
                return false;
            }
            string key = CreateKey(policyId, policyVersion);
            lock (_lock)
            {
                if (_policies.ContainsKey(key))
                {
                    error = $"Progression policy '{policyId}' version {policyVersion} is already registered.";
                    return false;
                }

                _policies.Add(
                    key,
                    new RegisteredPolicy(policyId, policyVersion, policy));
            }
            return true;
        }

        public bool TryResolve(
            string policyId,
            int version,
            out IAIModelTechnologyProgressionPolicy policy,
            out bool policyIdRegistered)
        {
            policyIdRegistered = false;
            if (!AIModelCatalog.IsValidIdentifier(policyId) || version <= 0)
            {
                policy = null;
                return false;
            }

            lock (_lock)
            {
                policyIdRegistered = false;
                foreach (RegisteredPolicy candidate in _policies.Values)
                {
                    if (string.Equals(candidate.Id, policyId, StringComparison.Ordinal))
                    {
                        policyIdRegistered = true;
                        break;
                    }
                }

                if (_policies.TryGetValue(
                        CreateKey(policyId, version),
                        out RegisteredPolicy registered))
                {
                    if (string.Equals(registered.Policy.Id, registered.Id, StringComparison.Ordinal) &&
                        registered.Policy.Version == registered.Version)
                    {
                        policy = registered.Policy;
                        return true;
                    }
                }

                policy = null;
                return false;
            }
        }

        private static string CreateKey(string id, int version)
        {
            return id + "#" + version.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
        }

        private sealed class RegisteredPolicy
        {
            public string Id { get; }
            public int Version { get; }
            public IAIModelTechnologyProgressionPolicy Policy { get; }

            public RegisteredPolicy(
                string id,
                int version,
                IAIModelTechnologyProgressionPolicy policy)
            {
                Id = id;
                Version = version;
                Policy = policy;
            }
        }
    }
}
