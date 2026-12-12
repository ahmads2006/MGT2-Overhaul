using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;

namespace MGT2_OverhaulMod.Systems.AIResearch.Work
{
    public enum AIResearchWorkFrameKind
    {
        Vanilla,
        AIResearch,
        Blocked
    }

    public sealed class AIResearchWorkService : IModSystem
    {
        public const int ResearcherProfession = 7;

        private readonly object _sessionsLock = new object();
        private readonly Dictionary<int, int> _activeSessions = new Dictionary<int, int>();
        private readonly Func<AIResearchDepartmentManager> _departmentManagerProvider;
        private readonly Func<AIResearchProgressProcessor> _progressProcessorProvider;
        private readonly Func<AIResearchDepartmentSelectionManager> _selectionsProvider;
        private readonly EventBus _events;
        private readonly object _diagnosticsLock = new object();
        private readonly HashSet<long> _loggedWorkCycles = new HashSet<long>();
        private readonly HashSet<long> _loggedEligibility = new HashSet<long>();
        private readonly HashSet<long> _loggedAIFrames = new HashSet<long>();
        private readonly HashSet<long> _loggedContributionPairs = new HashSet<long>();
        private readonly Guid _contributionEpoch = Guid.NewGuid();
        private readonly ThreadLocal<Stack<WorkFrame>> _workFrames =
            new ThreadLocal<Stack<WorkFrame>>(() => new Stack<WorkFrame>());
        private readonly ThreadLocal<Stack<WorkCycleToken>> _workCycles =
            new ThreadLocal<Stack<WorkCycleToken>>(() => new Stack<WorkCycleToken>());
        private long _nextContributionSequence;
        private long _processedContributionCount;
        private long _publishedContributionCount;
        private long _unavailableContributionCount;
        private long _unprocessedContributionCount;
        private int _processorUnavailableWarningLogged;
        private int _unprocessedWarningLogged;
        private int _invalidWorkAmountWarningLogged;
        private int _invalidDirectCycleWarningLogged;
        private bool _initialized;

        public AIResearchWorkService(
            Func<AIResearchDepartmentManager> departmentManagerProvider,
            EventBus events = null,
            Func<AIResearchProgressProcessor> progressProcessorProvider = null,
            Func<AIResearchDepartmentSelectionManager> selectionsProvider = null)
        {
            _departmentManagerProvider = departmentManagerProvider ??
                throw new ArgumentNullException(nameof(departmentManagerProvider));
            _events = events;
            _progressProcessorProvider = progressProcessorProvider;
            _selectionsProvider = selectionsProvider;
        }

        public string Id => "AIResearch.Work";
        public string Name => "AI Researcher Work Integration";
        public int Priority => 6;

        public bool UpdateWorkPatchInstalled { get; private set; }
        public bool WorkForschungPatchInstalled { get; private set; }
        public bool TaskWorkPatchInstalled { get; private set; }
        public bool TaskPrerequisiteBypassPatchInstalled { get; private set; }
        public bool CanScheduleDirectAIWork =>
            _initialized &&
            UpdateWorkPatchInstalled &&
            WorkForschungPatchInstalled &&
            TaskWorkPatchInstalled &&
            TaskPrerequisiteBypassPatchInstalled &&
            IsContributionProcessorAvailable;
        public Guid ContributionEpoch => _contributionEpoch;
        public long ProcessedContributionCount => Interlocked.Read(ref _processedContributionCount);
        public long UnavailableContributionCount => Interlocked.Read(ref _unavailableContributionCount);
        public long UnprocessedContributionCount => Interlocked.Read(ref _unprocessedContributionCount);
        public bool IsContributionProcessorAvailable
        {
            get
            {
                if (_progressProcessorProvider != null)
                {
                    try
                    {
                        return _progressProcessorProvider()?.IsAvailable == true;
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogError($"[AIResearchWork] Could not query progress processor availability: {ex}");
                        return false;
                    }
                }

                return _events != null &&
                    _events.GetSubscriberCount<AIResearchWorkContribution>() > 0;
            }
        }
        public int ActiveSessionCount { get { lock (_sessionsLock) { return _activeSessions.Count; } } }
        public int CurrentWorkFrameDepth => _workFrames.Value.Count;
        public AIResearchWorkFrameKind? CurrentWorkFrameKind =>
            _workFrames.Value.Count == 0 ? (AIResearchWorkFrameKind?)null : _workFrames.Value.Peek().Kind;

