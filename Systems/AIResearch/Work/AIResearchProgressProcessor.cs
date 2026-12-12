using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using MGT2_OverhaulMod.Systems.AIResearch.Models;

namespace MGT2_OverhaulMod.Systems.AIResearch.Work
{
    public sealed class AIResearchProgressProcessor : IModSystem
    {
        private const int RecentContributionWindow = 4096;

        private readonly object _deduplicationLock = new object();
        private readonly object _diagnosticsLock = new object();
        private readonly HashSet<long> _recentSequences = new HashSet<long>();
        private readonly SortedSet<long> _sequenceOrder = new SortedSet<long>();
        private readonly HashSet<string> _loggedOutcomes = new HashSet<string>(StringComparer.Ordinal);
        private readonly AIResearchDepartmentManager _departments;
        private readonly IAIResearchService _research;
        private readonly EventBus _events;
        private readonly Guid _expectedContributionEpoch;
        private EventBus.SubscriptionToken _subscription;
        private long _highestSequence;
        private long _acceptedCount;
        private long _rejectedCount;
        private long _duplicateCount;
        private long _outcomeLogCount;
        private string _availabilityFailure;
        private string _lastRejection;

        public AIResearchProgressProcessor(
            AIResearchDepartmentManager departments,
            AIResearchDepartmentSelectionManager selections,
            IAIResearchService research,
            EventBus events,
            Guid expectedContributionEpoch)
        {
            _departments = departments ?? throw new ArgumentNullException(nameof(departments));
            if (selections == null)
                throw new ArgumentNullException(nameof(selections));
            _research = research ?? throw new ArgumentNullException(nameof(research));
            _events = events;
            _expectedContributionEpoch = expectedContributionEpoch;
        }

        public string Id => "AIResearch.ProgressProcessor";
        public string Name => "AI Research Progress Processor";
        public int Priority => 6;
        public bool IsAvailable => _subscription != null && !_subscription.IsDisposed;
        public string AvailabilityFailure => _availabilityFailure;
        public string LastRejection => _lastRejection;
        public long AcceptedCount => Interlocked.Read(ref _acceptedCount);
        public long RejectedCount => Interlocked.Read(ref _rejectedCount);
        public long DuplicateCount => Interlocked.Read(ref _duplicateCount);
        public int TrackedContributionCount
        {
            get { lock (_deduplicationLock) { return _recentSequences.Count; } }
        }

        public void Initialize()
        {
            if (_events == null || _expectedContributionEpoch == Guid.Empty)
            {
                _availabilityFailure = _events == null
                    ? "The contribution EventBus is unavailable."
                    : "The work-contribution epoch is invalid.";
                Plugin.Log?.LogError($"[AIResearchProgress] Processor unavailable: {_availabilityFailure}");
                return;
            }

            _subscription = _events.Subscribe<AIResearchWorkContribution>(ProcessContribution);
            if (_subscription == null)
            {
                _availabilityFailure = "Could not register the AI work-contribution subscription.";
                Plugin.Log?.LogError($"[AIResearchProgress] Processor unavailable: {_availabilityFailure}");
                return;
            }

            _availabilityFailure = null;
            Plugin.Log?.LogInfo("[AIResearchProgress] Contribution processor is ready.");
        }

        public void OnNewGame()
        {
            ResetOutcomeDiagnostics();
        }

        public void OnSaveLoaded()
        {
            ResetOutcomeDiagnostics();
        }

        public void OnDayPassed(int day, int month, int year)
        {
        }

        public void OnMonthPassed(int month, int year)
        {
        }

        public void OnSave()
        {
        }

        public void OnShutdown()
        {
            _subscription?.Dispose();
            _subscription = null;
            _availabilityFailure = "The contribution processor has shut down.";
            ResetOutcomeDiagnostics();
        }

