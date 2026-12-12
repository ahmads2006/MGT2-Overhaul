using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    internal static partial class AIModelManagerPersistence
    {
        private const int StateVersion = 8;
        private const int EvaluationStateVersion = 5;

        public static JObject Serialize(AIModelManager.AIModelManagerState state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            state = state.CreateSerializationSnapshot();
            return new JObject
            {
                ["StateVersion"] = StateVersion,
                ["ModelSequence"] = state.ModelSequence,
                ["ProjectSequence"] = state.ProjectSequence,
                ["BaseComputeCapacity"] = state.BaseComputeCapacity,
                ["LastProcessedTrainingWeek"] = state.LastProcessedTrainingWeek.HasValue
                    ? SerializeWeekIdentity(state.LastProcessedTrainingWeek.Value)
                    : JValue.CreateNull(),
                ["Models"] = new JArray(state.Models
                    .OrderBy(model => model.ModelId, StringComparer.Ordinal)
                    .Select(SerializeModel)),
                ["Projects"] = new JArray(state.Projects
                    .OrderBy(project => project.ProjectId, StringComparer.Ordinal)
                    .Select(SerializeProject)),
                ["Assignments"] = new JArray(state.Assignments
                    .OrderBy(assignment => assignment.Key)
                    .Select(assignment => new JObject
                    {
                        ["DepartmentId"] = assignment.Key,
                        ["ProjectId"] = assignment.Value
                    })),
                ["TrainingContributions"] = new JArray(state.TrainingContributions
                    .OrderBy(contribution => contribution.ContributionDate.Year)
                    .ThenBy(contribution => contribution.ContributionDate.Month)
                    .ThenBy(contribution => contribution.ContributionDate.Week)
                    .ThenBy(contribution => contribution.SourceEventId, StringComparer.Ordinal)
                    .Select(SerializeContribution)),
                ["TrainingContributionConsumption"] = new JArray(
                    state.TrainingContributionConsumption
                        .OrderBy(item => item.Key)
                        .Select(item => new JObject
                        {
                            ["ContributionId"] = item.Key.ToString("D"),
                            ["ConsumedWork"] = item.Value
                        })),
                ["Tasks"] = new JArray(state.TaskAssignments
                    .OrderBy(task => task.Identity.TaskId, StringComparer.Ordinal)
                    .Select(SerializeTaskAssignment)),
                ["TaskContributions"] = new JArray(GetPersistedTaskContributions(state)
                    .OrderBy(contribution => contribution.ContributionDate.Year)
                    .ThenBy(contribution => contribution.ContributionDate.Month)
                    .ThenBy(contribution => contribution.ContributionDate.Week)
                    .ThenBy(contribution => contribution.SourceEventId, StringComparer.Ordinal)
                    .Select(SerializeTaskContribution)),
                ["TechnologyProjects"] = new JArray(state.TechnologyProjects.Values
                    .OrderBy(project => project.ProjectId, StringComparer.Ordinal)
                    .Select(SerializeTechnologyProject)),
                ["AIStudio"] = state.AIStudioPayload != null
                    ? state.AIStudioPayload.DeepClone()
                    : AIStudioAssignmentManager.SerializeState(state.AIStudioState)
            };
        }

        public static bool TryDeserialize(
            JToken token,
            Guid campaignId,
            int companyId,
            AIModelCatalog catalog,
            decimal defaultComputeCapacity,
            out AIModelManager.AIModelManagerState state,
            out string error,
            AIModelTechnologyCatalog technologyCatalog = null)
        {
            state = null;
            error = null;
            if (!(token is JObject root) ||
                !TryInt(root, "StateVersion", out int version) ||
                (version < 1 || version > StateVersion) ||
                !TryInt(root, "ModelSequence", out int modelSequence) ||
                modelSequence < 0 ||
                !TryInt(root, "ProjectSequence", out int projectSequence) ||
                projectSequence < 0 ||
                !(root["Models"] is JArray modelTokens) ||
                !(root["Projects"] is JArray projectTokens) ||
                !(root["Assignments"] is JArray assignmentTokens))
            {
                error = "AI model registry data is malformed or has an unsupported state version.";
                return false;
            }

            decimal baseComputeCapacity = defaultComputeCapacity;
            AIModelTrainingWeekIdentity? lastProcessedTrainingWeek = null;
            if (version >= 4 &&
                (!TryDecimal(root, "BaseComputeCapacity", out baseComputeCapacity) ||
                 baseComputeCapacity <= 0m ||
                 root.Property("LastProcessedTrainingWeek") == null ||
                 !TryParseWeekIdentity(
                    root["LastProcessedTrainingWeek"],
                    campaignId,
                    companyId,
                    out lastProcessedTrainingWeek)))
            {
                error = "AI model registry compute capacity or weekly identity is malformed or conflicting.";
                return false;
            }

            var specializationByModel = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (JToken modelToken in modelTokens)
            {
                if (modelToken is JObject modelData &&
                    TryString(modelData, "ModelId", out string modelId) &&
                    TryString(modelData, "SpecializationId", out string specializationId))
                    specializationByModel.TryAddCompat(modelId, specializationId);
            }

            var projects = new Dictionary<string, AIModelTrainingProject>(StringComparer.Ordinal);
            foreach (JToken projectToken in projectTokens)
            {
                if (!TryParseProject(
                        projectToken,
                        campaignId,
                        companyId,
                        version,
                        specializationByModel,
                        out AIModelTrainingProject project))
                {
                    error = "AI model registry contains a malformed or conflicting training project.";
                    return false;
                }
                if (!projects.TryAddCompat(project.ProjectId, project))
                {
                    error = $"Duplicate training project ID '{project.ProjectId}'.";
                    return false;
                }
            }

            var models = new Dictionary<string, AIModel>(StringComparer.Ordinal);
            foreach (JToken modelToken in modelTokens)
            {
                if (!TryParseModel(
                        modelToken,
                        campaignId,
                        companyId,
                        catalog,
                        technologyCatalog,
                        projects,
                        version,
                        out AIModel model,
                        out string modelError))
                {
                    error = modelError;
                    return false;
                }
                if (!models.TryAddCompat(model.ModelId, model))
                {
                    error = $"Duplicate model ID '{model.ModelId}'.";
                    return false;
                }
            }

            foreach (AIModelTrainingProject originalProject in projects.Values.ToArray())
            {
                AIModelTrainingProject project = originalProject;
                if (!models.TryGetValue(project.TargetModelId, out AIModel model) ||
                    !string.Equals(model.CampaignId, project.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(model.OwnerCompanyId, project.OwnerCompanyId, StringComparison.Ordinal))
                {
                    error = $"Project '{project.ProjectId}' references a missing or differently owned model.";
                    return false;
                }
                if (project.Kind == AIModelTrainingProjectKind.InitialDevelopment &&
                    AIModelManager.IsActive(project.State) &&
                    model.CurrentVersionNumber != 0)
                {
                    error = $"Initial project '{project.ProjectId}' targets a model that already has a released version.";
                    return false;
                }
                if (project.Kind == AIModelTrainingProjectKind.Improvement &&
                    (!project.SourceVersionNumber.HasValue ||
                     !model.Versions.Any(version =>
                         version.VersionNumber == project.SourceVersionNumber.Value) ||
                     (AIModelManager.IsActive(project.State) &&
                      project.SourceVersionNumber.Value != model.CurrentVersionNumber)))
                {
                    error = $"Improvement project '{project.ProjectId}' references an invalid source version.";
                    return false;
                }

                if (!catalog.TryGetDefinition(model.TypeId, out AIModelDefinition specialization) ||
                    specialization.TrainingRequirements == null ||
                    specialization.TrainingRequirements.RequiredWork <= 0m ||
                    specialization.TrainingRequirements.MinimumWeeks <= 0 ||
                    specialization.ComputeRequirements == null ||
                    specialization.ComputeRequirements.UnitsPerWeek <= 0m)
                {
                    error = $"Project '{project.ProjectId}' has missing or invalid specialization requirements.";
                    return false;
                }
                if (project.Evaluation != null &&
                    project.Evaluation.SpecializationId != null &&
                    (!string.Equals(
                        project.Evaluation.SpecializationId,
                        specialization.Id,
                        StringComparison.Ordinal) ||
                     !string.Equals(
                        project.Evaluation.EvaluatorSchemaVersion,
                        specialization.EvaluationSchemaId,
                        StringComparison.Ordinal) ||
                     project.Evaluation.CriterionResults.Count !=
                        specialization.EvaluationCriteria.Count ||
                     specialization.EvaluationCriteria.Any(criterion =>
                        !project.Evaluation.CriterionResults.Any(result =>
                            string.Equals(result.CriterionId, criterion.Id, StringComparison.Ordinal) &&
                            result.Weight == criterion.Weight &&
                            result.MinimumScore == criterion.MinimumScore))))
                {
                    error = $"Project '{project.ProjectId}' evaluation conflicts with its registered specialization criteria.";
                    return false;
                }

                bool trainingFinished = project.State == AIModelTrainingProjectState.TrainingCompleted ||
                    project.State == AIModelTrainingProjectState.EvaluatedPassed ||
                    project.State == AIModelTrainingProjectState.EvaluationFailed ||
                    project.State == AIModelTrainingProjectState.Released;
                if (version < 4 && trainingFinished)
                {
                    project = AIModelTrainingProject.Restore(
                        project.ProjectId,
                        project.TargetModelId,
                        project.CampaignId,
                        project.OwnerCompanyId,
                        project.Kind,
                        project.SourceVersionNumber,
                        project.State,
                        project.Evaluation,
                        specialization.TrainingRequirements.RequiredWork,
                        specialization.TrainingRequirements.MinimumWeeks);
                    projects[project.ProjectId] = project;
                }
                else if (project.TrainingWorkCompleted >
                         specialization.TrainingRequirements.RequiredWork ||
                         (trainingFinished &&
                          (project.TrainingWorkCompleted <
                               specialization.TrainingRequirements.RequiredWork ||
                           project.CompletedTrainingWeeks <
                               specialization.TrainingRequirements.MinimumWeeks)) ||
                         ((project.State == AIModelTrainingProjectState.Created ||
                           project.State == AIModelTrainingProjectState.Prepared) &&
                          (project.TrainingWorkCompleted != 0m ||
                           project.CompletedTrainingWeeks != 0)))
                {
                    error = $"Project '{project.ProjectId}' has progress inconsistent with its lifecycle state or requirements.";
                    return false;
                }
            }

            if (HasConflictingActiveProjects(projects.Values))
            {
                error = "AI model registry contains conflicting active projects for one model.";
                return false;
            }

            foreach (AIModel model in models.Values)
            {
                bool hasActiveProject = projects.Values.Any(project =>
                    project.TargetModelId == model.ModelId &&
                    AIModelManager.IsActive(project.State));
                AIModelLifecycleState expectedState = hasActiveProject
                    ? AIModelLifecycleState.Training
                    : model.CurrentVersionNumber > 0
                        ? AIModelLifecycleState.Released
                        : AIModelLifecycleState.Development;
                if (model.LifecycleState != expectedState)
                {
                    error = $"Model '{model.ModelId}' has a lifecycle state that conflicts with its projects and versions.";
                    return false;
                }
            }

            var assignments = new Dictionary<int, string>();
            foreach (JToken assignmentToken in assignmentTokens)
            {
                if (!(assignmentToken is JObject assignmentObject) ||
                    !TryInt(assignmentObject, "DepartmentId", out int departmentId) ||
                    departmentId <= 0 ||
                    !TryString(assignmentObject, "ProjectId", out string projectId) ||
                    !projects.TryGetValue(projectId, out AIModelTrainingProject project) ||
                    !AIModelManager.IsAssignmentEligible(project.State) ||
                    !assignments.TryAddCompat(departmentId, projectId))
                {
                    error = "AI model registry contains an invalid or duplicate department assignment.";
                    return false;
                }
            }

            var contributions = new List<AIModelTrainingContribution>();
            var contributionIds = new HashSet<Guid>();
            var sourceEventIds = new HashSet<string>(StringComparer.Ordinal);
            if (version >= 2)
            {
                if (!(root["TrainingContributions"] is JArray contributionTokens))
                {
                    error = "AI model registry contribution history is missing or malformed.";
                    return false;
                }
                foreach (JToken contributionToken in contributionTokens)
                {
                    if (!TryParseContribution(
                            contributionToken,
                            campaignId,
                            companyId,
                            catalog,
                            models,
                            projects,
                            version,
                            out AIModelTrainingContribution contribution))
                    {
                        error = "AI model registry contains a malformed or conflicting training contribution.";
                        return false;
                    }
                    if (!contributionIds.Add(contribution.ContributionId) ||
                        !sourceEventIds.Add(contribution.SourceEventId))
                    {
                        error = "AI model registry contains a duplicate training contribution or source event.";
                        return false;
                    }
                    contributions.Add(contribution);
                }
            }

            var consumption = new Dictionary<Guid, decimal>();
            if (version >= 4)
            {
                if (!(root["TrainingContributionConsumption"] is JArray consumptionTokens))
                {
                    error = "AI model registry contribution consumption history is missing or malformed.";
                    return false;
                }
                foreach (JToken consumptionToken in consumptionTokens)
                {
                    if (!(consumptionToken is JObject consumptionData) ||
                        !TryString(consumptionData, "ContributionId", out string idText) ||
                        !Guid.TryParseExact(idText, "D", out Guid contributionId) ||
                        !TryDecimal(consumptionData, "ConsumedWork", out decimal consumedWork) ||
                        consumedWork <= 0m ||
                        !consumption.TryAddCompat(contributionId, consumedWork))
                    {
                        error = "AI model registry contains malformed or duplicate contribution consumption.";
                        return false;
                    }

                    AIModelTrainingContribution contribution = contributions.FirstOrDefault(item =>
                        item.ContributionId == contributionId);
                    if (contribution == null || consumedWork > contribution.ContributionValue)
                    {
                        error = "AI model registry consumption references missing contribution work.";
                        return false;
                    }
                }
            }
            else if (!TryMigrateLegacyConsumption(projects, contributions, out consumption, out error))
            {
                return false;
            }

            foreach (AIModelTrainingProject project in projects.Values)
            {
                decimal accountedWork = 0m;
                try
                {
                    foreach (AIModelTrainingContribution contribution in contributions.Where(item =>
                        string.Equals(
                            item.TrainingProjectId,
                            project.ProjectId,
                            StringComparison.Ordinal)))
                    {
                        if (consumption.TryGetValue(
                                contribution.ContributionId,
                                out decimal consumedWork))
                            accountedWork = checked(accountedWork + consumedWork);
                    }
                }
                catch (OverflowException)
                {
                    error = $"Project '{project.ProjectId}' contribution accounting exceeds its supported range.";
                    return false;
                }
                if (accountedWork != project.TrainingWorkCompleted)
                {
                    error = $"Project '{project.ProjectId}' progress does not match its consumed contribution work.";
                    return false;
                }
            }

            if (!TryDeserializeV7State(
                    root,
                    version,
                    campaignId,
                    companyId,
                    models,
                    projects,
                    assignments,
                    contributions,
                    consumption,
                    catalog,
                    technologyCatalog,
                    out AIModelTaskAssignment[] tasks,
                    out AIModelTaskContribution[] taskContributions,
                    out Dictionary<string, AIModelProjectTechnologyState> technologyProjects,
                    out string v7Error))
            {
                error = v7Error;
                return false;
            }

            state = new AIModelManager.AIModelManagerState(
                models.Values,
                projects.Values,
                assignments,
                modelSequence,
                projectSequence,
                contributions,
                baseComputeCapacity,
                lastProcessedTrainingWeek,
                consumption,
                version >= 6 ? root["AIStudio"]?.DeepClone() : null,
                AIStudioAssignmentManager.AIStudioAssignmentState.Empty,
                version >= 6,
                tasks,
                taskContributions,
                technologyProjects);
            return true;
        }

        private static bool TryMigrateLegacyConsumption(
            IReadOnlyDictionary<string, AIModelTrainingProject> projects,
            IReadOnlyList<AIModelTrainingContribution> contributions,
            out Dictionary<Guid, decimal> consumption,
            out string error)
        {
            consumption = new Dictionary<Guid, decimal>();
            error = null;
            foreach (AIModelTrainingProject project in projects.Values
                .OrderBy(item => item.ProjectId, StringComparer.Ordinal))
            {
                decimal remaining = project.TrainingWorkCompleted;
                if (remaining <= 0m)
                    continue;

                foreach (AIModelTrainingContribution contribution in contributions
                    .Where(item => string.Equals(
                        item.TrainingProjectId,
                        project.ProjectId,
                        StringComparison.Ordinal))
                    .OrderBy(item => item.ContributionDate.Year)
                    .ThenBy(item => item.ContributionDate.Month)
                    .ThenBy(item => item.ContributionDate.Week)
                    .ThenBy(item => item.SourceEventId, StringComparer.Ordinal))
                {
                    decimal migratedWork = Math.Min(remaining, contribution.ContributionValue);
                    if (migratedWork <= 0m)
                        continue;
                    consumption.Add(contribution.ContributionId, migratedWork);
                    remaining -= migratedWork;
                    if (remaining == 0m)
                        break;
                }

                if (remaining != 0m)
                {
                    error = $"Legacy completed project '{project.ProjectId}' has no matching accepted contribution work to migrate.";
                    return false;
                }
            }
            return true;
        }

        private static bool HasConflictingActiveProjects(IEnumerable<AIModelTrainingProject> projects)
        {
            return projects
                .Where(project => AIModelManager.IsActive(project.State))
                .GroupBy(project => new
                {
                    project.TargetModelId,
                    project.Kind
                })
                .Any(group => group.Count() > 1);
        }

        private static JObject SerializeModel(AIModel model)
        {
            return new JObject
            {
                ["ModelId"] = model.ModelId,
                ["CampaignId"] = model.CampaignId,
                ["OwnerCompanyId"] = model.OwnerCompanyId,
                ["SpecializationId"] = model.TypeId,
                ["LifecycleState"] = model.LifecycleState.ToString(),
                ["CreatedDate"] = SerializeDate(model.CreatedDate),
                ["Versions"] = new JArray(model.Versions.Select(version => new JObject
                {
                    ["VersionId"] = version.VersionId,
                    ["CampaignId"] = version.CampaignId,
                    ["OwnerCompanyId"] = version.OwnerCompanyId,
                    ["SpecializationId"] = version.SpecializationId,
                    ["VersionNumber"] = version.VersionNumber,
                    ["ProjectId"] = version.ProjectId,
                    ["EvaluationResultId"] = version.EvaluationResultId,
                    ["ReleaseDate"] = SerializeDate(version.ReleaseDate),
                    ["PreviousVersionNumber"] = version.PreviousVersionNumber.HasValue
                        ? new JValue(version.PreviousVersionNumber.Value)
                        : JValue.CreateNull(),
                    ["PreviousVersionId"] = version.PreviousVersionId,
                    ["TechnologySnapshot"] = SerializeTechnologySnapshot(
                        version.TechnologySnapshot)
                }))
            };
        }

        private static JObject SerializeTechnologySnapshot(
            AIModelTechnologySnapshot snapshot)
        {
            return new JObject
            {
                ["Availability"] = snapshot.Availability.ToString(),
                ["States"] = new JArray(snapshot.States
                    .OrderBy(item => item.Key, StringComparer.Ordinal)
                    .Select(item => new JObject
                    {
                        ["TechnologyId"] = item.Key,
                        ["IsAcquired"] = item.Value.IsAcquired,
                        ["DevelopmentLevel"] = item.Value.DevelopmentLevel
                    }))
            };
        }

        private static JObject SerializeProject(AIModelTrainingProject project)
        {
            return new JObject
            {
                ["ProjectId"] = project.ProjectId,
                ["TargetModelId"] = project.TargetModelId,
                ["CampaignId"] = project.CampaignId,
                ["OwnerCompanyId"] = project.OwnerCompanyId,
                ["Kind"] = project.Kind,
                ["SourceVersionNumber"] = project.SourceVersionNumber.HasValue
                    ? new JValue(project.SourceVersionNumber.Value)
                    : JValue.CreateNull(),
                ["State"] = project.State.ToString(),
                ["TrainingWorkCompleted"] = project.TrainingWorkCompleted,
                ["CompletedTrainingWeeks"] = project.CompletedTrainingWeeks,
                ["Evaluation"] = project.Evaluation == null
                    ? JValue.CreateNull()
                    : SerializeEvaluation(project.Evaluation)
            };
        }

        private static JObject SerializeEvaluation(ModelEvaluationResult evaluation)
        {
            return new JObject
            {
                ["ResultId"] = evaluation.ResultId,
                ["CampaignId"] = evaluation.CampaignId,
                ["OwnerCompanyId"] = evaluation.OwnerCompanyId,
                ["ModelId"] = evaluation.ModelId,
                ["SpecializationId"] = evaluation.SpecializationId,
                ["ProjectId"] = evaluation.ProjectId,
                ["SourceVersionNumber"] = evaluation.SourceVersionNumber.HasValue
                    ? new JValue(evaluation.SourceVersionNumber.Value)
                    : JValue.CreateNull(),
                ["EvaluatorSchemaVersion"] = evaluation.EvaluatorSchemaVersion,
                ["EvaluationDate"] = evaluation.HasEvaluationDate
                    ? SerializeDate(evaluation.EvaluationDate)
                    : JValue.CreateNull(),
                ["Metrics"] = new JObject(evaluation.Metrics.Select(metric =>
                    new JProperty(metric.Key, metric.Value))),
                ["OverallResult"] = evaluation.OverallResult,
                ["Passed"] = evaluation.Passed,
                ["Provenance"] = evaluation.Provenance,
                ["CriterionResults"] = new JArray(evaluation.CriterionResults.Select(result =>
                    new JObject
                    {
                        ["CriterionId"] = result.CriterionId,
                        ["MetricValue"] = result.MetricValue,
                        ["Weight"] = result.Weight,
                        ["MinimumScore"] = result.MinimumScore,
                        ["Passed"] = result.Passed
                    }))
            };
        }

        private static JObject SerializeDate(AIModelGameDate date)
        {
            return new JObject
            {
                ["Year"] = date.Year,
                ["Month"] = date.Month,
                ["Week"] = date.Week
            };
        }

        private static JObject SerializeWeekIdentity(AIModelTrainingWeekIdentity identity)
        {
            return new JObject
            {
                ["CampaignId"] = identity.CampaignId,
                ["OwnerCompanyId"] = identity.OwnerCompanyId,
                ["Date"] = SerializeDate(identity.Date)
            };
        }

        private static JObject SerializeContribution(AIModelTrainingContribution contribution)
        {
            return new JObject
            {
                ["ContributionId"] = contribution.ContributionId.ToString("D"),
                ["CampaignId"] = contribution.CampaignId,
                ["OwnerCompanyId"] = contribution.OwnerCompanyId,
                ["EmployeeId"] = contribution.EmployeeId,
                ["DepartmentId"] = contribution.DepartmentId,
                ["TrainingProjectId"] = contribution.TrainingProjectId,
                ["SourceVersionNumber"] = contribution.SourceVersionNumber.HasValue
                    ? new JValue(contribution.SourceVersionNumber.Value)
                    : JValue.CreateNull(),
                ["ModelId"] = contribution.ModelId,
                ["SpecializationId"] = contribution.SpecializationId,
                ["ContributionDate"] = SerializeDate(contribution.ContributionDate),
                ["SkillSnapshot"] = new JObject(contribution.SkillSnapshot
                    .OrderBy(skill => skill.Key, StringComparer.Ordinal)
                    .Select(skill => new JProperty(skill.Key, skill.Value))),
                ["ContributionValue"] = contribution.ContributionValue,
                ["SourceEventId"] = contribution.SourceEventId,
                ["ProcessorVersion"] = contribution.ProcessorVersion
            };
        }

        private static bool TryParseContribution(
            JToken token,
            Guid campaignId,
            int companyId,
            AIModelCatalog catalog,
            IReadOnlyDictionary<string, AIModel> models,
            IReadOnlyDictionary<string, AIModelTrainingProject> projects,
            int stateVersion,
            out AIModelTrainingContribution contribution)
        {
            contribution = null;
            if (!(token is JObject data) ||
                !TryString(data, "ContributionId", out string contributionIdText) ||
                !Guid.TryParseExact(contributionIdText, "D", out Guid contributionId) ||
                contributionId == Guid.Empty ||
                !TryString(data, "CampaignId", out string contributionCampaignId) ||
                !string.Equals(
                    contributionCampaignId,
                    campaignId.ToString("D"),
                    StringComparison.OrdinalIgnoreCase) ||
                !TryString(data, "OwnerCompanyId", out string ownerCompanyId) ||
                !int.TryParse(ownerCompanyId, NumberStyles.None, CultureInfo.InvariantCulture, out int parsedCompanyId) ||
                parsedCompanyId != companyId ||
                !TryInt(data, "EmployeeId", out int employeeId) ||
                employeeId < 0 ||
                !TryInt(data, "DepartmentId", out int departmentId) ||
                departmentId <= 0 ||
                !TryString(data, "TrainingProjectId", out string projectId) ||
                !projects.TryGetValue(projectId, out AIModelTrainingProject project))
                return false;

            int? sourceVersionNumber;
            if (stateVersion >= 3)
            {
                if (data.Property("SourceVersionNumber") == null ||
                    !TryNullableInt(data["SourceVersionNumber"], out sourceVersionNumber) ||
                    sourceVersionNumber != project.SourceVersionNumber)
                    return false;
            }
            else
            {
                sourceVersionNumber = project.SourceVersionNumber;
                if (data["SourceVersionNumber"] != null &&
                    (!TryNullableInt(data["SourceVersionNumber"], out int? legacySourceVersion) ||
                     legacySourceVersion != project.SourceVersionNumber))
                    return false;
            }

            if (!TryString(data, "ModelId", out string modelId) ||
                !models.TryGetValue(modelId, out AIModel model) ||
                !string.Equals(project.TargetModelId, model.ModelId, StringComparison.Ordinal) ||
                !string.Equals(project.CampaignId, contributionCampaignId, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(project.OwnerCompanyId, ownerCompanyId, StringComparison.Ordinal) ||
                !string.Equals(model.CampaignId, contributionCampaignId, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(model.OwnerCompanyId, ownerCompanyId, StringComparison.Ordinal) ||
                !TryString(data, "SpecializationId", out string specializationId) ||
                !string.Equals(model.TypeId, specializationId, StringComparison.Ordinal) ||
                !catalog.TryGetDefinition(specializationId, out AIModelDefinition specialization) ||
                !TryParseDate(data["ContributionDate"], out AIModelGameDate contributionDate) ||
                !(data["SkillSnapshot"] is JObject skillData) ||
                !TryDecimal(data, "ContributionValue", out decimal contributionValue) ||
                !TryString(data, "SourceEventId", out string sourceEventId) ||
                !TryString(data, "ProcessorVersion", out string processorVersion) ||
                !string.Equals(
                    processorVersion,
                    AIModelTrainingContributionProcessor.CurrentProcessorVersion,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    sourceEventId,
                    AIModelTrainingContributionProcessor.CreateSourceEventId(
                        PlayerCompanyContextResult.AvailableFor(campaignId, companyId),
                        contributionDate,
                        departmentId,
                        employeeId),
                    StringComparison.Ordinal))
                return false;

            var skills = new List<KeyValuePair<string, decimal>>();
            try
            {
                decimal weightedSkillTotal = 0m;
                decimal totalWeight = 0m;
                foreach (KeyValuePair<string, decimal> weight in specialization.RelevantEmployeeSkillWeights)
                {
                    JToken skillToken = skillData[weight.Key];
                    if (skillToken == null ||
                        !decimal.TryParse(
                            skillToken.ToString(),
                            NumberStyles.Number,
                            CultureInfo.InvariantCulture,
                            out decimal skillValue) ||
                        skillValue < 0m)
                        return false;

                    skills.Add(new KeyValuePair<string, decimal>(weight.Key, skillValue));
                    weightedSkillTotal += skillValue * weight.Value;
                    totalWeight += weight.Value;
                }
                if (skillData.Properties().Count() != skills.Count ||
                    totalWeight <= 0m ||
                    weightedSkillTotal / totalWeight != contributionValue)
                    return false;
            }
            catch (OverflowException)
            {
                return false;
            }

            try
            {
                contribution = AIModelTrainingContribution.Restore(
                    contributionId,
                    contributionCampaignId,
                    ownerCompanyId,
                    employeeId,
                    departmentId,
                    projectId,
                    sourceVersionNumber,
                    modelId,
                    specializationId,
                    contributionDate,
                    skills,
                    contributionValue,
                    sourceEventId,
                    processorVersion);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static bool TryParseProject(
            JToken token,
            Guid campaignId,
            int companyId,
            int stateVersion,
            IReadOnlyDictionary<string, string> specializationByModel,
            out AIModelTrainingProject project)
        {
            project = null;
            if (!(token is JObject data) ||
                !TryString(data, "ProjectId", out string projectId) ||
                !AIModelCatalog.IsValidIdentifier(projectId) ||
                !TryString(data, "TargetModelId", out string modelId) ||
                !AIModelCatalog.IsValidIdentifier(modelId) ||
                !TryString(data, "CampaignId", out string projectCampaignId) ||
                !string.Equals(projectCampaignId, campaignId.ToString("D"), StringComparison.OrdinalIgnoreCase) ||
                !TryString(data, "OwnerCompanyId", out string ownerCompanyId) ||
                !int.TryParse(ownerCompanyId, NumberStyles.None, CultureInfo.InvariantCulture, out int parsedCompanyId) ||
                parsedCompanyId != companyId ||
                !TryString(data, "Kind", out string kind) ||
                !AIModelTrainingProjectKind.IsKnown(kind) ||
                !TryString(data, "State", out string stateName) ||
                !Enum.TryParse(stateName, ignoreCase: false, out AIModelTrainingProjectState state) ||
                !TryNullableInt(data["SourceVersionNumber"], out int? sourceVersion) ||
                !TryParseEvaluation(
                    data["Evaluation"],
                    campaignId,
                    companyId,
                    modelId,
                    projectId,
                    specializationByModel.TryGetValue(modelId, out string specializationId)
                        ? specializationId
                        : null,
                    sourceVersion,
                    stateVersion,
                    out ModelEvaluationResult evaluation))
                return false;

            decimal trainingWorkCompleted = 0m;
            int completedTrainingWeeks = 0;
            if (stateVersion >= 4 &&
                (!TryDecimal(data, "TrainingWorkCompleted", out trainingWorkCompleted) ||
                 trainingWorkCompleted < 0m ||
                 !TryInt(data, "CompletedTrainingWeeks", out completedTrainingWeeks) ||
                 completedTrainingWeeks < 0))
                return false;

            try
            {
                project = AIModelTrainingProject.Restore(
                    projectId,
                    modelId,
                    projectCampaignId,
                    ownerCompanyId,
                    kind,
                    sourceVersion,
                    state,
                    evaluation,
                    trainingWorkCompleted,
                    completedTrainingWeeks);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static bool TryParseModel(
            JToken token,
            Guid campaignId,
            int companyId,
            AIModelCatalog catalog,
            AIModelTechnologyCatalog technologyCatalog,
            IReadOnlyDictionary<string, AIModelTrainingProject> projects,
            int stateVersion,
            out AIModel model,
            out string error)
        {
            model = null;
            error = null;
            if (!(token is JObject data) ||
                !TryString(data, "ModelId", out string modelId) ||
                !AIModelCatalog.IsValidIdentifier(modelId) ||
                !TryString(data, "CampaignId", out string modelCampaignId) ||
                !string.Equals(modelCampaignId, campaignId.ToString("D"), StringComparison.OrdinalIgnoreCase) ||
                !TryString(data, "OwnerCompanyId", out string ownerCompanyId) ||
                !int.TryParse(ownerCompanyId, NumberStyles.None, CultureInfo.InvariantCulture, out int parsedCompanyId) ||
                parsedCompanyId != companyId ||
                !TryString(data, "SpecializationId", out string specializationId) ||
                !catalog.TryGetDefinition(specializationId, out _) ||
                !TryString(data, "LifecycleState", out string lifecycleStateName) ||
                !Enum.TryParse(lifecycleStateName, ignoreCase: false, out AIModelLifecycleState lifecycleState) ||
                !TryParseDate(data["CreatedDate"], out AIModelGameDate createdDate) ||
                !(data["Versions"] is JArray versionTokens))
            {
                error = "AI model identity, specialization, lifecycle, creation date, or version list is invalid.";
                return false;
            }

            var versions = new List<AIModelVersion>();
            foreach (JToken versionToken in versionTokens)
            {
                if (!(versionToken is JObject versionData))
                {
                    error = $"Model '{modelId}' contains a non-object version record.";
                    return false;
                }
                if (!TryInt(versionData, "VersionNumber", out int versionNumber) ||
                    !TryString(versionData, "ProjectId", out string projectId))
                {
                    error = $"Model '{modelId}' has a missing or invalid version number/project ID.";
                    return false;
                }
                if (!projects.TryGetValue(projectId, out AIModelTrainingProject project))
                {
                    error = $"Model '{modelId}' version {versionNumber} references missing project '{projectId}'.";
                    return false;
                }
                if (!TryString(versionData, "EvaluationResultId", out string evaluationId) ||
                    project.Evaluation == null ||
                    !string.Equals(project.Evaluation.ResultId, evaluationId, StringComparison.Ordinal))
                {
                    error = $"Model '{modelId}' version {versionNumber} references a missing or conflicting evaluation.";
                    return false;
                }
                if (!TryParseDate(versionData["ReleaseDate"], out AIModelGameDate releaseDate) ||
                    !TryNullableInt(versionData["PreviousVersionNumber"], out int? previousVersion))
                {
                    error = $"Model '{modelId}' version {versionNumber} has invalid date or predecessor metadata.";
                    return false;
                }
                if (!TryParseTechnologySnapshot(
                        versionData["TechnologySnapshot"],
                        stateVersion,
                        specializationId,
                        out AIModelTechnologySnapshot technologySnapshot))
                {
                    error = $"Model '{modelId}' version {versionNumber} has an invalid or unavailable technology snapshot.";
                    return false;
                }

                try
                {
                    var version = new AIModelVersion(
                        modelId,
                        versionNumber,
                        project,
                        project.Evaluation,
                        releaseDate,
                        technologySnapshot);
                    if (version.PreviousVersionNumber != previousVersion ||
                        !string.Equals(version.CampaignId, modelCampaignId, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(version.OwnerCompanyId, ownerCompanyId, StringComparison.Ordinal) ||
                        (version.SpecializationId != null &&
                         !string.Equals(version.SpecializationId, specializationId, StringComparison.Ordinal)))
                        return false;
                    if (stateVersion >= EvaluationStateVersion &&
                        (versionData.Property("VersionId") == null ||
                         (string)versionData["VersionId"] != version.VersionId ||
                         (string)versionData["CampaignId"] != version.CampaignId ||
                         (string)versionData["OwnerCompanyId"] != version.OwnerCompanyId ||
                         (string)versionData["SpecializationId"] != version.SpecializationId ||
                         versionData.Property("PreviousVersionId") == null ||
                         (string)versionData["PreviousVersionId"] != version.PreviousVersionId))
                    {
                        error = $"Model '{modelId}' version {versionNumber} has conflicting immutable version metadata.";
                        return false;
                    }
                    versions.Add(version);
                }
                catch (ArgumentException ex)
                {
                    error = $"Model '{modelId}' version {versionNumber} is invalid: {ex.Message}";
                    return false;
                }
            }

            try
            {
                model = new AIModel(
                    modelId,
                    modelCampaignId,
                    ownerCompanyId,
                    specializationId,
                    createdDate,
                    lifecycleState,
                    versions);
                return true;
            }
            catch (ArgumentException ex)
            {
                error = $"Model '{modelId}' could not be reconstructed: {ex.Message}";
                return false;
            }

        }

        private static bool TryParseTechnologySnapshot(
            JToken token,
            int stateVersion,
            string specializationId,
            out AIModelTechnologySnapshot snapshot)
        {
            snapshot = null;
            if (stateVersion < 8)
            {
                snapshot = AIModelTechnologySnapshot.LegacyUnavailable;
                return true;
            }

            if (!(token is JObject data) ||
                !TryString(data, "Availability", out string availabilityName) ||
                !Enum.TryParse(
                    availabilityName,
                    ignoreCase: false,
                    out AIModelTechnologySnapshotAvailability availability) ||
                !Enum.IsDefined(
                    typeof(AIModelTechnologySnapshotAvailability),
                    availability) ||
                !string.Equals(
                    Enum.GetName(
                        typeof(AIModelTechnologySnapshotAvailability),
                        availability),
                    availabilityName,
                    StringComparison.Ordinal) ||
                !(data["States"] is JArray stateTokens))
                return false;

            if (availability ==
                AIModelTechnologySnapshotAvailability.LegacyUnavailable)
            {
                if (stateTokens.Count != 0)
                    return false;
                snapshot = AIModelTechnologySnapshot.LegacyUnavailable;
                return true;
            }

            var states = new List<KeyValuePair<string, AIModelTechnologyState>>();
            foreach (JToken stateToken in stateTokens)
            {
                if (!(stateToken is JObject stateData) ||
                    !TryString(stateData, "TechnologyId", out string technologyId) ||
                    !TryParseTechnologyState(stateToken, out AIModelTechnologyState state))
                    return false;
                states.Add(new KeyValuePair<string, AIModelTechnologyState>(
                    technologyId,
                    state));
            }

            return AIModelTechnologySnapshot.TryRestoreCaptured(
                states,
                specializationId,
                out snapshot);
        }

        private static bool TryParseEvaluation(
            JToken token,
            Guid campaignId,
            int companyId,
            string expectedModelId,
            string expectedProjectId,
            string expectedSpecializationId,
            int? expectedSourceVersion,
            int stateVersion,
            out ModelEvaluationResult evaluation)
        {
            evaluation = null;
            if (token == null || token.Type == JTokenType.Null)
                return true;
            if (!(token is JObject data) ||
                !TryString(data, "ResultId", out string resultId) ||
                !TryString(data, "ModelId", out string modelId) ||
                !TryString(data, "ProjectId", out string projectId) ||
                !TryString(data, "EvaluatorSchemaVersion", out string evaluatorVersion) ||
                !TryParseDate(data["EvaluationDate"], out AIModelGameDate evaluationDate) ||
                !(data["Metrics"] is JObject metricData) ||
                data["OverallResult"] == null ||
                !decimal.TryParse(data["OverallResult"].ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal overall) ||
                data["Passed"]?.Type != JTokenType.Boolean ||
                !TryString(data, "Provenance", out string provenance))
                return false;

            var metrics = new List<KeyValuePair<string, decimal>>();
            foreach (JProperty property in metricData.Properties())
            {
                if (!decimal.TryParse(property.Value.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal metric))
                    return false;
                metrics.Add(new KeyValuePair<string, decimal>(property.Name, metric));
            }

            try
            {
                bool hasExtendedIdentity = data.Property("CampaignId") != null ||
                    data.Property("OwnerCompanyId") != null ||
                    data.Property("SpecializationId") != null ||
                    data.Property("SourceVersionNumber") != null ||
                    data.Property("CriterionResults") != null;
                if (!hasExtendedIdentity)
                {
                    if (stateVersion >= EvaluationStateVersion &&
                        (string.Equals(evaluatorVersion, AIModelEvaluationService.CurrentEvaluatorVersion, StringComparison.Ordinal) ||
                         provenance.StartsWith(
                            AIModelEvaluationService.CurrentEvaluatorVersion + ".",
                            StringComparison.Ordinal)))
                        return false;
                    evaluation = new ModelEvaluationResult(
                        resultId,
                        modelId,
                        projectId,
                        evaluatorVersion,
                        evaluationDate,
                        metrics,
                        overall,
                        (bool)data["Passed"],
                        provenance);
                    return true;
                }

                if (stateVersion < EvaluationStateVersion ||
                    !TryString(data, "CampaignId", out string savedCampaignId) ||
                    !string.Equals(
                        savedCampaignId,
                        campaignId.ToString("D"),
                        StringComparison.OrdinalIgnoreCase) ||
                    !TryString(data, "OwnerCompanyId", out string savedCompanyId) ||
                    !int.TryParse(savedCompanyId, NumberStyles.None, CultureInfo.InvariantCulture, out int parsedCompanyId) ||
                    parsedCompanyId != companyId ||
                    !string.Equals(modelId, expectedModelId, StringComparison.Ordinal) ||
                    !string.Equals(projectId, expectedProjectId, StringComparison.Ordinal) ||
                    !string.Equals(expectedSpecializationId, (string)data["SpecializationId"], StringComparison.Ordinal) ||
                    !TryNullableInt(data["SourceVersionNumber"], out int? sourceVersion) ||
                    sourceVersion != expectedSourceVersion ||
                    !(data["CriterionResults"] is JArray criterionTokens))
                    return false;

                var criteria = new List<AIModelEvaluationCriterionResult>();
                foreach (JToken criterionToken in criterionTokens)
                {
                    if (!(criterionToken is JObject criterionData) ||
                        !TryString(criterionData, "CriterionId", out string criterionId) ||
                        !TryDecimal(criterionData, "MetricValue", out decimal metricValue) ||
                        !TryDecimal(criterionData, "Weight", out decimal weight) ||
                        !TryDecimal(criterionData, "MinimumScore", out decimal minimumScore) ||
                        criterionData["Passed"]?.Type != JTokenType.Boolean)
                        return false;
                    var criterion = new AIModelEvaluationCriterionResult(
                        criterionId,
                        metricValue,
                        weight,
                        minimumScore);
                    if (criterion.Passed != (bool)criterionData["Passed"])
                        return false;
                    criteria.Add(criterion);
                }
                if (criteria.Count == 0 ||
                    criteria.Select(item => item.CriterionId).Distinct(StringComparer.Ordinal).Count() != criteria.Count ||
                    !criteria.OrderBy(item => item.CriterionId, StringComparer.Ordinal)
                        .Select(item => new KeyValuePair<string, decimal>(item.CriterionId, item.MetricValue))
                        .SequenceEqual(metrics.OrderBy(item => item.Key, StringComparer.Ordinal)) ||
                    criteria.Sum(item => item.Weight) <= 0m)
                    return false;

                decimal expectedOverall = criteria.Sum(item => item.MetricValue * item.Weight) /
                    criteria.Sum(item => item.Weight);
                bool expectedPass = criteria.All(item => item.Passed);
                if (overall != expectedOverall || (bool)data["Passed"] != expectedPass)
                    return false;

                evaluation = new ModelEvaluationResult(
                    resultId,
                    savedCampaignId,
                    savedCompanyId,
                    modelId,
                    expectedSpecializationId,
                    projectId,
                    sourceVersion,
                    evaluatorVersion,
                    evaluationDate,
                    criteria,
                    overall,
                    expectedPass,
                    provenance);
                return true;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is OverflowException)
            {
                return false;
            }
        }

        private static bool TryParseDate(JToken token, out AIModelGameDate date)
        {
            date = default(AIModelGameDate);
            if (!(token is JObject data) ||
                !TryInt(data, "Year", out int year) ||
                !TryInt(data, "Month", out int month) ||
                !TryInt(data, "Week", out int week))
                return false;
            try
            {
                date = new AIModelGameDate(year, month, week);
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        private static bool TryParseWeekIdentity(
            JToken token,
            Guid campaignId,
            int companyId,
            out AIModelTrainingWeekIdentity? identity)
        {
            identity = null;
            if (token == null || token.Type == JTokenType.Null)
                return true;
            if (!(token is JObject data) ||
                !TryString(data, "CampaignId", out string savedCampaignId) ||
                !string.Equals(
                    savedCampaignId,
                    campaignId.ToString("D"),
                    StringComparison.OrdinalIgnoreCase) ||
                !TryString(data, "OwnerCompanyId", out string savedCompanyId) ||
                !int.TryParse(
                    savedCompanyId,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out int parsedCompanyId) ||
                parsedCompanyId != companyId ||
                !TryParseDate(data["Date"], out AIModelGameDate date))
                return false;

            try
            {
                identity = new AIModelTrainingWeekIdentity(
                    savedCampaignId,
                    savedCompanyId,
                    date);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static bool TryNullableInt(JToken token, out int? value)
        {
            value = null;
            if (token == null || token.Type == JTokenType.Null)
                return true;
            if (token.Type != JTokenType.Integer)
                return false;
            if (!int.TryParse(token.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                return false;
            value = parsed;
            return true;
        }

        private static bool TryString(JObject data, string key, out string value)
        {
            value = null;
            if (data[key]?.Type != JTokenType.String)
                return false;
            value = (string)data[key];
            return !string.IsNullOrWhiteSpace(value);
        }

        private static bool TryInt(JObject data, string key, out int value)
        {
            value = 0;
            if (data[key]?.Type != JTokenType.Integer)
                return false;
            return int.TryParse(
                data[key].ToString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out value);
        }

        private static bool TryDecimal(JObject data, string key, out decimal value)
        {
            value = 0m;
            JToken token = data[key];
            return token != null &&
                (token.Type == JTokenType.Integer || token.Type == JTokenType.Float) &&
                decimal.TryParse(
                    token.ToString(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out value);
        }
    }

    internal static class AIModelPersistenceDictionaryExtensions
    {
        public static bool TryAddCompat<TKey, TValue>(
            this IDictionary<TKey, TValue> dictionary,
            TKey key,
            TValue value)
        {
            if (dictionary.ContainsKey(key))
                return false;
            dictionary.Add(key, value);
            return true;
        }
    }
}
