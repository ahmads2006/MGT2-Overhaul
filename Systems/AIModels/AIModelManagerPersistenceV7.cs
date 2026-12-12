using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    internal static partial class AIModelManagerPersistence
    {
        private static IEnumerable<AIModelTaskContribution> GetPersistedTaskContributions(
            AIModelManager.AIModelManagerState state)
        {
            var representedIds = new HashSet<Guid>(
                state.TaskContributions.Select(item => item.ContributionId));
            return state.TaskContributions.Concat(
                state.TrainingContributions
                    .Where(item => !representedIds.Contains(item.ContributionId))
                    .Select(AIModelTaskContribution.CreateLegacyUnbound));
        }

        private static JObject SerializeTaskAssignment(AIModelTaskAssignment task)
        {
            AIModelTaskIdentity identity = task.Identity;
            return new JObject
            {
                ["TaskId"] = identity.TaskId,
                ["Type"] = identity.Type.ToString(),
                ["CampaignId"] = identity.CampaignId,
                ["OwnerCompanyId"] = identity.OwnerCompanyId,
                ["ProjectId"] = identity.ProjectId,
                ["ModelId"] = identity.ModelId,
                ["SpecializationId"] = identity.SpecializationId,
                ["SourceVersionNumber"] = identity.SourceVersionNumber.HasValue
                    ? new JValue(identity.SourceVersionNumber.Value)
                    : JValue.CreateNull(),
                ["SourceVersionId"] = identity.SourceVersionId == null
                    ? JValue.CreateNull()
                    : new JValue(identity.SourceVersionId),
                ["ObjectiveId"] = identity.ObjectiveId == null
                    ? JValue.CreateNull()
                    : new JValue(identity.ObjectiveId),
                ["State"] = task.State.ToString(),
                ["Reason"] = task.Reason.ToString(),
                ["DepartmentId"] = task.DepartmentId.HasValue
                    ? new JValue(task.DepartmentId.Value)
                    : JValue.CreateNull(),
                ["Revision"] = task.Revision
            };
        }

        private static JObject SerializeTaskContribution(AIModelTaskContribution contribution)
        {
            var destination = new JObject
            {
                ["ProjectId"] = contribution.Destination.ProjectId,
                ["ModelId"] = contribution.Destination.ModelId,
                ["SpecializationId"] = contribution.Destination.SpecializationId,
                ["SourceVersionNumber"] = contribution.Destination.SourceVersionNumber.HasValue
                    ? new JValue(contribution.Destination.SourceVersionNumber.Value)
                    : JValue.CreateNull(),
                ["SourceVersionId"] = contribution.Destination.SourceVersionId == null
                    ? JValue.CreateNull()
                    : new JValue(contribution.Destination.SourceVersionId)
            };
            if (contribution.Destination is AIModelTechnologyTaskDestination technologyDestination)
            {
                destination["ObjectiveId"] = technologyDestination.ObjectiveId;
                destination["TechnologyId"] = technologyDestination.TechnologyId;
            }

            return new JObject
            {
                ["ContributionId"] = contribution.ContributionId.ToString("D"),
                ["SourceEventId"] = contribution.SourceEventId,
                ["CampaignId"] = contribution.CampaignId,
                ["OwnerCompanyId"] = contribution.OwnerCompanyId,
                ["RoomId"] = contribution.RoomId,
                ["EmployeeId"] = contribution.EmployeeId,
                ["ContributionDate"] = SerializeDate(contribution.ContributionDate),
                ["TaskId"] = contribution.TaskId == null ? JValue.CreateNull() : new JValue(contribution.TaskId),
                ["TaskRevisionAtAcceptance"] = contribution.TaskRevisionAtAcceptance.HasValue
                    ? new JValue(contribution.TaskRevisionAtAcceptance.Value)
                    : JValue.CreateNull(),
                ["TaskType"] = contribution.TaskType.ToString(),
                ["Destination"] = destination,
                ["ContributionValue"] = contribution.ContributionValue,
                ["SkillSnapshot"] = new JObject(contribution.SkillSnapshot
                    .OrderBy(item => item.Key, StringComparer.Ordinal)
                    .Select(item => new JProperty(item.Key, item.Value))),
                ["ProcessorVersion"] = contribution.ProcessorVersion,
                ["IsLegacyUnbound"] = contribution.IsLegacyUnbound
            };
        }

        private static JObject SerializeTechnologyProject(AIModelProjectTechnologyState state)
        {
            return new JObject
            {
                ["ProjectId"] = state.ProjectId,
                ["ModelId"] = state.ModelId,
                ["CampaignId"] = state.CampaignId,
                ["OwnerCompanyId"] = state.OwnerCompanyId,
                ["SpecializationId"] = state.SpecializationId,
                ["SourceVersionNumber"] = state.SourceVersionNumber.HasValue
                    ? new JValue(state.SourceVersionNumber.Value)
                    : JValue.CreateNull(),
                ["SourceVersionId"] = state.SourceVersionId == null
                    ? JValue.CreateNull()
                    : new JValue(state.SourceVersionId),
                ["BaselineStates"] = SerializeTechnologyStateSet(state.BaselineStates),
                ["CandidateStates"] = SerializeTechnologyStateSet(state.CandidateStates),
                ["Objectives"] = new JArray(state.Objectives.Values
                    .OrderBy(item => item.ObjectiveId, StringComparer.Ordinal)
                    .Select(SerializeTechnologyObjective)),
                ["EvidenceLimits"] = new JArray(state.EvidenceLimits
                    .OrderBy(item => item.Key)
                    .Select(item => new JObject
                    {
                        ["ContributionId"] = item.Key.ToString("D"),
                        ["WorkLimit"] = item.Value
                    })),
                ["Allocations"] = new JArray(state.Allocations
                    .OrderBy(item => item.AllocationId)
                    .Select(item => new JObject
                    {
                        ["AllocationId"] = item.AllocationId.ToString("D"),
                        ["ObjectiveId"] = item.ObjectiveId,
                        ["ContributionId"] = item.ContributionId.ToString("D"),
                        ["AllocatedAmount"] = item.AllocatedAmount
                    })),
                ["ProgressionRecords"] = new JArray(state.ProgressionRecords
                    .OrderBy(item => item.OperationDate.Year)
                    .ThenBy(item => item.OperationDate.Month)
                    .ThenBy(item => item.OperationDate.Week)
                    .ThenBy(item => item.OperationId)
                    .Select(SerializeTechnologyProgressionRecord))
            };
        }

        private static JObject SerializeTechnologyStateSet(AIModelTechnologyStateSet stateSet)
        {
            return new JObject
            {
                ["Availability"] = stateSet.Availability.ToString(),
                ["States"] = new JObject(stateSet.States
                    .OrderBy(item => item.Key, StringComparer.Ordinal)
                    .Select(item => new JProperty(item.Key, new JObject
                    {
                        ["IsAcquired"] = item.Value.IsAcquired,
                        ["DevelopmentLevel"] = item.Value.DevelopmentLevel
                    })))
            };
        }

        private static JObject SerializeTechnologyObjective(
            AIModelTechnologyDevelopmentObjective objective)
        {
            return new JObject
            {
                ["ObjectiveId"] = objective.ObjectiveId,
                ["ProjectId"] = objective.ProjectId,
                ["ModelId"] = objective.ModelId,
                ["CampaignId"] = objective.CampaignId,
                ["OwnerCompanyId"] = objective.OwnerCompanyId,
                ["SpecializationId"] = objective.SpecializationId,
                ["SourceVersionNumber"] = objective.SourceVersionNumber.HasValue
                    ? new JValue(objective.SourceVersionNumber.Value)
                    : JValue.CreateNull(),
                ["SourceVersionId"] = objective.SourceVersionId == null
                    ? JValue.CreateNull()
                    : new JValue(objective.SourceVersionId),
                ["TechnologyId"] = objective.TechnologyId,
                ["OperationKind"] = objective.OperationKind.ToString(),
                ["ExpectedStartingState"] = SerializeTechnologyState(objective.ExpectedStartingState),
                ["TargetDevelopmentLevel"] = objective.TargetDevelopmentLevel,
                ["ProgressionPolicyId"] = objective.ProgressionPolicyId,
                ["ProgressionPolicyVersion"] = objective.ProgressionPolicyVersion,
                ["Status"] = objective.Status.ToString(),
                ["LifecycleReason"] = objective.LifecycleReason.ToString()
            };
        }

        private static JObject SerializeTechnologyProgressionRecord(
            AIModelTechnologyProgressionRecord record)
        {
            return new JObject
            {
                ["OperationId"] = record.OperationId.ToString("D"),
                ["ObjectiveId"] = record.ObjectiveId,
                ["ProjectId"] = record.ProjectId,
                ["ModelId"] = record.ModelId,
                ["CampaignId"] = record.CampaignId,
                ["OwnerCompanyId"] = record.OwnerCompanyId,
                ["SpecializationId"] = record.SpecializationId,
                ["TechnologyId"] = record.TechnologyId,
                ["SourceVersionId"] = record.SourceVersionId == null
                    ? JValue.CreateNull()
                    : new JValue(record.SourceVersionId),
                ["PreviousState"] = SerializeTechnologyState(record.PreviousState),
                ["ResultingState"] = SerializeTechnologyState(record.ResultingState),
                ["AllocationIds"] = new JArray(record.AllocationIds
                    .OrderBy(id => id)
                    .Select(id => new JValue(id.ToString("D")))),
                ["ProgressionPolicyId"] = record.ProgressionPolicyId,
                ["ProgressionPolicyVersion"] = record.ProgressionPolicyVersion,
                ["OperationDate"] = SerializeDate(record.OperationDate)
            };
        }

        private static JObject SerializeTechnologyState(AIModelTechnologyState state)
        {
            return new JObject
            {
                ["IsAcquired"] = state.IsAcquired,
                ["DevelopmentLevel"] = state.DevelopmentLevel
            };
        }

        private static bool TryDeserializeV7State(
            JObject root,
            int version,
            Guid campaignId,
            int companyId,
            IReadOnlyDictionary<string, AIModel> models,
            IReadOnlyDictionary<string, AIModelTrainingProject> projects,
            IReadOnlyDictionary<int, string> legacyAssignments,
            IReadOnlyList<AIModelTrainingContribution> legacyContributions,
            IReadOnlyDictionary<Guid, decimal> trainingConsumption,
            AIModelCatalog modelCatalog,
            AIModelTechnologyCatalog technologyCatalog,
            out AIModelTaskAssignment[] tasks,
            out AIModelTaskContribution[] taskContributions,
            out Dictionary<string, AIModelProjectTechnologyState> technologyProjects,
            out string error)
        {
            tasks = Array.Empty<AIModelTaskAssignment>();
            technologyProjects = new Dictionary<string, AIModelProjectTechnologyState>(
                StringComparer.Ordinal);
            error = null;
            taskContributions = legacyContributions
                .Select(AIModelTrainingTaskContribution.CreateLegacyUnbound)
                .Cast<AIModelTaskContribution>()
                .ToArray();

            if (version < 7)
                return true;

            if (root["TechnologyProjects"] is JArray technologyTokens)
            {
                if (technologyTokens.Count > 0 && technologyCatalog == null)
                {
                    error = "AI model registry contains technology state, but no runtime technology catalog is available for safe restoration.";
                    return false;
                }
                foreach (JToken technologyToken in technologyTokens)
                {
                    if (!TryParseTechnologyProject(
                            technologyToken,
                            campaignId,
                            companyId,
                            models,
                            projects,
                            legacyContributions,
                            trainingConsumption,
                            modelCatalog,
                            technologyCatalog,
                            out AIModelProjectTechnologyState technologyProject,
                            out error))
                        return false;
                    if (!technologyProjects.TryAddCompat(
                            technologyProject.ProjectId,
                            technologyProject))
                    {
                        error = $"Duplicate technology project state '{technologyProject.ProjectId}'.";
                        return false;
                    }
                }
            }
            else if (root.Property("TechnologyProjects") != null)
            {
                error = "AI model registry technology project data is malformed.";
                return false;
            }

            if (root["Tasks"] is JArray taskTokens)
            {
                var parsedTasks = new List<AIModelTaskAssignment>();
                foreach (JToken taskToken in taskTokens)
                {
                    if (!TryParseTask(
                            taskToken,
                            campaignId,
                            companyId,
                            models,
                            projects,
                            technologyProjects,
                            out AIModelTaskAssignment task))
                    {
                        error = "AI model registry contains a malformed or conflicting typed task.";
                        return false;
                    }
                    parsedTasks.Add(task);
                }
                if (!TryValidateTasks(parsedTasks, out error))
                    return false;
                var activeTrainingAssignments = parsedTasks
                    .Where(task =>
                        task.State == AIModelTaskLifecycleState.Active &&
                        task.Identity.Type == AIModelTaskType.ModelTraining &&
                        task.DepartmentId.HasValue)
                    .ToDictionary(
                        task => task.DepartmentId.Value,
                        task => task.Identity.ProjectId);
                if (activeTrainingAssignments.Count != legacyAssignments.Count ||
                    activeTrainingAssignments.Any(item =>
                        !legacyAssignments.TryGetValue(item.Key, out string projectId) ||
                        !string.Equals(projectId, item.Value, StringComparison.Ordinal)))
                {
                    error = "AI model registry legacy assignments conflict with typed active training tasks.";
                    return false;
                }
                tasks = parsedTasks.ToArray();
            }
            else if (root.Property("Tasks") != null)
            {
                error = "AI model registry task data is malformed.";
                return false;
            }

            if (root["TaskContributions"] is JArray taskContributionTokens)
            {
                var parsedContributions = new List<AIModelTaskContribution>();
                var contributionIds = new HashSet<Guid>();
                var sourceEvents = new HashSet<string>(StringComparer.Ordinal);
                foreach (JToken contributionToken in taskContributionTokens)
                {
                    if (!TryParseTaskContribution(
                            contributionToken,
                            campaignId,
                            companyId,
                            models,
                            projects,
                            tasks,
                            technologyProjects,
                            legacyContributions,
                            out AIModelTaskContribution contribution) ||
                        !contributionIds.Add(contribution.ContributionId) ||
                        !sourceEvents.Add(contribution.SourceEventId))
                    {
                        error = "AI model registry contains malformed, duplicate, or conflicting typed contribution provenance.";
                        return false;
                    }
                    parsedContributions.Add(contribution);
                }
                taskContributions = parsedContributions.ToArray();
            }
            else if (root.Property("TaskContributions") != null)
            {
                error = "AI model registry task contribution data is malformed.";
                return false;
            }

            return true;
        }

        private static bool TryParseTask(
            JToken token,
            Guid campaignId,
            int companyId,
            IReadOnlyDictionary<string, AIModel> models,
            IReadOnlyDictionary<string, AIModelTrainingProject> projects,
            IReadOnlyDictionary<string, AIModelProjectTechnologyState> technologyProjects,
            out AIModelTaskAssignment task)
        {
            task = null;
            if (!(token is JObject data) ||
                !TryString(data, "TaskId", out string taskId) ||
                !TryEnum(data["Type"], out AIModelTaskType type) ||
                !TryString(data, "CampaignId", out string taskCampaignId) ||
                !string.Equals(taskCampaignId, campaignId.ToString("D"), StringComparison.OrdinalIgnoreCase) ||
                !TryString(data, "OwnerCompanyId", out string ownerCompanyId) ||
                !string.Equals(ownerCompanyId, companyId.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) ||
                !TryString(data, "ProjectId", out string projectId) ||
                !TryString(data, "ModelId", out string modelId) ||
                !TryString(data, "SpecializationId", out string specializationId) ||
                !TryNullableInt(data["SourceVersionNumber"], out int? sourceVersionNumber) ||
                !TryNullableString(data["SourceVersionId"], out string sourceVersionId) ||
                !TryNullableString(data["ObjectiveId"], out string objectiveId) ||
                !TryEnum(data["State"], out AIModelTaskLifecycleState state) ||
                !TryEnum(data["Reason"], out AIModelTaskLifecycleReason reason) ||
                !TryNullableInt(data["DepartmentId"], out int? departmentId) ||
                !TryLong(data, "Revision", out long revision))
                return false;

            try
            {
                AIModelTaskIdentity identity = AIModelTaskIdentity.Restore(
                    taskId,
                    type,
                    taskCampaignId,
                    ownerCompanyId,
                    projectId,
                    modelId,
                    specializationId,
                    sourceVersionNumber,
                    sourceVersionId,
                    objectiveId);

                if (type == AIModelTaskType.ModelTraining)
                {
                    if (!projects.TryGetValue(projectId, out AIModelTrainingProject project) ||
                        !models.TryGetValue(modelId, out AIModel model) ||
                        !string.Equals(project.TargetModelId, model.ModelId, StringComparison.Ordinal) ||
                        !string.Equals(model.TypeId, specializationId, StringComparison.Ordinal) ||
                        project.SourceVersionNumber != sourceVersionNumber ||
                        !string.Equals(project.CampaignId, taskCampaignId, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(project.OwnerCompanyId, ownerCompanyId, StringComparison.Ordinal))
                        return false;
                    if (state == AIModelTaskLifecycleState.Active &&
                        !AIModelManager.IsAssignmentEligible(project.State))
                        return false;
                }
                else if (!technologyProjects.TryGetValue(projectId, out AIModelProjectTechnologyState technologyProject) ||
                    !technologyProject.Objectives.TryGetValue(objectiveId ?? string.Empty, out AIModelTechnologyDevelopmentObjective objective) ||
                    !string.Equals(technologyProject.ModelId, modelId, StringComparison.Ordinal) ||
                    !string.Equals(technologyProject.SpecializationId, specializationId, StringComparison.Ordinal) ||
                    technologyProject.SourceVersionNumber != sourceVersionNumber ||
                    !string.Equals(objective.ObjectiveId, identity.ObjectiveId, StringComparison.Ordinal) ||
                    !string.Equals(objective.SourceVersionId, sourceVersionId, StringComparison.Ordinal) ||
                    !string.Equals(technologyProject.CampaignId, taskCampaignId, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(technologyProject.OwnerCompanyId, ownerCompanyId, StringComparison.Ordinal))
                    return false;
                else if (state == AIModelTaskLifecycleState.Active &&
                    objective.Status != AIModelTechnologyObjectiveStatus.Active)
                    return false;

                task = new AIModelTaskAssignment(identity, state, reason, departmentId, revision);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private static bool TryValidateTasks(
            IReadOnlyList<AIModelTaskAssignment> tasks,
            out string error)
        {
            error = null;
            if (tasks.Select(task => task.Identity.TaskId)
                    .Distinct(StringComparer.Ordinal).Count() != tasks.Count)
            {
                error = "AI model registry contains duplicate task identities.";
                return false;
            }
            if (tasks.Where(task => task.State == AIModelTaskLifecycleState.Active)
                .GroupBy(task => task.DepartmentId.Value)
                .Any(group => group.Count() > 1))
            {
                error = "AI model registry assigns multiple active tasks to one department.";
                return false;
            }
            return true;
        }

        private static bool TryParseTaskContribution(
            JToken token,
            Guid campaignId,
            int companyId,
            IReadOnlyDictionary<string, AIModel> models,
            IReadOnlyDictionary<string, AIModelTrainingProject> projects,
            IReadOnlyList<AIModelTaskAssignment> tasks,
            IReadOnlyDictionary<string, AIModelProjectTechnologyState> technologyProjects,
            IReadOnlyList<AIModelTrainingContribution> legacyContributions,
            out AIModelTaskContribution contribution)
        {
            contribution = null;
            if (!(token is JObject data) ||
                !TryString(data, "ContributionId", out string contributionIdText) ||
                !Guid.TryParseExact(contributionIdText, "D", out Guid contributionId) ||
                contributionId == Guid.Empty ||
                !TryString(data, "SourceEventId", out string sourceEventId) ||
                !TryString(data, "CampaignId", out string contributionCampaignId) ||
                !string.Equals(contributionCampaignId, campaignId.ToString("D"), StringComparison.OrdinalIgnoreCase) ||
                !TryString(data, "OwnerCompanyId", out string ownerCompanyId) ||
                !string.Equals(ownerCompanyId, companyId.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) ||
                !TryInt(data, "RoomId", out int roomId) || roomId <= 0 ||
                !TryInt(data, "EmployeeId", out int employeeId) || employeeId < 0 ||
                !TryParseDate(data["ContributionDate"], out AIModelGameDate date) ||
                !TryNullableString(data["TaskId"], out string taskId) ||
                !TryNullableLong(data["TaskRevisionAtAcceptance"], out long? taskRevision) ||
                !TryEnum(data["TaskType"], out AIModelTaskType taskType) ||
                !(data["Destination"] is JObject destination) ||
                !TryString(destination, "ProjectId", out string projectId) ||
                !TryString(destination, "ModelId", out string modelId) ||
                !TryString(destination, "SpecializationId", out string specializationId) ||
                !TryNullableInt(destination["SourceVersionNumber"], out int? sourceVersionNumber) ||
                !TryNullableString(destination["SourceVersionId"], out string sourceVersionId) ||
                !TryDecimal(data, "ContributionValue", out decimal value) || value <= 0m ||
                !(data["SkillSnapshot"] is JObject skills) ||
                !TryString(data, "ProcessorVersion", out string processorVersion) ||
                data["IsLegacyUnbound"]?.Type != JTokenType.Boolean ||
                !TryBoolean(data, "IsLegacyUnbound", out bool isLegacyUnbound))
                return false;

            var skillSnapshot = new List<KeyValuePair<string, decimal>>();
            foreach (JProperty skill in skills.Properties())
            {
                if (!AIModelSkillIds.IsSupported(skill.Name) ||
                    !decimal.TryParse(skill.Value.ToString(), NumberStyles.Number,
                        CultureInfo.InvariantCulture, out decimal skillValue) ||
                    skillValue < 0m)
                    return false;
                skillSnapshot.Add(new KeyValuePair<string, decimal>(skill.Name, skillValue));
            }
            if (skillSnapshot.Count == 0 ||
                skillSnapshot.Select(item => item.Key).Distinct(StringComparer.Ordinal).Count() != skillSnapshot.Count)
                return false;

            if (!models.TryGetValue(modelId, out AIModel model) ||
                !string.Equals(model.TypeId, specializationId, StringComparison.Ordinal))
                return false;

            try
            {
                if (taskType == AIModelTaskType.ModelTraining)
                {
                    if (!projects.TryGetValue(projectId, out AIModelTrainingProject project) ||
                        !string.Equals(project.TargetModelId, modelId, StringComparison.Ordinal) ||
                        project.SourceVersionNumber != sourceVersionNumber)
                        return false;
                    var trainingDestination = new AIModelTrainingTaskDestination(
                        projectId,
                        modelId,
                        specializationId,
                        sourceVersionNumber,
                        sourceVersionId);
                    if (isLegacyUnbound)
                    {
                        if (taskId != null || taskRevision.HasValue)
                            return false;
                        AIModelTrainingContribution legacy = legacyContributions.FirstOrDefault(item =>
                            item.ContributionId == contributionId);
                        if (legacy == null ||
                            !LegacyContributionMatches(
                                legacy,
                                sourceEventId,
                                contributionCampaignId,
                                ownerCompanyId,
                                roomId,
                                employeeId,
                                date,
                                trainingDestination,
                                value,
                                skillSnapshot,
                                processorVersion))
                            return false;
                    }
                    else if (taskId == null || !taskRevision.HasValue || taskRevision.Value <= 0 ||
                        !TryFindMatchingTask(tasks, taskId, taskType, projectId, modelId,
                            specializationId, sourceVersionNumber, sourceVersionId, null,
                            taskRevision.Value))
                        return false;

                    contribution = new AIModelTrainingTaskContribution(
                        contributionId,
                        sourceEventId,
                        contributionCampaignId,
                        ownerCompanyId,
                        roomId,
                        employeeId,
                        date,
                        taskId,
                        taskRevision,
                        trainingDestination,
                        value,
                        skillSnapshot,
                        processorVersion,
                        isLegacyUnbound);
                    return true;
                }

                if (isLegacyUnbound ||
                    !TryString(destination, "ObjectiveId", out string objectiveId) ||
                    !TryString(destination, "TechnologyId", out string technologyId) ||
                    taskId == null || !taskRevision.HasValue || taskRevision.Value <= 0 ||
                    !technologyProjects.TryGetValue(projectId, out AIModelProjectTechnologyState technologyState) ||
                    !technologyState.Objectives.TryGetValue(objectiveId, out AIModelTechnologyDevelopmentObjective objective) ||
                    !string.Equals(objective.TechnologyId, technologyId, StringComparison.Ordinal) ||
                    objective.SourceVersionNumber != sourceVersionNumber ||
                    !TryFindMatchingTask(tasks, taskId, taskType, projectId, modelId,
                        specializationId, sourceVersionNumber, sourceVersionId, objectiveId,
                        taskRevision.Value))
                    return false;

                var technologyDestination = new AIModelTechnologyTaskDestination(
                    projectId,
                    objectiveId,
                    technologyId,
                    modelId,
                    specializationId,
                    sourceVersionNumber,
                    sourceVersionId);
                contribution = new AIModelTechnologyTaskContribution(
                    contributionId,
                    sourceEventId,
                    contributionCampaignId,
                    ownerCompanyId,
                    roomId,
                    employeeId,
                    date,
                    taskId,
                    taskRevision.Value,
                    technologyDestination,
                    value,
                    skillSnapshot,
                    processorVersion);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private static bool TryFindMatchingTask(
            IReadOnlyList<AIModelTaskAssignment> tasks,
            string taskId,
            AIModelTaskType taskType,
            string projectId,
            string modelId,
            string specializationId,
            int? sourceVersionNumber,
            string sourceVersionId,
            string objectiveId,
            long acceptedRevision)
        {
            AIModelTaskAssignment task = tasks.FirstOrDefault(item =>
                string.Equals(item.Identity.TaskId, taskId, StringComparison.Ordinal));
            return task != null &&
                task.Identity.Type == taskType &&
                string.Equals(task.Identity.ProjectId, projectId, StringComparison.Ordinal) &&
                string.Equals(task.Identity.ModelId, modelId, StringComparison.Ordinal) &&
                string.Equals(task.Identity.SpecializationId, specializationId, StringComparison.Ordinal) &&
                task.Identity.SourceVersionNumber == sourceVersionNumber &&
                string.Equals(task.Identity.SourceVersionId, sourceVersionId, StringComparison.Ordinal) &&
                string.Equals(task.Identity.ObjectiveId, objectiveId, StringComparison.Ordinal) &&
                task.Revision >= acceptedRevision;
        }

        private static bool LegacyContributionMatches(
            AIModelTrainingContribution legacy,
            string sourceEventId,
            string campaignId,
            string ownerCompanyId,
            int roomId,
            int employeeId,
            AIModelGameDate date,
            AIModelTrainingTaskDestination destination,
            decimal value,
            IReadOnlyList<KeyValuePair<string, decimal>> skills,
            string processorVersion)
        {
            return string.Equals(legacy.SourceEventId, sourceEventId, StringComparison.Ordinal) &&
                string.Equals(legacy.CampaignId, campaignId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(legacy.OwnerCompanyId, ownerCompanyId, StringComparison.Ordinal) &&
                legacy.DepartmentId == roomId &&
                legacy.EmployeeId == employeeId &&
                legacy.ContributionDate == date &&
                string.Equals(legacy.TrainingProjectId, destination.TrainingProjectId, StringComparison.Ordinal) &&
                string.Equals(legacy.ModelId, destination.ModelId, StringComparison.Ordinal) &&
                string.Equals(legacy.SpecializationId, destination.SpecializationId, StringComparison.Ordinal) &&
                legacy.SourceVersionNumber == destination.SourceVersionNumber &&
                legacy.ContributionValue == value &&
                string.Equals(legacy.ProcessorVersion, processorVersion, StringComparison.Ordinal) &&
                legacy.SkillSnapshot.Count == skills.Count &&
                skills.All(item => legacy.SkillSnapshot.TryGetValue(item.Key, out decimal value) && value == item.Value);
        }

        private static bool TryParseTechnologyProject(
            JToken token,
            Guid campaignId,
            int companyId,
            IReadOnlyDictionary<string, AIModel> models,
            IReadOnlyDictionary<string, AIModelTrainingProject> projects,
            IReadOnlyList<AIModelTrainingContribution> legacyContributions,
            IReadOnlyDictionary<Guid, decimal> trainingConsumption,
            AIModelCatalog modelCatalog,
            AIModelTechnologyCatalog technologyCatalog,
            out AIModelProjectTechnologyState state,
            out string error)
        {
            state = null;
            error = null;
            if (!(token is JObject data) ||
                !TryString(data, "ProjectId", out string projectId) ||
                !TryString(data, "ModelId", out string modelId) ||
                !TryString(data, "CampaignId", out string stateCampaignId) ||
                !string.Equals(stateCampaignId, campaignId.ToString("D"), StringComparison.OrdinalIgnoreCase) ||
                !TryString(data, "OwnerCompanyId", out string ownerCompanyId) ||
                !string.Equals(ownerCompanyId, companyId.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) ||
                !TryString(data, "SpecializationId", out string specializationId) ||
                !TryNullableInt(data["SourceVersionNumber"], out int? sourceVersionNumber) ||
                !TryNullableString(data["SourceVersionId"], out string sourceVersionId) ||
                !TryParseTechnologyStateSet(data["BaselineStates"], technologyCatalog, out AIModelTechnologyStateSet baseline) ||
                !TryParseTechnologyStateSet(data["CandidateStates"], technologyCatalog, out AIModelTechnologyStateSet candidate) ||
                !(data["Objectives"] is JArray objectiveTokens) ||
                !(data["EvidenceLimits"] is JArray limitTokens) ||
                !(data["Allocations"] is JArray allocationTokens) ||
                !(data["ProgressionRecords"] is JArray recordTokens))
            {
                error = "Technology project state is malformed or has conflicting ownership.";
                return false;
            }
            if (!projects.TryGetValue(projectId, out AIModelTrainingProject project) ||
                !models.TryGetValue(modelId, out AIModel model) ||
                !string.Equals(project.TargetModelId, modelId, StringComparison.Ordinal) ||
                !string.Equals(model.TypeId, specializationId, StringComparison.Ordinal) ||
                project.SourceVersionNumber != sourceVersionNumber ||
                !string.Equals(project.CampaignId, stateCampaignId, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(project.OwnerCompanyId, ownerCompanyId, StringComparison.Ordinal) ||
                !IsValidTechnologySourceVersion(project, model, sourceVersionNumber, sourceVersionId) ||
                !string.Equals(modelCatalog.Definitions.FirstOrDefault(item =>
                    string.Equals(item.Id, model.TypeId, StringComparison.Ordinal))?.Id, specializationId, StringComparison.Ordinal))
            {
                error = $"Technology project '{projectId}' does not match a persisted training project/model identity.";
                return false;
            }

            var objectives = new Dictionary<string, AIModelTechnologyDevelopmentObjective>(
                StringComparer.Ordinal);
            foreach (JToken objectiveToken in objectiveTokens)
            {
                if (!TryParseTechnologyObjective(
                        objectiveToken,
                        projectId,
                        modelId,
                        stateCampaignId,
                        ownerCompanyId,
                        specializationId,
                        sourceVersionNumber,
                        sourceVersionId,
                        technologyCatalog,
                        out AIModelTechnologyDevelopmentObjective objective) ||
                    !objectives.TryAddCompat(objective.ObjectiveId, objective))
                {
                    error = $"Technology project '{projectId}' contains a malformed or duplicate objective.";
                    return false;
                }
            }

            var limits = new Dictionary<Guid, decimal>();
            foreach (JToken limitToken in limitTokens)
            {
                if (!(limitToken is JObject limitData) ||
                    !TryGuid(limitData, "ContributionId", out Guid contributionId) ||
                    !TryDecimal(limitData, "WorkLimit", out decimal limit) ||
                    limit <= 0m ||
                    !trainingConsumption.TryGetValue(contributionId, out decimal consumedWork) ||
                    limit > consumedWork ||
                    !legacyContributions.Any(item =>
                        item.ContributionId == contributionId &&
                        string.Equals(item.TrainingProjectId, projectId, StringComparison.Ordinal) &&
                        string.Equals(item.ModelId, modelId, StringComparison.Ordinal) &&
                        string.Equals(item.CampaignId, stateCampaignId, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(item.OwnerCompanyId, ownerCompanyId, StringComparison.Ordinal) &&
                        string.Equals(item.SpecializationId, specializationId, StringComparison.Ordinal) &&
                        item.SourceVersionNumber == sourceVersionNumber) ||
                    !limits.TryAddCompat(contributionId, limit))
                {
                    error = $"Technology project '{projectId}' contains malformed or duplicate evidence limits.";
                    return false;
                }
            }

            var allocations = new List<AIModelTechnologyEvidenceAllocation>();
            var allocationIds = new HashSet<Guid>();
            var allocatedByContribution = new Dictionary<Guid, decimal>();
            foreach (JToken allocationToken in allocationTokens)
            {
                if (!(allocationToken is JObject allocationData) ||
                    !TryGuid(allocationData, "AllocationId", out Guid allocationId) ||
                    !allocationIds.Add(allocationId) ||
                    !TryString(allocationData, "ObjectiveId", out string objectiveId) ||
                    !objectives.ContainsKey(objectiveId) ||
                    !TryGuid(allocationData, "ContributionId", out Guid contributionId) ||
                    !limits.TryGetValue(contributionId, out decimal evidenceLimit) ||
                    !TryDecimal(allocationData, "AllocatedAmount", out decimal amount) ||
                    amount <= 0m)
                {
                    error = $"Technology project '{projectId}' contains malformed evidence allocations.";
                    return false;
                }
                allocatedByContribution.TryGetValue(contributionId, out decimal alreadyAllocated);
                if (amount > evidenceLimit - alreadyAllocated)
                {
                    error = $"Technology project '{projectId}' over-allocates evidence contribution '{contributionId:D}'.";
                    return false;
                }
                AIModelTrainingContribution evidenceContribution = legacyContributions.FirstOrDefault(
                    item => item.ContributionId == contributionId);
                if (evidenceContribution == null ||
                    !AIModelTechnologyEvidence.TryCreateFromConsumedContribution(
                        evidenceContribution,
                        evidenceLimit,
                        out AIModelTechnologyEvidence evidence,
                        out _))
                {
                    error = $"Technology project '{projectId}' references unavailable training evidence.";
                    return false;
                }
                allocations.Add(new AIModelTechnologyEvidenceAllocation(
                    allocationId,
                    objectiveId,
                    evidence,
                    amount));
                allocatedByContribution[contributionId] = alreadyAllocated + amount;
            }

            var records = new List<AIModelTechnologyProgressionRecord>();
            var operationIds = new HashSet<Guid>();
            foreach (JToken recordToken in recordTokens)
            {
                if (!(recordToken is JObject recordData) ||
                    !TryGuid(recordData, "OperationId", out Guid operationId) ||
                    !operationIds.Add(operationId) ||
                    !TryString(recordData, "ObjectiveId", out string objectiveId) ||
                    !objectives.TryGetValue(objectiveId, out AIModelTechnologyDevelopmentObjective objective) ||
                    !TryString(recordData, "ProjectId", out string recordProjectId) ||
                    !string.Equals(recordProjectId, projectId, StringComparison.Ordinal) ||
                    !TryString(recordData, "ModelId", out string recordModelId) ||
                    !string.Equals(recordModelId, modelId, StringComparison.Ordinal) ||
                    !TryString(recordData, "CampaignId", out string recordCampaignId) ||
                    !string.Equals(recordCampaignId, stateCampaignId, StringComparison.OrdinalIgnoreCase) ||
                    !TryString(recordData, "OwnerCompanyId", out string recordCompanyId) ||
                    !string.Equals(recordCompanyId, ownerCompanyId, StringComparison.Ordinal) ||
                    !TryString(recordData, "SpecializationId", out string recordSpecializationId) ||
                    !string.Equals(recordSpecializationId, specializationId, StringComparison.Ordinal) ||
                    !TryString(recordData, "TechnologyId", out string recordTechnologyId) ||
                    !string.Equals(recordTechnologyId, objective.TechnologyId, StringComparison.Ordinal) ||
                    !TryNullableString(recordData["SourceVersionId"], out string recordSourceVersionId) ||
                    !string.Equals(recordSourceVersionId, sourceVersionId, StringComparison.Ordinal) ||
                    !TryParseTechnologyState(recordData["PreviousState"], out AIModelTechnologyState previousState) ||
                    !TryParseTechnologyState(recordData["ResultingState"], out AIModelTechnologyState resultingState) ||
                    !TryParseDate(recordData["OperationDate"], out AIModelGameDate operationDate) ||
                    !(recordData["AllocationIds"] is JArray ids) ||
                    !TryString(recordData, "ProgressionPolicyId", out string policyId) ||
                    !TryInt(recordData, "ProgressionPolicyVersion", out int policyVersion) ||
                    policyVersion <= 0)
                {
                    error = $"Technology project '{projectId}' contains a malformed progression record.";
                    return false;
                }
                var recordAllocations = new List<AIModelTechnologyEvidenceAllocation>();
                var recordAllocationIds = new HashSet<Guid>();
                foreach (JToken idToken in ids)
                {
                    if (idToken.Type != JTokenType.String ||
                        !Guid.TryParseExact(idToken.Value<string>(), "D", out Guid allocationId) ||
                        !recordAllocationIds.Add(allocationId))
                    {
                        error = $"Technology project '{projectId}' contains malformed progression allocation references.";
                        return false;
                    }
                    AIModelTechnologyEvidenceAllocation allocation = allocations.FirstOrDefault(
                        item => item.AllocationId == allocationId);
                    if (allocation == null ||
                        !string.Equals(allocation.ObjectiveId, objectiveId, StringComparison.Ordinal))
                    {
                        error = $"Technology project '{projectId}' progression record references an unknown allocation.";
                        return false;
                    }
                    recordAllocations.Add(allocation);
                }
                if (!technologyCatalog.TryGetDefinition(objective.TechnologyId, out AIModelTechnologyDefinition definition) ||
                    !previousState.IsValidFor(definition) ||
                    !resultingState.IsValidFor(definition) ||
                    !SameTechnologyState(previousState, objective.ExpectedStartingState) ||
                    !resultingState.IsAcquired ||
                    resultingState.DevelopmentLevel != objective.TargetDevelopmentLevel ||
                    !string.Equals(objective.ProgressionPolicyId, policyId, StringComparison.Ordinal) ||
                    objective.ProgressionPolicyVersion != policyVersion)
                {
                    error = $"Technology project '{projectId}' progression state conflicts with its objective or catalog.";
                    return false;
                }
                records.Add(new AIModelTechnologyProgressionRecord(
                    operationId,
                    objective,
                    previousState,
                    resultingState,
                    recordAllocations,
                    operationDate));
            }

            if (objectives.Values.Any(objective =>
                    objective.Status == AIModelTechnologyObjectiveStatus.Completed &&
                    records.Count(record => string.Equals(
                        record.ObjectiveId,
                        objective.ObjectiveId,
                        StringComparison.Ordinal)) != 1) ||
                records.Any(record =>
                    !objectives.TryGetValue(record.ObjectiveId, out AIModelTechnologyDevelopmentObjective objective) ||
                    objective.Status != AIModelTechnologyObjectiveStatus.Completed))
            {
                error = $"Technology project '{projectId}' objective lifecycle does not match its progression records.";
                return false;
            }
            foreach (IGrouping<string, AIModelTechnologyProgressionRecord> technologyRecords in records
                .GroupBy(record => record.TechnologyId, StringComparer.Ordinal))
            {
                AIModelTechnologyProgressionRecord latest = technologyRecords
                    .OrderBy(record => record.OperationDate.Year)
                    .ThenBy(record => record.OperationDate.Month)
                    .ThenBy(record => record.OperationDate.Week)
                    .ThenBy(record => record.OperationId)
                    .Last();
                if (!candidate.TryGetState(technologyRecords.Key, out AIModelTechnologyState candidateState) ||
                    !SameTechnologyState(candidateState, latest.ResultingState))
                {
                    error = $"Technology project '{projectId}' candidate state conflicts with its progression history.";
                    return false;
                }
            }

            try
            {
                state = AIModelProjectTechnologyState.Restore(
                    projectId,
                    modelId,
                    stateCampaignId,
                    ownerCompanyId,
                    specializationId,
                    sourceVersionNumber,
                    sourceVersionId,
                    baseline,
                    candidate,
                    objectives,
                    allocations,
                    limits,
                    limits.Keys.ToDictionary(
                        id => id,
                        id => legacyContributions.First(item => item.ContributionId == id)),
                    records,
                    technologyCatalog);
                return true;
            }
            catch (ArgumentException ex)
            {
                error = $"Technology project '{projectId}' could not be restored: {ex.Message}";
                return false;
            }
        }

        private static bool TryParseTechnologyStateSet(
            JToken token,
            AIModelTechnologyCatalog catalog,
            out AIModelTechnologyStateSet stateSet)
        {
            stateSet = null;
            if (!(token is JObject data) ||
                !TryEnum(data["Availability"], out AIModelTechnologyStateSetAvailability availability) ||
                !(data["States"] is JObject states))
                return false;

            var parsedStates = new List<KeyValuePair<string, AIModelTechnologyState>>();
            foreach (JProperty property in states.Properties())
            {
                if (!TryParseTechnologyState(property.Value, out AIModelTechnologyState state))
                    return false;
                parsedStates.Add(new KeyValuePair<string, AIModelTechnologyState>(property.Name, state));
            }

            if (availability == AIModelTechnologyStateSetAvailability.Unavailable)
            {
                if (parsedStates.Count != 0)
                    return false;
                stateSet = AIModelTechnologyStateSet.Unavailable();
                return true;
            }
            if (availability != AIModelTechnologyStateSetAvailability.Complete &&
                availability != AIModelTechnologyStateSetAvailability.Incomplete)
                return false;
            if (catalog == null)
                return false;
            stateSet = AIModelTechnologyStateSet.Create(
                parsedStates,
                catalog,
                availability == AIModelTechnologyStateSetAvailability.Complete);
            return stateSet.Availability == availability;
        }

        private static bool TryParseTechnologyObjective(
            JToken token,
            string projectId,
            string modelId,
            string campaignId,
            string ownerCompanyId,
            string specializationId,
            int? sourceVersionNumber,
            string sourceVersionId,
            AIModelTechnologyCatalog technologyCatalog,
            out AIModelTechnologyDevelopmentObjective objective)
        {
            objective = null;
            if (!(token is JObject data) ||
                !TryString(data, "ObjectiveId", out string objectiveId) ||
                !AIModelCatalog.IsValidIdentifier(objectiveId) ||
                !TryString(data, "ProjectId", out string objectiveProjectId) ||
                !string.Equals(objectiveProjectId, projectId, StringComparison.Ordinal) ||
                !TryString(data, "ModelId", out string objectiveModelId) ||
                !string.Equals(objectiveModelId, modelId, StringComparison.Ordinal) ||
                !TryString(data, "CampaignId", out string objectiveCampaignId) ||
                !string.Equals(objectiveCampaignId, campaignId, StringComparison.OrdinalIgnoreCase) ||
                !TryString(data, "OwnerCompanyId", out string objectiveCompanyId) ||
                !string.Equals(objectiveCompanyId, ownerCompanyId, StringComparison.Ordinal) ||
                !TryString(data, "SpecializationId", out string objectiveSpecialization) ||
                !string.Equals(objectiveSpecialization, specializationId, StringComparison.Ordinal) ||
                !TryNullableInt(data["SourceVersionNumber"], out int? objectiveSourceVersion) ||
                objectiveSourceVersion != sourceVersionNumber ||
                !TryNullableString(data["SourceVersionId"], out string objectiveSourceVersionId) ||
                !string.Equals(objectiveSourceVersionId, sourceVersionId, StringComparison.Ordinal) ||
                !TryString(data, "TechnologyId", out string technologyId) ||
                technologyCatalog == null ||
                !technologyCatalog.TryGetDefinition(technologyId, out AIModelTechnologyDefinition definition) ||
                !TryEnum(data["OperationKind"], out AIModelTechnologyOperationKind operationKind) ||
                !TryParseTechnologyState(data["ExpectedStartingState"], out AIModelTechnologyState expectedState) ||
                !expectedState.IsValidFor(definition) ||
                !TryInt(data, "TargetDevelopmentLevel", out int targetLevel) ||
                targetLevel <= 0 ||
                targetLevel > definition.MaximumDevelopmentLevel ||
                !TryString(data, "ProgressionPolicyId", out string policyId) ||
                !AIModelCatalog.IsValidIdentifier(policyId) ||
                !TryInt(data, "ProgressionPolicyVersion", out int policyVersion) ||
                policyVersion <= 0 ||
                !TryEnum(data["Status"], out AIModelTechnologyObjectiveStatus status) ||
                !TryEnum(data["LifecycleReason"], out AIModelTechnologyObjectiveLifecycleReason reason))
                return false;
            if ((operationKind == AIModelTechnologyOperationKind.Acquire &&
                 (expectedState.IsAcquired || targetLevel != 1)) ||
                (operationKind == AIModelTechnologyOperationKind.Advance &&
                 (!expectedState.IsAcquired ||
                  definition.ProgressionType != AIModelTechnologyProgressionType.Progressive ||
                  !definition.CanBeDevelopedThroughTraining ||
                  targetLevel != expectedState.DevelopmentLevel + 1)))
                return false;

            objective = new AIModelTechnologyDevelopmentObjective(
                objectiveId,
                projectId,
                modelId,
                campaignId,
                ownerCompanyId,
                specializationId,
                sourceVersionNumber,
                sourceVersionId,
                technologyId,
                operationKind,
                expectedState,
                targetLevel,
                policyId,
                policyVersion,
                status,
                reason);
            return true;
        }

        private static bool TryParseTechnologyState(
            JToken token,
            out AIModelTechnologyState state)
        {
            state = null;
            if (!(token is JObject data) ||
                !TryBoolean(data, "IsAcquired", out bool acquired) ||
                !TryInt(data, "DevelopmentLevel", out int level) ||
                level < 0)
                return false;
            try
            {
                state = new AIModelTechnologyState(acquired, level);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static bool SameTechnologyState(
            AIModelTechnologyState left,
            AIModelTechnologyState right)
        {
            return left != null &&
                right != null &&
                left.IsAcquired == right.IsAcquired &&
                left.DevelopmentLevel == right.DevelopmentLevel;
        }

        private static bool IsValidTechnologySourceVersion(
            AIModelTrainingProject project,
            AIModel model,
            int? sourceVersionNumber,
            string sourceVersionId)
        {
            if (project.SourceVersionNumber != sourceVersionNumber)
                return false;
            string expectedId = sourceVersionNumber.HasValue
                ? AIModelVersion.CreateVersionId(model.ModelId, sourceVersionNumber.Value)
                : null;
            if (!string.Equals(sourceVersionId, expectedId, StringComparison.Ordinal))
                return false;
            return !sourceVersionNumber.HasValue ||
                (sourceVersionNumber.Value <= model.Versions.Count &&
                 string.Equals(
                     model.Versions[sourceVersionNumber.Value - 1].VersionId,
                     sourceVersionId,
                     StringComparison.Ordinal));
        }

        private static bool TryEnum<TEnum>(JToken token, out TEnum value)
            where TEnum : struct
        {
            value = default(TEnum);
            return token?.Type == JTokenType.String &&
                Enum.TryParse(token.Value<string>(), false, out value) &&
                Enum.IsDefined(typeof(TEnum), value);
        }

        private static bool TryLong(JObject data, string property, out long value)
        {
            value = 0;
            return data[property]?.Type == JTokenType.Integer &&
                long.TryParse(data[property].ToString(), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out value);
        }

        private static bool TryNullableLong(JToken token, out long? value)
        {
            value = null;
            if (token == null)
                return false;
            if (token.Type == JTokenType.Null)
                return true;
            if (token.Type != JTokenType.Integer ||
                !long.TryParse(token.ToString(), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out long parsed))
                return false;
            value = parsed;
            return true;
        }

        private static bool TryNullableString(JToken token, out string value)
        {
            value = null;
            if (token == null)
                return false;
            if (token.Type == JTokenType.Null)
                return true;
            if (token.Type != JTokenType.String)
                return false;
            value = token.Value<string>();
            return true;
        }

        private static bool TryBoolean(JObject data, string property, out bool value)
        {
            value = false;
            return data[property]?.Type == JTokenType.Boolean &&
                bool.TryParse(data[property].ToString(), out value);
        }

        private static bool TryGuid(JObject data, string property, out Guid value)
        {
            value = Guid.Empty;
            return TryString(data, property, out string text) &&
                Guid.TryParseExact(text, "D", out value) &&
                value != Guid.Empty;
        }
    }
}