        public void Initialize()
        {
            _initialized = true;
        }

        public void SetPatchInstallationStatus(
            bool updateWork,
            bool workForschung,
            bool taskWork,
            bool taskPrerequisiteBypass = false)
        {
            UpdateWorkPatchInstalled = updateWork;
            WorkForschungPatchInstalled = workForschung;
            TaskWorkPatchInstalled = taskWork;
            TaskPrerequisiteBypassPatchInstalled = taskPrerequisiteBypass;
        }

        public void OnNewGame()
        {
            ClearSessions();
            ClearDiagnosticMarkers();
        }

        public void OnSaveLoaded()
        {
            ClearSessions();
            ClearDiagnosticMarkers();
        }
        public void OnDayPassed(int day, int month, int year) { }
        public void OnMonthPassed(int month, int year) { }
        public void OnSave() { }

        public void OnShutdown()
        {
            ClearSessions();
            lock (_diagnosticsLock)
            {
                ClearDiagnosticMarkers_NoLock();
            }
            _initialized = false;
        }

        public WorkCycleToken BeginUpdateWorkCycle(
            int employeeId,
            int roomId,
            int physicalRoomType,
            int profession,
            int assignedRoomId = -1)
        {
            WorkCycleToken token = new WorkCycleToken(this, employeeId, roomId);
            _workCycles.Value.Push(token);
            LogUpdateWorkCycleOnce(employeeId, roomId, physicalRoomType, profession, assignedRoomId);
            ReconcileEmployeeAssignment(
                employeeId,
                roomId,
                physicalRoomType,
                profession,
                assignedRoomId);
            return token;
        }

        public bool ShouldSkipUpdateWork(
            int roomId,
            int physicalRoomType,
            bool foreignTranspilerPresent = false)
        {
            if (foreignTranspilerPresent && IsKnownOrUnverifiableAIIdentity(roomId, physicalRoomType))
                return true;

            if (UpdateWorkPatchInstalled &&
                WorkForschungPatchInstalled &&
                TaskWorkPatchInstalled &&
                TaskPrerequisiteBypassPatchInstalled)
                return false;

            return IsKnownOrUnverifiableAIIdentity(roomId, physicalRoomType);
        }

        public static bool ShouldFailClosedWithoutService(
            int roomId,
            int physicalRoomType,
            AIResearchDepartmentManager manager)
        {
            if (physicalRoomType != AIResearchDepartmentManager.ResearchRoomPhysicalType)
                return false;

            try
            {
                return manager == null ||
                    manager.ResolveIdentity(roomId, physicalRoomType, out _, out _) !=
                    DepartmentIdentityResolution.None;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchWork] Could not verify room {roomId} without the work service; blocking physical type-2 research: {ex}");
                return true;
            }
        }

        public static bool ShouldBypassVanillaResearchTaskPrerequisites(
            bool validAIIdentity,
            bool assignedToDepartment)
        {
            return validAIIdentity && assignedToDepartment;
        }

        public static bool CanExecuteDirectAIWork(
            AIResearchWorkFrameKind frameKind,
            bool assignedToDepartment,
            bool workstationAllocated,
            bool vanillaSchedulerAllowsWork)
        {
            return frameKind == AIResearchWorkFrameKind.AIResearch &&
                assignedToDepartment &&
                workstationAllocated &&
                vanillaSchedulerAllowsWork;
        }

        public static bool IsValidProfession(int profession)
        {
            return profession >= 0 && profession <= 7;
        }