        private void ProcessContribution(AIResearchWorkContribution contribution)
        {
            if (contribution == null)
                return;

            try
            {
                if (!IsAvailable)
                {
                    Reject(contribution, _availabilityFailure ?? "The contribution subscription is unavailable.");
                    return;
                }

                if (contribution.ContributionEpoch != _expectedContributionEpoch ||
                    contribution.ContributionSequence <= 0)
                {
                    Reject(contribution, "Contribution identity does not match the active work service.");
                    return;
                }

                ContributionIdState idState = RegisterContributionId(contribution.ContributionSequence);
                if (idState != ContributionIdState.New)
                {
                    if (idState == ContributionIdState.Duplicate)
                    {
                        Interlocked.Increment(ref _duplicateCount);
                        string duplicateReason = "Contribution ID was already observed.";
                        contribution.Complete(AIResearchContributionStatus.Duplicate, duplicateReason);
                        string duplicateNodeId = contribution.ResearchNodeId;
                        decimal duplicateProgress = GetProgress(duplicateNodeId);
                        LogOutcome(
                            contribution,
                            AIResearchContributionStatus.Duplicate,
                            duplicateReason,
                            duplicateNodeId,
                            duplicateProgress,
                            duplicateProgress);
                    }
                    else
                    {
                        Reject(contribution, "Contribution is older than the bounded replay-protection window.");
                    }
                    return;
                }

                if (contribution.EmployeeId < 0 ||
                    !AIResearchWorkService.IsValidProfession(contribution.EmployeeProfession) ||
                    !contribution.AssignedToDepartment ||
                    contribution.RevalidateAssignment == null ||
                    !contribution.RevalidateAssignment())
                {
                    Reject(contribution, "Employee eligibility or current room assignment could not be revalidated.");
                    return;
                }

                string identityReason = null;
                DepartmentIdentityResolution identity = contribution.PhysicalRoomType !=
                    AIResearchDepartmentManager.ResearchRoomPhysicalType
                    ? DepartmentIdentityResolution.Invalid
                    : _departments.ResolveIdentity(
                        contribution.DepartmentId,
                        contribution.PhysicalRoomType,
                        out _,
                        out identityReason);
                if (identity != DepartmentIdentityResolution.Valid)
                {
                    Reject(contribution, identityReason ?? "The AI department identity is stale or invalid.");
                    return;
                }

                string publishedNodeId = contribution.ResearchNodeId;
                if (string.IsNullOrWhiteSpace(publishedNodeId))
                {
                    Reject(contribution, "The contribution has no published research node ID.");
                    return;
                }

                if (!TryConvertWorkAmount(contribution.WorkAmount, out decimal workAmount))
                {
                    Reject(contribution, "The contribution amount is not a finite positive decimal value.");
                    return;
                }

                ResearchNodeDefinition publishedDefinition = _research.Definitions?
                    .FirstOrDefault(definition =>
                        definition != null &&
                        string.Equals(definition.Id, publishedNodeId, StringComparison.Ordinal));
                ResearchNodeState publishedState = _research.GetNodeState(publishedNodeId);
                if (publishedDefinition == null ||
                    publishedDefinition.WorkCost <= 0m ||
                    publishedState == null ||
                    publishedState.Definition == null ||
                    !string.Equals(
                        publishedState.Definition.Id,
                        publishedNodeId,
                        StringComparison.Ordinal))
                {
                    Reject(contribution, "The published research node is unknown or invalid.");
                    return;
                }

                if (publishedState.Status != ResearchNodeStatus.Available &&
                    publishedState.Status != ResearchNodeStatus.Active)
                {
                    Reject(contribution, publishedState.LockReason ??
                        $"The published node is {publishedState.Status} and cannot receive work.");
                    return;
                }

                decimal progressBefore = publishedState.WorkCompleted;
                AIResearchOperationResult result = _research.ApplyResearchWork(
                    publishedNodeId,
                    workAmount,
                    contribution.DepartmentId);
                if (!result.IsSuccess)
                {
                    Reject(contribution, result.Message);
                    return;
                }

                contribution.Complete(AIResearchContributionStatus.Applied, result.Message);
                Interlocked.Increment(ref _acceptedCount);
                try
                {
                    contribution.ApplyAcceptedSideEffect();
                }
                catch (Exception sideEffectException)
                {
                    Plugin.Log?.LogError(
                        $"[AIResearchProgress] Accepted contribution {contribution.ContributionEpoch:N}:{contribution.ContributionSequence}, " +
                        $"but its post-acceptance employee side effect failed: {sideEffectException}");
                }

                decimal progressAfter = GetProgress(publishedNodeId);
                LogOutcome(
                    contribution,
                    AIResearchContributionStatus.Applied,
                    result.Message,
                    publishedNodeId,
                    progressBefore,
                    progressAfter);
            }
            catch (Exception ex)
            {
                Reject(contribution, $"Contribution processing failed: {ex.GetType().Name}.");
                Plugin.Log?.LogError(
                    $"[AIResearchProgress] Failed to process contribution {contribution.ContributionEpoch:N}:{contribution.ContributionSequence}; vanilla research remains suppressed: {ex}");
            }
        }

