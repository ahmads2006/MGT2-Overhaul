using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelDepartmentAssignmentManager
    {
        private readonly AIModelManager _models;
        private readonly AIResearchDepartmentManager _departments;
        private Dictionary<string, AIModelTaskAssignment> _tasks =
            new Dictionary<string, AIModelTaskAssignment>(StringComparer.Ordinal);

        internal AIModelDepartmentAssignmentManager(
            AIModelManager models,
            AIResearchDepartmentManager departments)
        {
            _models = models ?? throw new ArgumentNullException(nameof(models));
            _departments = departments ?? throw new ArgumentNullException(nameof(departments));
        }

        public bool TryAssign(
            int departmentId,
            int livePhysicalRoomType,
            string projectId,
            out string error)
        {
            AIModelTaskOperationResult result = _models.TryAssignModelTrainingTask(
                departmentId,
                livePhysicalRoomType,
                projectId);
            error = result.Error;
            return result.Succeeded;
        }

        public AIModelTaskOperationResult TryAssignTechnologyObjective(
            int departmentId,
            int livePhysicalRoomType,
            string objectiveId)
        {
            return _models.TryAssignTechnologyTask(
                departmentId,
                livePhysicalRoomType,
                objectiveId);
        }

        public AIModelTaskOperationResult TryPauseTask(
            int departmentId,
            int livePhysicalRoomType,
            string expectedTaskId = null,
            long? expectedRevision = null)
        {
            return _models.TryPauseDepartmentTask(
                departmentId,
                livePhysicalRoomType,
                expectedTaskId,
                expectedRevision);
        }

        public AIModelTaskOperationResult TryResumeTask(
            int departmentId,
            int livePhysicalRoomType,
            string taskId,
            long? expectedRevision = null)
        {
            return _models.TryResumeDepartmentTask(
                departmentId,
                livePhysicalRoomType,
                taskId,
                expectedRevision);
        }

        public AIModelTaskOperationResult TryCompleteTask(
            string taskId,
            long expectedRevision)
        {
            return _models.TryCompleteTask(taskId, expectedRevision);
        }

        public AIModelTaskOperationResult TryInvalidateTask(
            string taskId,
            long expectedRevision)
        {
            return _models.TryInvalidateTask(taskId, expectedRevision);
        }

        public bool TryRemoveAssignment(
            int departmentId,
            int livePhysicalRoomType,
            out string error)
        {
            AIModelTaskOperationResult result = TryPauseTask(
                departmentId,
                livePhysicalRoomType);
            error = result.Error;
            return result.Succeeded;
        }

        public bool TryGetAssignment(
            int departmentId,
            int livePhysicalRoomType,
            out string projectId,
            out string error)
        {
            AIModelTaskOperationResult result = TryGetActiveTask(
                departmentId,
                livePhysicalRoomType,
                out AIModelTaskAssignment task,
                out error);
            projectId = result.Succeeded &&
                task.Identity.Type == AIModelTaskType.ModelTraining
                ? task.Identity.ProjectId
                : null;
            if (result.Succeeded && projectId == null)
            {
                error = "The department is assigned to technology development, not model training.";
                return false;
            }
            return result.Succeeded && projectId != null;
        }

        public AIModelTaskOperationResult TryGetActiveTask(
            int departmentId,
            int livePhysicalRoomType,
            out AIModelTaskAssignment task,
            out string error)
        {
            return _models.TryGetActiveDepartmentTask(
                departmentId,
                livePhysicalRoomType,
                out task,
                out error);
        }

        public bool TryGetTask(
            string taskId,
            out AIModelTaskAssignment task)
        {
            lock (_models.SyncRoot)
            {
                if (!_tasks.TryGetValue(taskId ?? string.Empty, out task) ||
                    !_models.IsTaskOwnedByCurrentContext_NoLock(task))
                {
                    task = null;
                    return false;
                }
                return true;
            }
        }

        internal AIModelTaskAssignment GetActiveTask_NoLock(int departmentId)
        {
            return _tasks.Values.FirstOrDefault(task =>
                task.State == AIModelTaskLifecycleState.Active &&
                task.DepartmentId == departmentId);
        }

        internal AIModelTaskAssignment[] GetActiveTasks_NoLock(int departmentId)
        {
            return _tasks.Values
                .Where(task =>
                    task.State == AIModelTaskLifecycleState.Active &&
                    task.DepartmentId == departmentId)
                .OrderBy(task => task.Identity.TaskId, StringComparer.Ordinal)
                .ToArray();
        }

        internal AIModelTaskAssignment[] GetActiveTasksForTask_NoLock(string taskId)
        {
            return _tasks.Values
                .Where(task =>
                    task.State == AIModelTaskLifecycleState.Active &&
                    string.Equals(
                        task.Identity.TaskId,
                        taskId,
                        StringComparison.Ordinal))
                .OrderBy(task => task.DepartmentId)
                .ToArray();
        }

        internal bool IsCurrentModelTrainingTask_NoLock(
            int departmentId,
            string taskId,
            long taskRevision,
            string projectId)
        {
            AIModelTaskAssignment[] departmentTasks = GetActiveTasks_NoLock(departmentId);
            AIModelTaskAssignment[] taskBindings = GetActiveTasksForTask_NoLock(taskId);
            return departmentTasks.Length == 1 &&
                taskBindings.Length == 1 &&
                departmentTasks[0].Revision == taskRevision &&
                taskBindings[0].Revision == taskRevision &&
                departmentTasks[0].Identity.Type == AIModelTaskType.ModelTraining &&
                string.Equals(
                    departmentTasks[0].Identity.TaskId,
                    taskId,
                    StringComparison.Ordinal) &&
                string.Equals(
                    departmentTasks[0].Identity.ProjectId,
                    projectId,
                    StringComparison.Ordinal);
        }

        internal bool TryGetAssignedProjectId(int departmentId, out string projectId)
        {
            lock (_models.SyncRoot)
            {
                AIModelTaskAssignment task = _tasks.Values.FirstOrDefault(candidate =>
                    candidate.State == AIModelTaskLifecycleState.Active &&
                    candidate.DepartmentId == departmentId &&
                    candidate.Identity.Type == AIModelTaskType.ModelTraining);
                projectId = task?.Identity.ProjectId;
                return task != null;
            }
        }

        internal bool IsAssignedToProject(int departmentId, string projectId)
        {
            return TryGetAssignedProjectId(departmentId, out string assignedProjectId) &&
                string.Equals(assignedProjectId, projectId, StringComparison.Ordinal);
        }

        internal bool HasAssignmentForProject(string projectId)
        {
            lock (_models.SyncRoot)
            {
                return _tasks.Values.Any(task =>
                    task.State == AIModelTaskLifecycleState.Active &&
                    task.Identity.Type == AIModelTaskType.ModelTraining &&
                    string.Equals(task.Identity.ProjectId, projectId, StringComparison.Ordinal));
            }
        }

        internal AIModelTaskOperationResult Assign_NoLock(
            int departmentId,
            AIModelTaskIdentity identity)
        {
            AIModelTaskAssignment task = _tasks.TryGetValue(
                identity.TaskId,
                out AIModelTaskAssignment existingTask)
                ? existingTask
                : null;

            if (task != null && !task.Identity.HasSameTarget(identity))
            {
                return Operation(
                    AIModelTaskOperationStatus.Conflict,
                    task,
                    "Task ID is already registered for a different exact target identity.");
            }
            if (task != null &&
                (task.State == AIModelTaskLifecycleState.Completed ||
                 task.State == AIModelTaskLifecycleState.Invalidated))
            {
                return Operation(
                    AIModelTaskOperationStatus.InvalidTransition,
                    task,
                    $"A {task.State} task cannot be assigned or resumed.");
            }

            AIModelTaskAssignment activeElsewhere = _tasks.Values.FirstOrDefault(candidate =>
                candidate.State == AIModelTaskLifecycleState.Active &&
                candidate.Identity.TaskId == identity.TaskId &&
                candidate.DepartmentId != departmentId);
            if (activeElsewhere != null)
            {
                return Operation(
                    AIModelTaskOperationStatus.TaskAssignedElsewhere,
                    activeElsewhere,
                    "This task is already active in another department.");
            }

            AIModelTaskAssignment currentDepartmentTask = _tasks.Values.FirstOrDefault(candidate =>
                candidate.State == AIModelTaskLifecycleState.Active &&
                candidate.DepartmentId == departmentId);
            if (currentDepartmentTask != null &&
                currentDepartmentTask.Identity.TaskId == identity.TaskId)
            {
                return Operation(
                    AIModelTaskOperationStatus.AlreadyActive,
                    currentDepartmentTask,
                    null);
            }

            var staged = new Dictionary<string, AIModelTaskAssignment>(
                _tasks,
                StringComparer.Ordinal);
            if (currentDepartmentTask != null)
            {
                staged[currentDepartmentTask.Identity.TaskId] =
                    currentDepartmentTask.Transition(
                        AIModelTaskLifecycleState.Paused,
                        AIModelTaskLifecycleReason.ReplacedByPlayer,
                        null);
            }

            AIModelTaskAssignment assigned = task == null
                ? new AIModelTaskAssignment(
                    identity,
                    AIModelTaskLifecycleState.Active,
                    AIModelTaskLifecycleReason.None,
                    departmentId,
                    1)
                : task.Transition(
                    AIModelTaskLifecycleState.Active,
                    AIModelTaskLifecycleReason.None,
                    departmentId);
            staged[identity.TaskId] = assigned;
            _tasks = staged;
            return Operation(
                AIModelTaskOperationStatus.Succeeded,
                assigned,
                null);
        }

        internal AIModelTaskOperationResult Pause_NoLock(
            int departmentId,
            string expectedTaskId,
            long? expectedRevision)
        {
            AIModelTaskAssignment current = _tasks.Values.FirstOrDefault(task =>
                task.State == AIModelTaskLifecycleState.Active &&
                task.DepartmentId == departmentId);
            if (current == null)
                return Operation(
                    AIModelTaskOperationStatus.NoActiveTask,
                    null,
                    "The department has no active AI task.");
            if (expectedTaskId != null &&
                !string.Equals(current.Identity.TaskId, expectedTaskId, StringComparison.Ordinal))
                return Operation(
                    AIModelTaskOperationStatus.StaleRevision,
                    current,
                    "The department's active task no longer matches the expected task.");
            if (expectedRevision.HasValue && current.Revision != expectedRevision.Value)
                return Operation(
                    AIModelTaskOperationStatus.StaleRevision,
                    current,
                    "The task revision is stale.");

            var staged = new Dictionary<string, AIModelTaskAssignment>(
                _tasks,
                StringComparer.Ordinal);
            AIModelTaskAssignment paused = current.Transition(
                AIModelTaskLifecycleState.Paused,
                AIModelTaskLifecycleReason.ExplicitlyPaused,
                null);
            staged[current.Identity.TaskId] = paused;
            _tasks = staged;
            return Operation(AIModelTaskOperationStatus.Succeeded, paused, null);
        }

        internal AIModelTaskOperationResult Resume_NoLock(
            int departmentId,
            AIModelTaskIdentity currentIdentity,
            string taskId,
            long? expectedRevision)
        {
            if (!_tasks.TryGetValue(taskId ?? string.Empty, out AIModelTaskAssignment task))
                return Operation(
                    AIModelTaskOperationStatus.TaskNotFound,
                    null,
                    "The requested task is not registered.");
            if (expectedRevision.HasValue && task.Revision != expectedRevision.Value)
                return Operation(
                    AIModelTaskOperationStatus.StaleRevision,
                    task,
                    "The task revision is stale.");
            if (!task.Identity.HasSameTarget(currentIdentity))
                return Operation(
                    AIModelTaskOperationStatus.InvalidIdentity,
                    task,
                    "The requested task no longer matches its exact live target identity.");
            if (task.State != AIModelTaskLifecycleState.Paused)
                return Operation(
                    task.State == AIModelTaskLifecycleState.Active
                        ? AIModelTaskOperationStatus.TaskAssignedElsewhere
                        : AIModelTaskOperationStatus.InvalidTransition,
                    task,
                    $"A {task.State} task cannot be resumed.");

            return Assign_NoLock(departmentId, currentIdentity);
        }

        internal AIModelTaskOperationResult TransitionTask_NoLock(
            AIModelTaskIdentity identity,
            AIModelTaskLifecycleState state,
            AIModelTaskLifecycleReason reason)
        {
            if (!_tasks.TryGetValue(identity.TaskId, out AIModelTaskAssignment task))
                return Operation(AIModelTaskOperationStatus.TaskNotFound, null, "Task is not registered.");
            if (!task.Identity.HasSameTarget(identity))
                return Operation(
                    AIModelTaskOperationStatus.InvalidIdentity,
                    task,
                    "Task identity does not match the registered target.");
            if (task.State == AIModelTaskLifecycleState.Completed ||
                task.State == AIModelTaskLifecycleState.Invalidated)
                return task.State == state
                    ? Operation(AIModelTaskOperationStatus.AlreadyInState, task, null)
                    : Operation(
                        AIModelTaskOperationStatus.InvalidTransition,
                        task,
                        "A terminal task cannot transition to another lifecycle state.");
            if (state == AIModelTaskLifecycleState.Active ||
                state == AIModelTaskLifecycleState.Paused)
                return Operation(
                    AIModelTaskOperationStatus.InvalidTransition,
                    task,
                    "Active and Paused transitions require a validated department binding operation.");

            var staged = new Dictionary<string, AIModelTaskAssignment>(
                _tasks,
                StringComparer.Ordinal);
            AIModelTaskAssignment transitioned = task.Transition(state, reason, null);
            staged[identity.TaskId] = transitioned;
            _tasks = staged;
            return Operation(AIModelTaskOperationStatus.Succeeded, transitioned, null);
        }

        internal Dictionary<int, string> CaptureAssignments()
        {
            lock (_models.SyncRoot)
            {
                return _tasks.Values
                    .Where(task =>
                        task.State == AIModelTaskLifecycleState.Active &&
                        task.Identity.Type == AIModelTaskType.ModelTraining &&
                        task.DepartmentId.HasValue)
                    .OrderBy(task => task.DepartmentId.Value)
                    .ToDictionary(
                        task => task.DepartmentId.Value,
                        task => task.Identity.ProjectId);
            }
        }

        internal AIModelTaskAssignment[] CaptureTasks()
        {
            lock (_models.SyncRoot)
            {
                return _tasks.Values
                    .OrderBy(task => task.Identity.TaskId, StringComparer.Ordinal)
                    .ToArray();
            }
        }

        internal void RestoreTasks(IEnumerable<AIModelTaskAssignment> tasks)
        {
            if (tasks == null)
                throw new ArgumentNullException(nameof(tasks));

            var staged = new Dictionary<string, AIModelTaskAssignment>(
                StringComparer.Ordinal);
            foreach (AIModelTaskAssignment task in tasks)
            {
                if (task == null || !staged.TryAddCompat(task.Identity.TaskId, task))
                    throw new InvalidOperationException("Persisted task assignments contain a null or duplicate task.");
            }

            lock (_models.SyncRoot)
                _tasks = staged;
        }

        internal void PublishAssignments(IDictionary<int, string> assignments)
        {
            lock (_models.SyncRoot)
            {
                _tasks = PrepareAssignments_NoLock(assignments, null);
            }
        }

        internal Dictionary<string, AIModelTaskAssignment> PrepareAssignments(
            IDictionary<int, string> assignments,
            IDictionary<string, AIModelTrainingProject> candidateProjects)
        {
            lock (_models.SyncRoot)
                return PrepareAssignments_NoLock(assignments, candidateProjects);
        }

        private Dictionary<string, AIModelTaskAssignment> PrepareAssignments_NoLock(
            IDictionary<int, string> assignments,
            IDictionary<string, AIModelTrainingProject> candidateProjects)
        {
            var staged = new Dictionary<string, AIModelTaskAssignment>(
                _tasks,
                StringComparer.Ordinal);
            var desired = new Dictionary<string, KeyValuePair<int, AIModelTaskIdentity>>(
                StringComparer.Ordinal);
            foreach (KeyValuePair<int, string> assignment in assignments
                .OrderBy(item => item.Key))
            {
                if (!_models.TryCreateModelTrainingTaskIdentity_NoLock(
                        assignment.Value,
                        candidateProjects,
                        out AIModelTaskIdentity identity,
                        out _))
                    continue;
                if (!desired.ContainsKey(identity.TaskId))
                    desired.Add(
                        identity.TaskId,
                        new KeyValuePair<int, AIModelTaskIdentity>(
                            assignment.Key,
                            identity));
            }

            foreach (AIModelTaskAssignment active in staged.Values
                .Where(task =>
                    task.State == AIModelTaskLifecycleState.Active &&
                    task.Identity.Type == AIModelTaskType.ModelTraining)
                .ToArray())
            {
                if (!desired.TryGetValue(
                        active.Identity.TaskId,
                        out KeyValuePair<int, AIModelTaskIdentity> target) ||
                    target.Key != active.DepartmentId.Value)
                {
                    staged[active.Identity.TaskId] = active.Transition(
                        AIModelTaskLifecycleState.Paused,
                        AIModelTaskLifecycleReason.ExplicitlyPaused,
                        null);
                }
            }

            foreach (KeyValuePair<string, KeyValuePair<int, AIModelTaskIdentity>> item in desired
                .OrderBy(item => item.Value.Key))
            {
                int departmentId = item.Value.Key;
                AIModelTaskIdentity identity = item.Value.Value;
                if (!staged.TryGetValue(identity.TaskId, out AIModelTaskAssignment task))
                {
                    staged.Add(identity.TaskId, new AIModelTaskAssignment(
                        identity,
                        AIModelTaskLifecycleState.Active,
                        AIModelTaskLifecycleReason.None,
                        departmentId,
                        1));
                }
                else if (!task.Identity.HasSameTarget(identity) ||
                    task.State == AIModelTaskLifecycleState.Completed ||
                    task.State == AIModelTaskLifecycleState.Invalidated)
                {
                    continue;
                }
                else if (task.State != AIModelTaskLifecycleState.Active ||
                    task.DepartmentId != departmentId)
                {
                    staged[identity.TaskId] = task.Transition(
                        AIModelTaskLifecycleState.Active,
                        AIModelTaskLifecycleReason.None,
                        departmentId);
                }
                else
                {
                    staged[identity.TaskId] = task;
                }
            }

            foreach (AIModelTaskAssignment task in staged.Values.ToArray())
            {
                if ((task.State != AIModelTaskLifecycleState.Active &&
                     task.State != AIModelTaskLifecycleState.Paused) ||
                    task.Identity.Type != AIModelTaskType.ModelTraining)
                    continue;
                if (_models.TryGetProjectState_NoLock(
                        task.Identity.ProjectId,
                        candidateProjects,
                        out AIModelTrainingProject project) &&
                    (project.State == AIModelTrainingProjectState.TrainingCompleted ||
                     project.State == AIModelTrainingProjectState.EvaluatedPassed ||
                     project.State == AIModelTrainingProjectState.Released))
                {
                    staged[task.Identity.TaskId] = task.Transition(
                        AIModelTaskLifecycleState.Completed,
                        AIModelTaskLifecycleReason.TargetCompleted,
                        null);
                }
            }

            return staged;
        }

        internal void RestoreLegacyAssignments(IDictionary<int, string> assignments)
        {
            lock (_models.SyncRoot)
            {
                _tasks = new Dictionary<string, AIModelTaskAssignment>(
                    StringComparer.Ordinal);
                foreach (KeyValuePair<int, string> assignment in assignments
                    .OrderBy(item => item.Key))
                {
                    if (!_models.TryCreateModelTrainingTaskIdentity_NoLock(
                            assignment.Value,
                            out AIModelTaskIdentity identity,
                            out _))
                        continue;
                    if (_tasks.ContainsKey(identity.TaskId))
                        continue;
                    _tasks[identity.TaskId] = new AIModelTaskAssignment(
                        identity,
                        AIModelTaskLifecycleState.Active,
                        AIModelTaskLifecycleReason.None,
                        assignment.Key,
                        1);
                }
            }
        }

        internal void RemoveAssignmentsForProject(string projectId)
        {
            lock (_models.SyncRoot)
            {
                var staged = new Dictionary<string, AIModelTaskAssignment>(
                    _tasks,
                    StringComparer.Ordinal);
                foreach (AIModelTaskAssignment task in staged.Values
                    .Where(task => task.Identity.Type == AIModelTaskType.ModelTraining &&
                        string.Equals(task.Identity.ProjectId, projectId, StringComparison.Ordinal) &&
                        (task.State == AIModelTaskLifecycleState.Active ||
                         task.State == AIModelTaskLifecycleState.Paused))
                    .ToArray())
                {
                    staged[task.Identity.TaskId] = task.Transition(
                        AIModelTaskLifecycleState.Invalidated,
                        AIModelTaskLifecycleReason.ProjectCancelled,
                        null);
                }
                _tasks = staged;
            }
        }

        internal void OnDepartmentIdentityInvalidated(int departmentId)
        {
            lock (_models.SyncRoot)
            {
                AIModelTaskAssignment task = _tasks.Values.FirstOrDefault(candidate =>
                    candidate.State == AIModelTaskLifecycleState.Active &&
                    candidate.DepartmentId == departmentId);
                if (task == null)
                    return;
                _tasks[task.Identity.TaskId] = task.Transition(
                    AIModelTaskLifecycleState.Paused,
                    AIModelTaskLifecycleReason.DepartmentInvalidated,
                    null);
            }
        }

        internal void RemoveInvalidDepartments()
        {
            int[] ids;
            lock (_models.SyncRoot)
                ids = _tasks.Values
                    .Where(task => task.State == AIModelTaskLifecycleState.Active &&
                        task.DepartmentId.HasValue)
                    .Select(task => task.DepartmentId.Value)
                    .Distinct()
                    .ToArray();
            foreach (int id in ids)
            {
                if (_departments.ResolveIdentity(
                        id,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        out _,
                        out _) != DepartmentIdentityResolution.Valid)
                {
                    OnDepartmentIdentityInvalidated(id);
                }
            }
        }

        internal void ResetState()
        {
            lock (_models.SyncRoot)
                _tasks = new Dictionary<string, AIModelTaskAssignment>(
                    StringComparer.Ordinal);
        }

        internal Dictionary<string, AIModelTaskAssignment> PrepareTasks(
            IEnumerable<AIModelTaskAssignment> tasks)
        {
            return (tasks ?? Enumerable.Empty<AIModelTaskAssignment>())
                .ToDictionary(task => task.Identity.TaskId, StringComparer.Ordinal);
        }

        internal void PublishTasks_NoLock(
            Dictionary<string, AIModelTaskAssignment> tasks)
        {
            _tasks = tasks;
        }

        internal AIModelTaskOperationResult GetTask_NoLock(string taskId)
        {
            return _tasks.TryGetValue(taskId ?? string.Empty, out AIModelTaskAssignment task)
                ? Operation(AIModelTaskOperationStatus.Succeeded, task, null)
                : Operation(AIModelTaskOperationStatus.TaskNotFound, null, "Task is not registered.");
        }

        internal void InvalidateTechnologyObjective_NoLock(
            string objectiveId,
            AIModelTaskLifecycleReason reason)
        {
            AIModelTaskAssignment task = _tasks.Values.FirstOrDefault(candidate =>
                candidate.Identity.Type == AIModelTaskType.TechnologyDevelopment &&
                string.Equals(
                    candidate.Identity.ObjectiveId,
                    objectiveId,
                    StringComparison.Ordinal) &&
                (candidate.State == AIModelTaskLifecycleState.Active ||
                 candidate.State == AIModelTaskLifecycleState.Paused));
            if (task == null)
                return;
            _tasks[task.Identity.TaskId] = task.Transition(
                AIModelTaskLifecycleState.Invalidated,
                reason,
                null);
        }

        private static AIModelTaskOperationResult Operation(
            AIModelTaskOperationStatus status,
            AIModelTaskAssignment task,
            string error)
        {
            return new AIModelTaskOperationResult(status, task, error);
        }
    }
}