        public static bool TryCalculateBaseResearchWork(
            float researchSkill,
            int workstationQuality,
            float randomFraction,
            out float workAmount)
        {
            workAmount = 0f;
            if (researchSkill < 0f ||
                float.IsNaN(researchSkill) ||
                float.IsInfinity(researchSkill) ||
                randomFraction < 0f ||
                randomFraction > 1f ||
                float.IsNaN(randomFraction) ||
                float.IsInfinity(randomFraction))
            {
                return false;
            }

            float vanillaResearchRoll = 0.1f + researchSkill * 0.1f * randomFraction;
            float workstationQualityMultiplier =
                1f + (workstationQuality - 1f) / 10f;
            workAmount = vanillaResearchRoll * workstationQualityMultiplier;
            return workAmount > 0f &&
                !float.IsNaN(workAmount) &&
                !float.IsInfinity(workAmount);
        }

        public static float GetProfessionProductivityFactor(
            int profession,
            float researcherMultiplier)
        {
            if (!IsValidProfession(profession) ||
                profession != ResearcherProfession ||
                researcherMultiplier < 1f ||
                float.IsNaN(researcherMultiplier) ||
                float.IsInfinity(researcherMultiplier))
            {
                return 1f;
            }

            return researcherMultiplier;
        }

        public static float ApplyProfessionProductivityFactor(
            float vanillaResearchWork,
            int profession,
            float researcherMultiplier)
        {
            return vanillaResearchWork *
                GetProfessionProductivityFactor(profession, researcherMultiplier);
        }

        public WorkFrameToken EnterResearchWork(
            int employeeId,
            int roomId,
            int physicalRoomType,
            int profession,
            bool assignedToRoom,
            Func<bool> revalidateAssignment = null,
            int assignedRoomId = -1)
        {
            AIResearchWorkFrameKind kind = ResolveFrameKind(
                employeeId, roomId, physicalRoomType, profession, assignedToRoom);
            LogWorkEligibility(
                employeeId, profession, assignedRoomId, roomId, physicalRoomType, assignedToRoom, kind);
            if (kind == AIResearchWorkFrameKind.AIResearch)
                LogAIWorkFrameOnce(employeeId, roomId, profession, assignedRoomId);
            var frame = new WorkFrame(
                employeeId,
                roomId,
                kind,
                physicalRoomType,
                profession,
                assignedToRoom,
                revalidateAssignment);
            Stack<WorkFrame> stack = _workFrames.Value;
            stack.Push(frame);
            return new WorkFrameToken(this, stack, frame);
        }

        public bool ShouldRunWorkForschung(WorkFrameToken token)
        {
            if (token == null || token.Frame.Kind == AIResearchWorkFrameKind.Blocked)
                return false;

            if (token.Frame.Kind != AIResearchWorkFrameKind.AIResearch)
                return true;

            if (UpdateWorkPatchInstalled &&
                WorkForschungPatchInstalled &&
                TaskWorkPatchInstalled &&
                TaskPrerequisiteBypassPatchInstalled &&
                IsContributionProcessorAvailable)
                return true;

            RecordUnavailableContribution(
                !TaskPrerequisiteBypassPatchInstalled
                    ? "The AI UpdateWork task-prerequisite bypass is not installed."
                    : !TaskWorkPatchInstalled
                        ? "The taskForschung.Work safety patch is not installed."
                        : "AI research progress processor is unavailable.");
            return false;
        }

