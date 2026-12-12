using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelEvaluationService
    {
        public const string CurrentEvaluatorVersion = "ai-model-evaluator.v1";
        public const decimal ProvisionalMinimumScore = 50m;

        private readonly AIModelManager _models;
        private readonly IAIModelEvaluationMetricProvider _metricProvider;
        private readonly Func<AIModelGameDate> _dateProvider;

        public AIModelEvaluationService(
            AIModelManager models,
            IAIModelEvaluationMetricProvider metricProvider = null,
            Func<AIModelGameDate> dateProvider = null)
        {
            _models = models ?? throw new ArgumentNullException(nameof(models));
            _metricProvider = metricProvider ?? new AIModelContributionSkillMetricProvider();
            _dateProvider = dateProvider ?? (() => new AIModelGameDate(1, 1, 0));
        }

        public AIModelEvaluationOutcome EvaluateProject(string projectId)
        {
            if (!_models.TryResolveContext(out _, out string contextError))
                return Failure(AIModelEvaluationStatus.ContextUnavailable, contextError);
            if (!_models.TryGetOwnedProject(projectId, out AIModelTrainingProject existing, out string projectError))
            {
                return Failure(
                    IsOwnershipError(projectError)
                        ? AIModelEvaluationStatus.OwnershipMismatch
                        : AIModelEvaluationStatus.InvalidProject,
                    projectError);
            }
            if (existing.Evaluation != null)
            {
                AIModelEvaluationStatus priorStatus =
                    existing.State == AIModelTrainingProjectState.Released
                        ? AIModelEvaluationStatus.Released
                        : AIModelEvaluationStatus.AlreadyEvaluated;
                return new AIModelEvaluationOutcome(
                    priorStatus,
                    existing.Evaluation,
                    null,
                    null);
            }

            if (!_models.TryGetEvaluationInput(
                    projectId,
                    out AIModelEvaluationInput input,
                    out AIModelEvaluationStatus inputStatus,
                    out string inputError))
            {
                return Failure(inputStatus, inputError);
            }

            try
            {
                if (!TryEvaluateMetrics(
                        input,
                        out AIModelEvaluationCriterionResult[] criterionResults,
                        out decimal overall,
                        out bool passed,
                        out string metricError))
                {
                    return Failure(AIModelEvaluationStatus.InvalidSpecialization, metricError);
                }

                AIModelGameDate evaluationDate = _dateProvider();
                string provenance = CreateProvenance(input, evaluationDate);
                var evaluation = new ModelEvaluationResult(
                    CreateEvaluationId(input),
                    input.Project.CampaignId,
                    input.Project.OwnerCompanyId,
                    input.Model.ModelId,
                    input.Model.TypeId,
                    input.Project.ProjectId,
                    input.Project.SourceVersionNumber,
                    input.Specialization.EvaluationSchemaId,
                    evaluationDate,
                    criterionResults,
                    overall,
                    passed,
                    provenance);

                if (!_models.TryCommitEvaluation(
                        input.Project,
                        input.Context,
                        evaluation,
                        out AIModelEvaluationStatus commitStatus,
                        out string commitError))
                {
                    return Failure(commitStatus, commitError);
                }

                return new AIModelEvaluationOutcome(
                    passed
                        ? AIModelEvaluationStatus.EvaluatedPassed
                        : AIModelEvaluationStatus.EvaluatedFailed,
                    evaluation,
                    null,
                    null);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIModelEvaluation] Evaluation failed for project '{projectId}': {ex}");
                return Failure(
                    AIModelEvaluationStatus.InternalFailure,
                    $"Evaluation failed safely: {ex.GetType().Name}.");
            }
        }

        public AIModelEvaluationOutcome ReleaseProject(string projectId)
        {
            if (!_models.TryResolveContext(out _, out string contextError))
                return Failure(AIModelEvaluationStatus.ContextUnavailable, contextError);
            if (!_models.TryGetOwnedProject(projectId, out AIModelTrainingProject project, out string error))
            {
                return Failure(
                    IsOwnershipError(error)
                        ? AIModelEvaluationStatus.OwnershipMismatch
                        : AIModelEvaluationStatus.InvalidProject,
                    error);
            }
            if (project.Evaluation == null || !project.Evaluation.Passed)
            {
                return Failure(
                    AIModelEvaluationStatus.ReleaseConflict,
                    "A recorded passing evaluation is required before release.");
            }

            if (!_models.TryReleaseVersion(
                    projectId,
                    project.Evaluation,
                    out AIModelVersion version,
                    out AIModelEvaluationStatus status,
                    out error))
            {
                return Failure(status, error);
            }

            return new AIModelEvaluationOutcome(
                status,
                project.Evaluation,
                version,
                null);
        }

        private bool TryEvaluateMetrics(
            AIModelEvaluationInput input,
            out AIModelEvaluationCriterionResult[] results,
            out decimal overall,
            out bool passed,
            out string error)
        {
            results = Array.Empty<AIModelEvaluationCriterionResult>();
            overall = 0m;
            passed = false;
            error = null;
            if (input.Specialization.EvaluationCriteria.Count == 0 ||
                input.Specialization.EvaluationCriteria.Count !=
                    input.Specialization.EvaluationCriteriaIds.Count)
            {
                error = "Specialization evaluation criteria are missing or inconsistent.";
                return false;
            }

            try
            {
                var criteria = input.Specialization.EvaluationCriteria
                    .OrderBy(item => item.Id, StringComparer.Ordinal)
                    .ToArray();
                var evaluated = new AIModelEvaluationCriterionResult[criteria.Length];
                decimal weightedTotal = 0m;
                decimal totalWeight = 0m;
                bool everyCriterionPassed = true;
                for (int i = 0; i < criteria.Length; i++)
                {
                    AIModelEvaluationCriterionDefinition criterion = criteria[i];
                    if (criterion == null ||
                        !string.Equals(
                            criterion.Id,
                            input.Specialization.EvaluationCriteriaIds
                                .SingleOrDefault(id => string.Equals(
                                    id,
                                    criterion.Id,
                                    StringComparison.Ordinal)),
                            StringComparison.Ordinal) ||
                        !_metricProvider.TryGetMetric(
                            criterion.Id,
                            input.Model,
                            input.Project,
                            input.Contributions,
                            out decimal metric,
                            out error) ||
                        metric < 0m)
                    {
                        error = error ?? $"Criterion '{criterion?.Id}' is invalid or has no metric.";
                        return false;
                    }

                    evaluated[i] = new AIModelEvaluationCriterionResult(
                        criterion.Id,
                        metric,
                        criterion.Weight,
                        criterion.MinimumScore);
                    weightedTotal = checked(weightedTotal + checked(metric * criterion.Weight));
                    totalWeight = checked(totalWeight + criterion.Weight);
                    everyCriterionPassed &= evaluated[i].Passed;
                }
                if (totalWeight <= 0m)
                {
                    error = "Evaluation criteria have no positive total weight.";
                    return false;
                }

                results = evaluated;
                overall = weightedTotal / totalWeight;
                passed = everyCriterionPassed;
                return true;
            }
            catch (OverflowException ex)
            {
                error = $"Evaluation criteria could not be calculated: {ex.Message}";
                return false;
            }
        }

        private static string CreateEvaluationId(AIModelEvaluationInput input)
        {
            return "evaluation-" + Hash(
                input.Project.CampaignId + "|" +
                input.Project.OwnerCompanyId + "|" +
                input.Project.ProjectId + "|" +
                input.Specialization.EvaluationSchemaId);
        }

        private static string CreateProvenance(
            AIModelEvaluationInput input,
            AIModelGameDate evaluationDate)
        {
            string source = string.Join(
                "|",
                input.Contributions
                    .OrderBy(item => item.Contribution.ContributionDate.Year)
                    .ThenBy(item => item.Contribution.ContributionDate.Month)
                    .ThenBy(item => item.Contribution.ContributionDate.Week)
                    .ThenBy(item => item.Contribution.SourceEventId, StringComparer.Ordinal)
                    .Select(item => string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}:{1}",
                        item.Contribution.ContributionId.ToString("D"),
                        item.ConsumedWork)));
            return CurrentEvaluatorVersion + "." +
                evaluationDate.Year.ToString(CultureInfo.InvariantCulture) + "-" +
                evaluationDate.Month.ToString(CultureInfo.InvariantCulture) + "-" +
                evaluationDate.Week.ToString(CultureInfo.InvariantCulture) + "." +
                Hash(input.Model.ModelId + "|" + input.Project.ProjectId + "|" + source);
        }

        private static string Hash(string value)
        {
            using (SHA256 algorithm = SHA256.Create())
            {
                byte[] bytes = algorithm.ComputeHash(Encoding.UTF8.GetBytes(value));
                return string.Concat(bytes.Take(16).Select(item =>
                    item.ToString("x2", CultureInfo.InvariantCulture)));
            }
        }

        private static AIModelEvaluationOutcome Failure(
            AIModelEvaluationStatus status,
            string error)
        {
            return new AIModelEvaluationOutcome(status, null, null, error);
        }

        private static bool IsOwnershipError(string error)
        {
            return error != null &&
                (error.IndexOf("ownership", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 error.IndexOf("not owned", StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