        private ContributionIdState RegisterContributionId(long sequence)
        {
            lock (_deduplicationLock)
            {
                if (_recentSequences.Contains(sequence))
                    return ContributionIdState.Duplicate;

                if (_highestSequence > RecentContributionWindow &&
                    sequence <= _highestSequence - RecentContributionWindow)
                    return ContributionIdState.TooOld;

                _recentSequences.Add(sequence);
                _sequenceOrder.Add(sequence);
                if (sequence > _highestSequence)
                    _highestSequence = sequence;

                long minimumRetained = Math.Max(0, _highestSequence - RecentContributionWindow);
                while (_sequenceOrder.Count > 0 && _sequenceOrder.Min <= minimumRetained)
                {
                    long expired = _sequenceOrder.Min;
                    _sequenceOrder.Remove(expired);
                    _recentSequences.Remove(expired);
                }

                return ContributionIdState.New;
            }
        }

        private void Reject(AIResearchWorkContribution contribution, string reason)
        {
            string message = string.IsNullOrWhiteSpace(reason) ? "Contribution was rejected." : reason;
            contribution.Complete(AIResearchContributionStatus.Rejected, message);
            _lastRejection = message;
            Interlocked.Increment(ref _rejectedCount);
            string nodeId = contribution.ResearchNodeId;
            decimal progress = GetProgress(nodeId);
            LogOutcome(
                contribution,
                AIResearchContributionStatus.Rejected,
                message,
                nodeId,
                progress,
                progress);
        }

        private decimal GetProgress(string nodeId)
        {
            if (string.IsNullOrWhiteSpace(nodeId))
                return 0m;
            try
            {
                return _research.GetNodeState(nodeId)?.WorkCompleted ?? 0m;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchProgress] Could not read progress for node '{nodeId}' while logging contribution outcome: {ex}");
                return 0m;
            }
        }

        private void LogOutcome(
            AIResearchWorkContribution contribution,
            AIResearchContributionStatus status,
            string reason,
            string targetNodeId,
            decimal progressBefore,
            decimal progressAfter)
        {
            long outcomeCount = Interlocked.Increment(ref _outcomeLogCount);
            string outcomeKey = $"{contribution.DepartmentId}|{targetNodeId}|{status}|{reason}";
            bool firstForOutcome;
            lock (_diagnosticsLock)
                firstForOutcome = _loggedOutcomes.Add(outcomeKey);

            if (!firstForOutcome && outcomeCount % 100 != 0)
                return;

            Plugin.Log?.LogInfo(
                $"[AIResearchProgress] Contribution {status}: id={contribution.ContributionEpoch:N}:{contribution.ContributionSequence}, " +
                $"department={contribution.DepartmentId}, employee={contribution.EmployeeId}, " +
                $"targetNode='{targetNodeId ?? "<none>"}', " +
                $"progress={progressBefore:0.##}->{progressAfter:0.##}, reason='{reason ?? "<none>"}', " +
                $"accepted={AcceptedCount}, rejected={RejectedCount}, duplicates={DuplicateCount}.");
        }

        private void ResetOutcomeDiagnostics()
        {
            lock (_diagnosticsLock)
                _loggedOutcomes.Clear();
            Interlocked.Exchange(ref _outcomeLogCount, 0);
        }

        internal static bool TryConvertWorkAmount(float amount, out decimal converted)
        {
            converted = 0m;
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount))
                return false;

            string invariantValue = amount.ToString("R", CultureInfo.InvariantCulture);
            return decimal.TryParse(
                       invariantValue,
                       NumberStyles.Float,
                       CultureInfo.InvariantCulture,
                       out converted) &&
                   converted > 0m;
        }

        private enum ContributionIdState
        {
            New,
            Duplicate,
            TooOld
        }
    }
}