        public bool TryPublishWorkContribution(float workAmount, Action onAccepted = null)
        {
            Stack<WorkFrame> stack = _workFrames.Value;
            if (stack.Count == 0 || stack.Peek().Kind == AIResearchWorkFrameKind.Vanilla)
                return false;

            WorkFrame frame = stack.Peek();
            if (frame.Kind == AIResearchWorkFrameKind.Blocked)
                return true;

            if (!_initialized)
            {
                RecordUnavailableContribution("AI researcher work service is not initialized.");
                return true;
            }

            if (workAmount <= 0f || float.IsNaN(workAmount) || float.IsInfinity(workAmount))
            {
                if (Interlocked.Exchange(ref _invalidWorkAmountWarningLogged, 1) == 0)
                    Plugin.Log?.LogWarning($"[AIResearchWork] Rejected invalid work amount for employee {frame.EmployeeId}; vanilla research remains suppressed.");
                return true;
            }

            if (!IsContributionProcessorAvailable || _events == null)
            {
                RecordUnavailableContribution(
                    _events == null
                        ? "AI work contribution EventBus is unavailable."
                        : "AI research progress processor is unavailable.");
                return true;
            }

            try
            {
                bool started;
                lock (_sessionsLock)
                {
                    started = !_activeSessions.TryGetValue(frame.EmployeeId, out int existingDepartment) ||
                        existingDepartment != frame.DepartmentId;
                    _activeSessions[frame.EmployeeId] = frame.DepartmentId;
                }

                if (started)
                    _events?.Publish(new AIResearchWorkSessionStartedEvent(frame.EmployeeId, frame.DepartmentId));

                long sequence = Interlocked.Increment(ref _nextContributionSequence);
                if (sequence <= 0)
                {
                    RecordUnavailableContribution("AI work contribution sequence is exhausted.");
                    return true;
                }

                string selectedNodeId = GetSelectedNodeIdForPublication(frame.DepartmentId);
                var contribution = new AIResearchWorkContribution(
                    _contributionEpoch,
                    sequence,
                    frame.EmployeeId,
                    frame.DepartmentId,
                    workAmount,
                    frame.EmployeeProfession,
                    frame.PhysicalRoomType,
                    frame.AssignedToDepartment,
                    frame.RevalidateAssignment,
                    selectedNodeId,
                    onAccepted);
                _events.Publish(contribution);
                long publishedCount = Interlocked.Increment(ref _publishedContributionCount);

                if (contribution.ProcessingStatus == AIResearchContributionStatus.Pending)
                {
                    contribution.Complete(
                        AIResearchContributionStatus.Rejected,
                        "No progress processor acknowledged the contribution.");
                    Interlocked.Increment(ref _unprocessedContributionCount);
                    if (Interlocked.Exchange(ref _unprocessedWarningLogged, 1) == 0)
                    {
                        Plugin.Log?.LogError(
                            "[AIResearchWork] A contribution was emitted without processor acknowledgement; it was not counted and vanilla research remains suppressed.");
                    }
                }
                else if (contribution.ProcessingStatus == AIResearchContributionStatus.Applied)
                {
                    Interlocked.Increment(ref _processedContributionCount);
                }
                LogContributionOutcomeOnce(frame, contribution, publishedCount);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchWork] Failed to route work for employee {frame.EmployeeId} in department {frame.DepartmentId}; vanilla research remains suppressed: {ex}");
            }

