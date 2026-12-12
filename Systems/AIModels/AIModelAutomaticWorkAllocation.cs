using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelWorkAllocationDestinationType
    {
        Training,
        TechnologyDevelopment
    }

    public enum AIModelAutomaticWorkAllocationStatus
    {
        Ready,
        Applied,
        AlreadyApplied,
        PolicyUnavailable,
        InvalidInput,
        InvalidDecision,
        DuplicateOperation,
        StaleLedger,
        WeeklyIntegrationRequired
    }

    public sealed class AIModelAutomaticWorkAllocationDestination
    {
        public AIModelWorkAllocationDestinationType Type { get; }
        public string ProjectId { get; }
        public string ObjectiveId { get; }
        public decimal RemainingWork { get; }
        public decimal AvailableCapacity { get; }

        internal AIModelAutomaticWorkAllocationDestination(
            AIModelWorkAllocationDestinationType type,
            string projectId,
            string objectiveId,
            decimal remainingWork,
            decimal availableCapacity)
        {
            if (type != AIModelWorkAllocationDestinationType.Training &&
                type != AIModelWorkAllocationDestinationType.TechnologyDevelopment)
                throw new ArgumentOutOfRangeException(nameof(type));
            AIModel.RequireIdentifier(projectId, nameof(projectId));
            if (type == AIModelWorkAllocationDestinationType.TechnologyDevelopment)
                AIModel.RequireIdentifier(objectiveId, nameof(objectiveId));
            else if (objectiveId != null)
                throw new ArgumentException(
                    "Training destinations cannot identify a technology objective.",
                    nameof(objectiveId));
            if (remainingWork < 0m)
                throw new ArgumentOutOfRangeException(nameof(remainingWork));
            if (availableCapacity < 0m)
                throw new ArgumentOutOfRangeException(nameof(availableCapacity));

            Type = type;
            ProjectId = projectId;
            ObjectiveId = objectiveId;
            RemainingWork = remainingWork;
            AvailableCapacity = availableCapacity;
        }
    }

    public sealed class AIModelAutomaticWorkAllocationOffer
    {
        public AIModelTrainingContribution Contribution { get; }
        public decimal UnallocatedWork { get; }
        public decimal MaximumAllocatableWork { get; }

        internal AIModelAutomaticWorkAllocationOffer(
            AIModelTrainingContribution contribution,
            decimal unallocatedWork,
            decimal maximumAllocatableWork)
        {
            Contribution = contribution ??
                throw new ArgumentNullException(nameof(contribution));
            if (unallocatedWork <= 0m ||
                unallocatedWork > maximumAllocatableWork ||
                maximumAllocatableWork <= 0m ||
                maximumAllocatableWork > contribution.ContributionValue)
                throw new ArgumentOutOfRangeException(nameof(unallocatedWork));
            UnallocatedWork = unallocatedWork;
            MaximumAllocatableWork = maximumAllocatableWork;
        }
    }

    public sealed class AIModelAutomaticWorkAllocationInput
    {
        private readonly ReadOnlyCollection<AIModelAutomaticWorkAllocationOffer> _offers;
        private readonly ReadOnlyCollection<AIModelAutomaticWorkAllocationDestination> _destinations;

        public AIModelTrainingWeekIdentity WeekIdentity { get; }
        public string ModelId { get; }
        public string SpecializationId { get; }
        public int? SourceVersionNumber { get; }
        public string SourceVersionId { get; }
        public IReadOnlyList<AIModelAutomaticWorkAllocationOffer> Offers => _offers;
        public IReadOnlyList<AIModelAutomaticWorkAllocationDestination> Destinations => _destinations;
        public long LedgerRevision { get; }
        public long BudgetRevision { get; }

        internal AIModelAutomaticWorkAllocationInput(
            AIModelTrainingWeekIdentity weekIdentity,
            string modelId,
            string specializationId,
            int? sourceVersionNumber,
            string sourceVersionId,
            IEnumerable<AIModelAutomaticWorkAllocationOffer> offers,
            IEnumerable<AIModelAutomaticWorkAllocationDestination> destinations,
            long ledgerRevision,
            long budgetRevision = 0)
        {
            AIModel.RequireIdentifier(modelId, nameof(modelId));
            AIModel.RequireIdentifier(specializationId, nameof(specializationId));
            _ = new AIModelTrainingWeekIdentity(
                weekIdentity.CampaignId,
                weekIdentity.OwnerCompanyId,
                weekIdentity.Date);
            if (sourceVersionNumber.HasValue && sourceVersionNumber.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(sourceVersionNumber));
            string expectedSourceVersionId = sourceVersionNumber.HasValue
                ? AIModelVersion.CreateVersionId(modelId, sourceVersionNumber.Value)
                : null;
            if (!string.Equals(sourceVersionId, expectedSourceVersionId, StringComparison.Ordinal))
                throw new ArgumentException(
                    "Source version ID must match the model and source version number.",
                    nameof(sourceVersionId));
            if (ledgerRevision < 0)
                throw new ArgumentOutOfRangeException(nameof(ledgerRevision));
            if (budgetRevision < 0)
                throw new ArgumentOutOfRangeException(nameof(budgetRevision));

            AIModelAutomaticWorkAllocationOffer[] offerCopy = (offers ??
                throw new ArgumentNullException(nameof(offers))).ToArray();
            if (offerCopy.Any(offer => offer == null) ||
                offerCopy.Select(offer => offer.Contribution.ContributionId)
                    .Distinct().Count() != offerCopy.Length)
                throw new ArgumentException(
                    "Allocation offers must be nonnull and have unique contribution IDs.",
                    nameof(offers));
            foreach (AIModelAutomaticWorkAllocationOffer offer in offerCopy)
            {
                AIModelTrainingContribution contribution = offer.Contribution;
                if (!string.Equals(contribution.CampaignId, weekIdentity.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(contribution.OwnerCompanyId, weekIdentity.OwnerCompanyId, StringComparison.Ordinal) ||
                    !string.Equals(contribution.ModelId, modelId, StringComparison.Ordinal) ||
                    !string.Equals(contribution.SpecializationId, specializationId, StringComparison.Ordinal) ||
                    contribution.SourceVersionNumber != sourceVersionNumber ||
                    CompareDates(contribution.ContributionDate, weekIdentity.Date) > 0)
                    throw new ArgumentException(
                        "Every allocation offer must match input identity and source version and cannot be dated after the allocation week.",
                        nameof(offers));
            }

            AIModelAutomaticWorkAllocationDestination[] destinationValues =
                (destinations ?? throw new ArgumentNullException(nameof(destinations))).ToArray();
            if (destinationValues.Any(destination => destination == null))
                throw new ArgumentException(
                    "Allocation destinations must be nonnull.",
                    nameof(destinations));
            AIModelAutomaticWorkAllocationDestination[] destinationCopy =
                destinationValues.OrderBy(destination => destination.Type)
                .ThenBy(destination => destination.ProjectId, StringComparer.Ordinal)
                .ThenBy(destination => destination.ObjectiveId, StringComparer.Ordinal)
                .ToArray();
            if (destinationCopy.Select(CreateDestinationKey).Distinct(StringComparer.Ordinal).Count() !=
                    destinationCopy.Length)
                throw new ArgumentException(
                    "Allocation destinations must be nonnull and unique.",
                    nameof(destinations));

            WeekIdentity = weekIdentity;
            ModelId = modelId;
            SpecializationId = specializationId;
            SourceVersionNumber = sourceVersionNumber;
            SourceVersionId = sourceVersionId;
            _offers = Array.AsReadOnly(offerCopy
                .OrderBy(offer => offer.Contribution.ContributionDate.Year)
                .ThenBy(offer => offer.Contribution.ContributionDate.Month)
                .ThenBy(offer => offer.Contribution.ContributionDate.Week)
                .ThenBy(offer => offer.Contribution.SourceEventId, StringComparer.Ordinal)
                .ThenBy(offer => offer.Contribution.ContributionId)
                .ToArray());
            _destinations = Array.AsReadOnly(destinationCopy);
            LedgerRevision = ledgerRevision;
            BudgetRevision = budgetRevision;
        }

        internal static string CreateDestinationKey(
            AIModelAutomaticWorkAllocationDestination destination)
        {
            return ((int)destination.Type).ToString(
                    System.Globalization.CultureInfo.InvariantCulture) + "|" +
                destination.ProjectId + "|" + (destination.ObjectiveId ?? string.Empty);
        }

        private static int CompareDates(AIModelGameDate left, AIModelGameDate right)
        {
            int year = left.Year.CompareTo(right.Year);
            if (year != 0)
                return year;
            int month = left.Month.CompareTo(right.Month);
            return month != 0 ? month : left.Week.CompareTo(right.Week);
        }
    }

    public sealed class AIModelAutomaticWorkAllocationDecision
    {
        public Guid ContributionId { get; }
        public AIModelWorkAllocationDestinationType DestinationType { get; }
        public string ProjectId { get; }
        public string ObjectiveId { get; }
        public decimal Amount { get; }

        internal AIModelAutomaticWorkAllocationDecision(
            Guid contributionId,
            AIModelWorkAllocationDestinationType destinationType,
            string projectId,
            string objectiveId,
            decimal amount)
        {
            if (contributionId == Guid.Empty)
                throw new ArgumentException("Contribution ID must be nonempty.", nameof(contributionId));
            AIModel.RequireIdentifier(projectId, nameof(projectId));
            if (destinationType == AIModelWorkAllocationDestinationType.TechnologyDevelopment)
                AIModel.RequireIdentifier(objectiveId, nameof(objectiveId));
            else if (destinationType != AIModelWorkAllocationDestinationType.Training ||
                     objectiveId != null)
                throw new ArgumentException("Allocation destination identity is invalid.");
            if (amount <= 0m)
                throw new ArgumentOutOfRangeException(nameof(amount));

            ContributionId = contributionId;
            DestinationType = destinationType;
            ProjectId = projectId;
            ObjectiveId = objectiveId;
            Amount = amount;
        }
    }

    public sealed class AIModelAutomaticWorkAllocationResult
    {
        private readonly ReadOnlyCollection<AIModelAutomaticWorkAllocationDecision> _decisions;

        public AIModelAutomaticWorkAllocationStatus Status { get; }
        public string PolicyId { get; }
        public int PolicyVersion { get; }
        public IReadOnlyList<AIModelAutomaticWorkAllocationDecision> Decisions => _decisions;
        public string Error { get; }

        private AIModelAutomaticWorkAllocationResult(
            AIModelAutomaticWorkAllocationStatus status,
            string policyId,
            int policyVersion,
            IEnumerable<AIModelAutomaticWorkAllocationDecision> decisions,
            string error)
        {
            Status = status;
            PolicyId = policyId;
            PolicyVersion = policyVersion;
            _decisions = Array.AsReadOnly((decisions ??
                Enumerable.Empty<AIModelAutomaticWorkAllocationDecision>())
                .OrderBy(decision => decision.ContributionId)
                .ThenBy(decision => decision.DestinationType)
                .ThenBy(decision => decision.ProjectId, StringComparer.Ordinal)
                .ThenBy(decision => decision.ObjectiveId, StringComparer.Ordinal)
                .ToArray());
            Error = error;
        }

        public static AIModelAutomaticWorkAllocationResult Success(
            string policyId,
            int policyVersion,
            IEnumerable<AIModelAutomaticWorkAllocationDecision> decisions)
        {
            if (!AIModelCatalog.IsValidIdentifier(policyId))
                throw new ArgumentException("Policy ID is invalid.", nameof(policyId));
            if (policyVersion <= 0)
                throw new ArgumentOutOfRangeException(nameof(policyVersion));
            if (decisions == null)
                throw new ArgumentNullException(nameof(decisions));
            AIModelAutomaticWorkAllocationDecision[] decisionCopy = decisions.ToArray();
            if (decisionCopy.Any(decision => decision == null))
                throw new ArgumentException(
                    "Allocation decisions cannot contain null entries.",
                    nameof(decisions));
            return new AIModelAutomaticWorkAllocationResult(
                AIModelAutomaticWorkAllocationStatus.Ready,
                policyId,
                policyVersion,
                decisionCopy,
                null);
        }

        internal static AIModelAutomaticWorkAllocationResult Failure(
            AIModelAutomaticWorkAllocationStatus status,
            string error,
            string policyId = null,
            int policyVersion = 0)
        {
            return new AIModelAutomaticWorkAllocationResult(
                status,
                policyId,
                policyVersion,
                null,
                error ?? "Automatic allocation could not be completed.");
        }
    }

    public interface IAIModelAutomaticWorkAllocationPolicy
    {
        string Id { get; }
        int Version { get; }

        AIModelAutomaticWorkAllocationResult Evaluate(
            AIModelAutomaticWorkAllocationInput input);
    }

    public sealed class AIModelAutomaticWorkAllocationPolicyRegistry
    {
        private readonly object _lock = new object();
        private readonly Dictionary<string, RegisteredPolicy> _policies =
            new Dictionary<string, RegisteredPolicy>(StringComparer.Ordinal);

        public bool TryRegister(
            IAIModelAutomaticWorkAllocationPolicy policy,
            out string error)
        {
            error = null;
            if (policy == null)
            {
                error = "An allocation policy is required.";
                return false;
            }
            if (!AIModelCatalog.IsValidIdentifier(policy.Id) || policy.Version <= 0)
            {
                error = "Allocation policy must have a valid ID and positive version.";
                return false;
            }

            string key = CreatePolicyKey(policy.Id, policy.Version);
            lock (_lock)
            {
                if (_policies.ContainsKey(key))
                {
                    error = $"Allocation policy '{policy.Id}' version {policy.Version} is already registered.";
                    return false;
                }
                _policies.Add(key, new RegisteredPolicy(
                    policy.Id,
                    policy.Version,
                    policy));
            }
            return true;
        }

        public bool TryResolve(
            string policyId,
            int version,
            out IAIModelAutomaticWorkAllocationPolicy policy)
        {
            if (!AIModelCatalog.IsValidIdentifier(policyId) || version <= 0)
            {
                policy = null;
                return false;
            }
            lock (_lock)
            {
                if (_policies.TryGetValue(
                        CreatePolicyKey(policyId, version),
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

        private static string CreatePolicyKey(string id, int version)
        {
            return id + "#" + version.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
        }

        private sealed class RegisteredPolicy
        {
            public string Id { get; }
            public int Version { get; }
            public IAIModelAutomaticWorkAllocationPolicy Policy { get; }

            public RegisteredPolicy(
                string id,
                int version,
                IAIModelAutomaticWorkAllocationPolicy policy)
            {
                Id = id;
                Version = version;
                Policy = policy;
            }
        }
    }

    public sealed class AIModelWorkAllocationLedger
    {
        private readonly ReadOnlyCollection<AIModelWorkAllocationLedgerEntry> _entries;
        private readonly ReadOnlyDictionary<Guid, string> _operationFingerprints;

        public long Revision { get; }
        public IReadOnlyList<AIModelWorkAllocationLedgerEntry> Entries => _entries;

        public decimal GetAllocatedWork(Guid contributionId)
        {
            if (contributionId == Guid.Empty)
                return 0m;
            return _entries
                .Where(entry => entry.ContributionId == contributionId)
                .Sum(entry => entry.Amount);
        }

        public AIModelWorkAllocationLedger()
            : this(0, Enumerable.Empty<AIModelWorkAllocationLedgerEntry>(),
                new Dictionary<Guid, string>())
        {
        }

        private AIModelWorkAllocationLedger(
            long revision,
            IEnumerable<AIModelWorkAllocationLedgerEntry> entries,
            IDictionary<Guid, string> operationFingerprints)
        {
            Revision = revision;
            _entries = Array.AsReadOnly(entries
                .OrderBy(entry => entry.ContributionId)
                .ThenBy(entry => entry.AllocationId)
                .ToArray());
            _operationFingerprints = new ReadOnlyDictionary<Guid, string>(
                new Dictionary<Guid, string>(operationFingerprints));
        }

        public AIModelAutomaticWorkAllocationStatus TryStage(
            long expectedRevision,
            Guid operationId,
            AIModelAutomaticWorkAllocationInput input,
            AIModelAutomaticWorkAllocationResult result,
            out AIModelWorkAllocationLedger candidate,
            out string error)
        {
            candidate = null;
            error = null;
            if (operationId == Guid.Empty || input == null || result == null ||
                result.Status != AIModelAutomaticWorkAllocationStatus.Ready)
            {
                error = "Allocation operation, input, and successful policy result are required.";
                return AIModelAutomaticWorkAllocationStatus.InvalidInput;
            }

            string fingerprint = CreateFingerprint(input, result);
            if (_operationFingerprints.TryGetValue(operationId, out string priorFingerprint))
            {
                if (string.Equals(priorFingerprint, fingerprint, StringComparison.Ordinal))
                {
                    candidate = this;
                    return AIModelAutomaticWorkAllocationStatus.AlreadyApplied;
                }
                error = "Allocation operation ID was already used with different data.";
                return AIModelAutomaticWorkAllocationStatus.DuplicateOperation;
            }
            if (expectedRevision != Revision || input.LedgerRevision != expectedRevision)
            {
                error = "Allocation ledger revision is stale.";
                return AIModelAutomaticWorkAllocationStatus.StaleLedger;
            }

            List<AIModelWorkAllocationLedgerEntry> additions;
            try
            {
                if (!TryValidateResult(
                        operationId,
                        input,
                        result,
                        out additions,
                        out error))
                    return AIModelAutomaticWorkAllocationStatus.InvalidDecision;
            }
            catch (OverflowException)
            {
                error = "Allocation totals exceed the supported decimal range.";
                return AIModelAutomaticWorkAllocationStatus.InvalidDecision;
            }

            var allocationIds = new HashSet<Guid>(_entries.Select(entry => entry.AllocationId));
            if (additions.Any(entry => !allocationIds.Add(entry.AllocationId)))
            {
                error = "Allocation IDs must be unique.";
                return AIModelAutomaticWorkAllocationStatus.InvalidDecision;
            }
            if (Revision == long.MaxValue)
            {
                error = "Allocation ledger revision is exhausted.";
                return AIModelAutomaticWorkAllocationStatus.InvalidInput;
            }

            var operationFingerprints = new Dictionary<Guid, string>(_operationFingerprints)
            {
                [operationId] = fingerprint
            };
            candidate = new AIModelWorkAllocationLedger(
                Revision + 1,
                _entries.Concat(additions),
                operationFingerprints);
            return AIModelAutomaticWorkAllocationStatus.Applied;
        }

        private bool TryValidateResult(
            Guid operationId,
            AIModelAutomaticWorkAllocationInput input,
            AIModelAutomaticWorkAllocationResult result,
            out List<AIModelWorkAllocationLedgerEntry> additions,
            out string error)
        {
            additions = new List<AIModelWorkAllocationLedgerEntry>();
            error = null;
            if (!AIModelCatalog.IsValidIdentifier(result.PolicyId) ||
                result.PolicyVersion <= 0 ||
                result.Decisions.Count == 0)
            {
                error = "Policy result is missing a valid identity or allocations.";
                return false;
            }

            var offers = input.Offers.ToDictionary(
                offer => offer.Contribution.ContributionId);
            var destinations = input.Destinations.ToDictionary(
                AIModelAutomaticWorkAllocationInput.CreateDestinationKey,
                StringComparer.Ordinal);
            var totals = new Dictionary<Guid, decimal>();
            var destinationTotals = new Dictionary<string, decimal>(StringComparer.Ordinal);
            var decisionKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (AIModelAutomaticWorkAllocationDecision decision in result.Decisions)
            {
                if (!offers.TryGetValue(decision.ContributionId, out AIModelAutomaticWorkAllocationOffer offer))
                {
                    error = "Policy allocated work from a contribution absent from the input.";
                    return false;
                }

                string destinationKey =
                    ((int)decision.DestinationType).ToString(
                        System.Globalization.CultureInfo.InvariantCulture) + "|" +
                    decision.ProjectId + "|" + (decision.ObjectiveId ?? string.Empty);
                if (!destinations.TryGetValue(destinationKey, out AIModelAutomaticWorkAllocationDestination destination) ||
                    !string.Equals(
                        offer.Contribution.TrainingProjectId,
                        decision.ProjectId,
                        StringComparison.Ordinal) ||
                    decision.Amount > destination.RemainingWork ||
                    (decision.DestinationType == AIModelWorkAllocationDestinationType.Training &&
                     decision.Amount > destination.AvailableCapacity))
                {
                    error = "Policy allocation targets an ineligible destination or exceeds its work/capacity.";
                    return false;
                }
                string decisionKey = decision.ContributionId.ToString("N") + "|" + destinationKey;
                if (!decisionKeys.Add(decisionKey))
                {
                    error = "Policy returned duplicate allocations for the same contribution and destination.";
                    return false;
                }

                Guid contributionId = decision.ContributionId;
                totals[contributionId] = checked(
                    (totals.TryGetValue(contributionId, out decimal total) ? total : 0m) +
                    decision.Amount);
                destinationTotals[destinationKey] = checked(
                    (destinationTotals.TryGetValue(destinationKey, out decimal destinationTotal)
                        ? destinationTotal
                        : 0m) + decision.Amount);
            }

            foreach (KeyValuePair<Guid, decimal> total in totals)
            {
                if (total.Value > offers[total.Key].UnallocatedWork)
                {
                    error = "Policy allocated more work than the contribution's unallocated offer.";
                    return false;
                }
                decimal previouslyAllocated = _entries
                    .Where(entry => entry.ContributionId == total.Key)
                    .Sum(entry => entry.Amount);
                if (checked(previouslyAllocated + total.Value) >
                    offers[total.Key].MaximumAllocatableWork)
                {
                    error = "Cumulative allocations exceed authoritative allocatable work for the contribution.";
                    return false;
                }
            }
            foreach (KeyValuePair<string, decimal> total in destinationTotals)
            {
                AIModelAutomaticWorkAllocationDestination destination = destinations[total.Key];
                if (total.Value > destination.RemainingWork ||
                    (destination.Type == AIModelWorkAllocationDestinationType.Training &&
                     total.Value > destination.AvailableCapacity))
                {
                    error = "Policy allocations exceed aggregate destination work or training capacity.";
                    return false;
                }
            }

            foreach (AIModelAutomaticWorkAllocationDecision decision in result.Decisions
                .OrderBy(item => item.ContributionId)
                .ThenBy(item => item.DestinationType)
                .ThenBy(item => item.ProjectId, StringComparer.Ordinal)
                .ThenBy(item => item.ObjectiveId, StringComparer.Ordinal))
            {
                additions.Add(new AIModelWorkAllocationLedgerEntry(
                    CreateAllocationId(operationId, decision),
                    decision,
                    input,
                    result.PolicyId,
                    result.PolicyVersion,
                    operationId));
            }
            return true;
        }

        private static Guid CreateAllocationId(
            Guid operationId,
            AIModelAutomaticWorkAllocationDecision decision)
        {
            string value = operationId.ToString("N") + "|" +
                decision.ContributionId.ToString("N") + "|" +
                decision.DestinationType + "|" +
                decision.ProjectId + "|" +
                (decision.ObjectiveId ?? string.Empty) + "|" +
                decision.Amount.ToString(
                    System.Globalization.CultureInfo.InvariantCulture);
            using (SHA256 hash = SHA256.Create())
            {
                byte[] bytes = hash.ComputeHash(Encoding.UTF8.GetBytes(value));
                byte[] guidBytes = new byte[16];
                Array.Copy(bytes, guidBytes, guidBytes.Length);
                return new Guid(guidBytes);
            }
        }

        private static string CreateFingerprint(
            AIModelAutomaticWorkAllocationInput input,
            AIModelAutomaticWorkAllocationResult result)
        {
            return input.WeekIdentity.CampaignId + "|" +
                input.WeekIdentity.OwnerCompanyId + "|" +
                input.WeekIdentity.Date.Year.ToString(
                    System.Globalization.CultureInfo.InvariantCulture) + "|" +
                input.WeekIdentity.Date.Month.ToString(
                    System.Globalization.CultureInfo.InvariantCulture) + "|" +
                input.WeekIdentity.Date.Week.ToString(
                    System.Globalization.CultureInfo.InvariantCulture) + "|" +
                input.ModelId + "|" + input.SpecializationId + "|" +
                (input.SourceVersionNumber.HasValue
                    ? input.SourceVersionNumber.Value.ToString(
                        System.Globalization.CultureInfo.InvariantCulture)
                    : "-") + "|" +
                (input.SourceVersionId ?? string.Empty) + "|" +
                input.LedgerRevision.ToString(
                    System.Globalization.CultureInfo.InvariantCulture) + "|" +
                input.BudgetRevision.ToString(
                    System.Globalization.CultureInfo.InvariantCulture) + "|" +
                result.PolicyId + "|" +
                result.PolicyVersion.ToString(
                    System.Globalization.CultureInfo.InvariantCulture) + "|" +
                string.Join(",", input.Offers.Select(offer =>
                    offer.Contribution.ContributionId.ToString("N") + ":" +
                    offer.Contribution.TrainingProjectId + ":" +
                    offer.Contribution.SourceEventId + ":" +
                    offer.UnallocatedWork.ToString(
                        System.Globalization.CultureInfo.InvariantCulture) + ":" +
                    offer.MaximumAllocatableWork.ToString(
                        System.Globalization.CultureInfo.InvariantCulture))) + "|" +
                string.Join(",", input.Destinations.Select(destination =>
                    AIModelAutomaticWorkAllocationInput.CreateDestinationKey(destination) + ":" +
                    destination.RemainingWork.ToString(
                        System.Globalization.CultureInfo.InvariantCulture) + ":" +
                    destination.AvailableCapacity.ToString(
                        System.Globalization.CultureInfo.InvariantCulture))) + "|" +
                string.Join(";", result.Decisions.Select(decision =>
                    decision.ContributionId.ToString("N") + ":" +
                    decision.DestinationType + ":" + decision.ProjectId + ":" +
                    (decision.ObjectiveId ?? string.Empty) + ":" +
                    decision.Amount.ToString(
                        System.Globalization.CultureInfo.InvariantCulture)));
        }
    }

    public sealed class AIModelWorkAllocationLedgerEntry
    {
        public Guid AllocationId { get; }
        public Guid OperationId { get; }
        public Guid ContributionId { get; }
        public AIModelWorkAllocationDestinationType DestinationType { get; }
        public string DestinationProjectId { get; }
        public string ObjectiveId { get; }
        public decimal Amount { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string ModelId { get; }
        public string SpecializationId { get; }
        public int? SourceVersionNumber { get; }
        public string SourceVersionId { get; }
        public AIModelTrainingWeekIdentity AllocationWeekIdentity { get; }
        public AIModelGameDate AllocationDate { get; }
        public string PolicyId { get; }
        public int PolicyVersion { get; }

        internal AIModelWorkAllocationLedgerEntry(
            Guid allocationId,
            AIModelAutomaticWorkAllocationDecision decision,
            AIModelAutomaticWorkAllocationInput input,
            string policyId,
            int policyVersion,
            Guid operationId)
        {
            AllocationId = allocationId;
            OperationId = operationId;
            ContributionId = decision.ContributionId;
            DestinationType = decision.DestinationType;
            DestinationProjectId = decision.ProjectId;
            ObjectiveId = decision.ObjectiveId;
            Amount = decision.Amount;
            CampaignId = input.WeekIdentity.CampaignId;
            OwnerCompanyId = input.WeekIdentity.OwnerCompanyId;
            ModelId = input.ModelId;
            SpecializationId = input.SpecializationId;
            SourceVersionNumber = input.SourceVersionNumber;
            SourceVersionId = input.SourceVersionId;
            AllocationWeekIdentity = input.WeekIdentity;
            AllocationDate = input.WeekIdentity.Date;
            PolicyId = policyId;
            PolicyVersion = policyVersion;
        }
    }
}