            return true;
        }

        public bool TryPublishDirectWorkContribution(
            float workAmount,
            int employeeId,
            int departmentId,
            Action onAccepted = null)
        {
            Stack<WorkCycleToken> cycles = _workCycles.Value;
            Stack<WorkFrame> frames = _workFrames.Value;
            if (cycles.Count == 0 ||
                frames.Count == 0 ||
                frames.Peek().Kind != AIResearchWorkFrameKind.AIResearch ||
                frames.Peek().EmployeeId != employeeId ||
                frames.Peek().DepartmentId != departmentId ||
                !cycles.Peek().TryConsumeAIWork(employeeId, departmentId))
            {
                if (Interlocked.Exchange(ref _invalidDirectCycleWarningLogged, 1) == 0)
                {
                    Plugin.Log?.LogWarning(
                        $"[AIResearchWork] Suppressed direct AI contribution outside a unique UpdateWork cycle: employee={employeeId}, department={departmentId}.");
                }
                return true;
            }

            return TryPublishWorkContribution(workAmount, onAccepted);
        }

        private string GetSelectedNodeIdForPublication(int departmentId)
        {
            if (_selectionsProvider == null)
                return null;

            try
            {
                return _selectionsProvider()?.GetSelectedNodeId(departmentId);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchWork] Could not read selected project for department {departmentId} while creating diagnostics: {ex}");
                return null;
            }
        }

        private void LogWorkEligibility(
            int employeeId,
            int profession,
            int assignedRoomId,
            int resolvedRoomId,
            int physicalRoomType,
            bool assignedToRoom,
            AIResearchWorkFrameKind frameKind)
        {
            DepartmentIdentityResolution identity;
            string identityReason = null;
            try
            {
                AIResearchDepartmentManager manager = _departmentManagerProvider();
                identity = manager != null
                    ? manager.ResolveIdentity(resolvedRoomId, physicalRoomType, out _, out identityReason)
                    : DepartmentIdentityResolution.Invalid;
                if (manager == null)
                    identityReason = "AI research department manager is unavailable.";
            }
            catch (Exception ex)
            {
                identity = DepartmentIdentityResolution.Invalid;
                identityReason = $"Department identity lookup failed: {ex.GetType().Name}.";
            }

            if (identity == DepartmentIdentityResolution.None &&
                frameKind == AIResearchWorkFrameKind.Vanilla)
                return;

            string rejectionReason = frameKind == AIResearchWorkFrameKind.AIResearch
                ? "<none>"
                : identity == DepartmentIdentityResolution.Invalid
                    ? identityReason ?? "Department identity is invalid."
                    : !IsValidProfession(profession)
                        ? $"Employee profession {profession} is outside the supported range 0-7."
                        : !assignedToRoom || assignedRoomId != resolvedRoomId
                            ? $"Employee is not assigned to resolved department room {resolvedRoomId}."
                            : "The AI work frame was blocked by fail-closed validation.";
            long key = DiagnosticKey(employeeId, resolvedRoomId);
            lock (_diagnosticsLock)
            {
                if (!_loggedEligibility.Add(key))
                    return;
            }

            bool eligible = frameKind == AIResearchWorkFrameKind.AIResearch;
            Plugin.Log?.LogInfo(
                $"[AIResearchWork] Eligibility: employee={employeeId}, profession={profession}, " +
                $"assignedRoom={assignedRoomId}, resolvedRoom={resolvedRoomId}, physicalRoomType={physicalRoomType}, " +
                $"departmentIdentity={identity}, frame={frameKind}, eligible={eligible}, reason='{rejectionReason}'.");
        }

        private void LogAIWorkFrameOnce(int employeeId, int departmentId, int profession, int assignedRoomId)
        {
            long key = DiagnosticKey(employeeId, departmentId);
            lock (_diagnosticsLock)
            {
                if (!_loggedAIFrames.Add(key))
                    return;
            }
            Plugin.Log?.LogInfo(
                $"[AIResearchWork] AI work frame entered: employee={employeeId}, department={departmentId}, " +
                $"profession={profession}, assignedRoom={assignedRoomId}.");
        }

        private void LogContributionOutcomeOnce(
            WorkFrame frame,
            AIResearchWorkContribution contribution,
            long publishedCount)
        {
            long key = DiagnosticKey(frame.EmployeeId, frame.DepartmentId);
            bool firstForPair;
            lock (_diagnosticsLock)
                firstForPair = _loggedContributionPairs.Add(key);

            if (!firstForPair && publishedCount % 100 != 0)
                return;

            Plugin.Log?.LogInfo(
                $"[AIResearchWork] Contribution publication: id={contribution.ContributionEpoch:N}:{contribution.ContributionSequence}, " +
                $"employee={frame.EmployeeId}, department={frame.DepartmentId}, node='{contribution.ResearchNodeId ?? "<none>"}', " +
                $"rawWork={contribution.WorkAmount:R}, status={contribution.ProcessingStatus}, " +
                $"outcome='{contribution.ProcessingMessage ?? "<unacknowledged>"}', publishedTotal={publishedCount}.");
        }

        private static long DiagnosticKey(int employeeId, int departmentId)
        {
            return ((long)employeeId << 32) | (uint)departmentId;
        }

        private void ClearDiagnosticMarkers()
        {
            lock (_diagnosticsLock)
                ClearDiagnosticMarkers_NoLock();
        }

        private void ClearDiagnosticMarkers_NoLock()
        {
            _loggedEligibility.Clear();
            _loggedWorkCycles.Clear();
            _loggedAIFrames.Clear();
            _loggedContributionPairs.Clear();
            _processorUnavailableWarningLogged = 0;
            _unprocessedWarningLogged = 0;
            _invalidWorkAmountWarningLogged = 0;
            _invalidDirectCycleWarningLogged = 0;
        }

        private void LogUpdateWorkCycleOnce(
            int employeeId,
            int resolvedRoomId,
            int physicalRoomType,
            int profession,
            int assignedRoomId)
        {
            DepartmentIdentityResolution identity;
            string reason = null;
            try
            {
                AIResearchDepartmentManager manager = _departmentManagerProvider();
                identity = manager != null
                    ? manager.ResolveIdentity(resolvedRoomId, physicalRoomType, out _, out reason)
                    : DepartmentIdentityResolution.Invalid;
                if (manager == null)
                    reason = "AI research department manager is unavailable.";
            }
            catch (Exception ex)
            {
                identity = DepartmentIdentityResolution.Invalid;
                reason = $"Department identity lookup failed: {ex.GetType().Name}.";
            }

            if (identity == DepartmentIdentityResolution.None)
                return;

            long key = DiagnosticKey(employeeId, resolvedRoomId);
            lock (_diagnosticsLock)
            {
                if (!_loggedWorkCycles.Add(key))
                    return;
            }

            bool professionEligible = IsValidProfession(profession);
            bool assignmentMatches = assignedRoomId == resolvedRoomId;
            Plugin.Log?.LogInfo(
                $"[AIResearchWork] UpdateWork cycle observed: employee={employeeId}, profession={profession}, " +
                $"assignedRoom={assignedRoomId}, resolvedRoom={resolvedRoomId}, physicalRoomType={physicalRoomType}, " +
                $"departmentIdentity={identity}, eligibleCandidate={identity == DepartmentIdentityResolution.Valid && professionEligible && assignmentMatches}, " +
                $"reason='{(identity != DepartmentIdentityResolution.Valid ? reason ?? "Department identity is invalid." : !professionEligible ? $"Profession {profession} is outside the supported range 0-7." : !assignmentMatches ? "Assigned room does not match resolved room." : "<none>")}'.");
        }

        private void RecordUnavailableContribution(string reason)
        {
            Interlocked.Increment(ref _unavailableContributionCount);
            if (Interlocked.Exchange(ref _processorUnavailableWarningLogged, 1) == 0)
            {
                Plugin.Log?.LogError(
                    $"[AIResearchWork] AI work is fail-closed and cannot be processed: {reason} Vanilla research remains suppressed.");
            }
        }

        public bool IsAIResearchFrameActive =>
            _workFrames.Value.Count > 0 && _workFrames.Value.Peek().Kind == AIResearchWorkFrameKind.AIResearch;

        public bool ShouldSuppressVanillaTaskWork =>
            _workFrames.Value.Count > 0 && _workFrames.Value.Peek().Kind != AIResearchWorkFrameKind.Vanilla;

        public void EndDepartmentSessions(int departmentId)
        {
            List<KeyValuePair<int, int>> ended;
            lock (_sessionsLock)
            {
                ended = _activeSessions.Where(session => session.Value == departmentId).ToList();
                foreach (KeyValuePair<int, int> session in ended)
                    _activeSessions.Remove(session.Key);
            }

            PublishEnded(ended);
        }

        public void EndEmployeeSessionForEmployee(int employeeId)
        {
            EndEmployeeSession(employeeId);
        }

        public void EndAllSessions()
        {
            ClearSessions();
        }

        public bool HasSession(int employeeId, int departmentId)
        {
            lock (_sessionsLock)
                return _activeSessions.TryGetValue(employeeId, out int currentDepartment) &&
                    currentDepartment == departmentId;
        }

        private AIResearchWorkFrameKind ResolveFrameKind(
            int employeeId,
            int roomId,
            int physicalRoomType,
            int profession,
            bool assignedToRoom)
        {
            try
            {
                AIResearchDepartmentManager manager = _departmentManagerProvider();
                if (manager == null)
                    return physicalRoomType == AIResearchDepartmentManager.ResearchRoomPhysicalType
                        ? AIResearchWorkFrameKind.Blocked
                        : AIResearchWorkFrameKind.Vanilla;

                DepartmentIdentityResolution identity = manager.ResolveIdentity(
                    roomId,
                    physicalRoomType,
                    out AIResearchDepartmentRecord department,
                    out _);
                if (identity == DepartmentIdentityResolution.None)
                    return AIResearchWorkFrameKind.Vanilla;
                if (identity == DepartmentIdentityResolution.Invalid)
                    return AIResearchWorkFrameKind.Blocked;

                if (department.PhysicalRoomType != AIResearchDepartmentManager.ResearchRoomPhysicalType ||
                    physicalRoomType != AIResearchDepartmentManager.ResearchRoomPhysicalType)
                    return AIResearchWorkFrameKind.Blocked;

                if (employeeId < 0 || !IsValidProfession(profession) || !assignedToRoom)
                    return AIResearchWorkFrameKind.Blocked;

                return AIResearchWorkFrameKind.AIResearch;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchWork] Could not verify department identity for room {roomId}; vanilla research is blocked when physical type is Research: {ex}");
                return physicalRoomType == AIResearchDepartmentManager.ResearchRoomPhysicalType
                    ? AIResearchWorkFrameKind.Blocked
                    : AIResearchWorkFrameKind.Vanilla;
            }
        }

        private bool IsKnownOrUnverifiableAIIdentity(int roomId, int physicalRoomType)
        {
            if (physicalRoomType != AIResearchDepartmentManager.ResearchRoomPhysicalType)
                return false;

            try
            {
                AIResearchDepartmentManager manager = _departmentManagerProvider();
                return manager == null ||
                    manager.ResolveIdentity(roomId, physicalRoomType, out _, out _) !=
                    DepartmentIdentityResolution.None;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchWork] Could not verify room {roomId} while checking fail-closed protection: {ex}");
                return true;
            }
        }

        private void ReconcileEmployeeAssignment(
            int employeeId,
            int roomId,
            int physicalRoomType,
            int profession,
            int assignedRoomId)
        {
            if (employeeId < 0)
                return;

            bool assignedToAIResearch = false;
            int departmentId = roomId;
            try
            {
                AIResearchDepartmentManager manager = _departmentManagerProvider();
                assignedToAIResearch =
                    IsValidProfession(profession) &&
                    assignedRoomId == roomId &&
                    physicalRoomType == AIResearchDepartmentManager.ResearchRoomPhysicalType &&
                    manager != null &&
                    manager.ResolveIdentity(
                        roomId,
                        physicalRoomType,
                        out AIResearchDepartmentRecord department,
                        out _) == DepartmentIdentityResolution.Valid &&
                    department.PhysicalRoomType == AIResearchDepartmentManager.ResearchRoomPhysicalType;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchWork] Could not reconcile employee {employeeId}'s department assignment: {ex}");
            }

            if (!assignedToAIResearch)
            {
                EndEmployeeSession(employeeId);
                return;
            }

            List<KeyValuePair<int, int>> ended = null;
            lock (_sessionsLock)
            {
                if (_activeSessions.TryGetValue(employeeId, out int priorDepartment) &&
                    priorDepartment != departmentId)
                {
                    _activeSessions.Remove(employeeId);
                    ended = new List<KeyValuePair<int, int>>
                    {
                        new KeyValuePair<int, int>(employeeId, priorDepartment)
                    };
                }
            }
            PublishEnded(ended);
        }

        private void CompleteUpdateWorkCycle(WorkCycleToken token, bool isDoingWork, int currentRoomId)
        {
            if (token == null)
                return;

            RemoveExactCycle(_workCycles.Value, token);
            if (currentRoomId != token.RoomId || !isDoingWork)
                EndEmployeeSession(token.EmployeeId);
        }

        private static void RemoveExactCycle(Stack<WorkCycleToken> cycles, WorkCycleToken token)
        {
            if (cycles.Count == 0)
                return;

            if (ReferenceEquals(cycles.Peek(), token))
            {
                cycles.Pop();
                return;
            }

            WorkCycleToken[] current = cycles.ToArray();
            cycles.Clear();
            for (int i = current.Length - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(current[i], token))
                    cycles.Push(current[i]);
            }
        }

        private void EndEmployeeSession(int employeeId)
        {
            KeyValuePair<int, int>? ended = null;
            lock (_sessionsLock)
            {
                if (_activeSessions.TryGetValue(employeeId, out int departmentId))
                {
                    _activeSessions.Remove(employeeId);
                    ended = new KeyValuePair<int, int>(employeeId, departmentId);
                }
            }

            if (ended.HasValue)
                PublishEnded(new[] { ended.Value });
        }

        private void ClearSessions()
        {
            List<KeyValuePair<int, int>> ended;
            lock (_sessionsLock)
            {
                ended = _activeSessions.ToList();
                _activeSessions.Clear();
            }
            PublishEnded(ended);
        }

        private void PublishEnded(IEnumerable<KeyValuePair<int, int>> ended)
        {
            if (ended == null)
                return;

            foreach (KeyValuePair<int, int> session in ended)
                _events?.Publish(new AIResearchWorkSessionEndedEvent(session.Key, session.Value));
        }

        private void RemoveExactFrame(Stack<WorkFrame> stack, WorkFrame frame)
        {
            if (stack.Count == 0)
                return;

            if (ReferenceEquals(stack.Peek(), frame))
            {
                stack.Pop();
                return;
            }

            WorkFrame[] current = stack.ToArray();
            stack.Clear();
            for (int i = current.Length - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(current[i], frame))
                    stack.Push(current[i]);
            }
        }

        internal sealed class WorkFrame
        {
            public int EmployeeId { get; }
            public int DepartmentId { get; }
            public AIResearchWorkFrameKind Kind { get; }
            public int PhysicalRoomType { get; }
            public int EmployeeProfession { get; }
            public bool AssignedToDepartment { get; }
            public Func<bool> RevalidateAssignment { get; }

            public WorkFrame(
                int employeeId,
                int departmentId,
                AIResearchWorkFrameKind kind,
                int physicalRoomType,
                int employeeProfession,
                bool assignedToDepartment,
                Func<bool> revalidateAssignment)
            {
                EmployeeId = employeeId;
                DepartmentId = departmentId;
                Kind = kind;
                PhysicalRoomType = physicalRoomType;
                EmployeeProfession = employeeProfession;
                AssignedToDepartment = assignedToDepartment;
                RevalidateAssignment = revalidateAssignment;
            }
        }

        public sealed class WorkFrameToken : IDisposable
        {
            private AIResearchWorkService _owner;
            private readonly Stack<WorkFrame> _stack;
            private int _disposed;
            private readonly WorkFrame _frame;

            internal WorkFrameToken(AIResearchWorkService owner, Stack<WorkFrame> stack, WorkFrame frame)
            {
                _owner = owner;
                _stack = stack;
                _frame = frame;
            }

            public AIResearchWorkFrameKind Kind => _frame.Kind;
            internal WorkFrame Frame => _frame;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                    return;

                AIResearchWorkService owner = Interlocked.Exchange(ref _owner, null);
                owner?.RemoveExactFrame(_stack, _frame);
            }
        }

        public sealed class WorkCycleToken : IDisposable
        {
            private AIResearchWorkService _owner;
            private int _disposed;
            private readonly int _employeeId;
            private readonly int _roomId;
            private int _aiWorkConsumed;

            internal WorkCycleToken(AIResearchWorkService owner, int employeeId, int roomId)
            {
                _owner = owner;
                _employeeId = employeeId;
                _roomId = roomId;
            }

            internal int EmployeeId => _employeeId;
            internal int RoomId => _roomId;
            internal bool IsDisposed => Volatile.Read(ref _disposed) != 0;
            internal bool TryConsumeAIWork(int employeeId, int roomId)
            {
                return !IsDisposed &&
                    employeeId == _employeeId &&
                    roomId == _roomId &&
                    Interlocked.CompareExchange(ref _aiWorkConsumed, 1, 0) == 0;
            }

            public void Dispose(bool isDoingWork, int currentRoomId)
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                    return;

                AIResearchWorkService owner = Interlocked.Exchange(ref _owner, null);
                owner?.CompleteUpdateWorkCycle(this, isDoingWork, currentRoomId);
            }

            public void Dispose()
            {
                Dispose(false, _roomId);
            }
        }
    }
}
