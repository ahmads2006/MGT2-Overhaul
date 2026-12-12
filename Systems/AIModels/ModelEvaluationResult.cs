using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Globalization;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class ModelEvaluationResult
    {
        private readonly Dictionary<string, decimal> _metrics;
        private readonly AIModelEvaluationCriterionResult[] _criterionResults;

        public string ResultId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string ModelId { get; }
        public string SpecializationId { get; }
        public string ProjectId { get; }
        public int? SourceVersionNumber { get; }
        public string SourceVersionId => SourceVersionNumber.HasValue
            ? AIModelVersion.CreateVersionId(ModelId, SourceVersionNumber.Value)
            : null;
        public string EvaluatorSchemaVersion { get; }
        public string EvaluatorVersion => EvaluatorSchemaVersion;
        public AIModelGameDate EvaluationDate { get; }
        public bool HasEvaluationDate { get; }
        public IReadOnlyDictionary<string, decimal> Metrics =>
            new ReadOnlyDictionary<string, decimal>(
                new Dictionary<string, decimal>(_metrics, StringComparer.Ordinal));
        public IReadOnlyList<AIModelEvaluationCriterionResult> CriterionResults =>
            Array.AsReadOnly(_criterionResults);
        public decimal OverallResult { get; }
        public bool Passed { get; }
        public string Provenance { get; }

        public ModelEvaluationResult(
            string resultId,
            string modelId,
            string projectId,
            string evaluatorVersion,
            IEnumerable<KeyValuePair<string, decimal>> metrics)
            : this(
                resultId,
                modelId,
                projectId,
                evaluatorVersion,
                default(AIModelGameDate),
                metrics,
                0m,
                false,
                "legacy.unspecified",
                hasEvaluationDate: false,
                null,
                null,
                null,
                null,
                null)
        {
        }

        public ModelEvaluationResult(
            string resultId,
            string modelId,
            string projectId,
            string evaluatorSchemaVersion,
            AIModelGameDate evaluationDate,
            IEnumerable<KeyValuePair<string, decimal>> metrics,
            decimal overallResult,
            bool passed,
            string provenance)
            : this(
                resultId,
                modelId,
                projectId,
                evaluatorSchemaVersion,
                evaluationDate,
                metrics,
                overallResult,
                passed,
                provenance,
                hasEvaluationDate: true,
                null,
                null,
                null,
                null,
                null)
        {
        }

        public ModelEvaluationResult(
            string resultId,
            string campaignId,
            string ownerCompanyId,
            string modelId,
            string specializationId,
            string projectId,
            int? sourceVersionNumber,
            string evaluatorSchemaVersion,
            AIModelGameDate evaluationDate,
            IEnumerable<AIModelEvaluationCriterionResult> criterionResults,
            decimal overallResult,
            bool passed,
            string provenance)
            : this(
                resultId,
                modelId,
                projectId,
                evaluatorSchemaVersion,
                evaluationDate,
                (criterionResults ?? throw new ArgumentNullException(nameof(criterionResults)))
                    .Select(result => new KeyValuePair<string, decimal>(
                        result.CriterionId,
                        result.MetricValue)),
                overallResult,
                passed,
                provenance,
                hasEvaluationDate: true,
                campaignId,
                ownerCompanyId,
                specializationId,
                sourceVersionNumber,
                criterionResults)
        {
        }

        private ModelEvaluationResult(
            string resultId,
            string modelId,
            string projectId,
            string evaluatorSchemaVersion,
            AIModelGameDate evaluationDate,
            IEnumerable<KeyValuePair<string, decimal>> metrics,
            decimal overallResult,
            bool passed,
            string provenance,
            bool hasEvaluationDate,
            string campaignId,
            string ownerCompanyId,
            string specializationId,
            int? sourceVersionNumber,
            IEnumerable<AIModelEvaluationCriterionResult> criterionResults)
        {
            AIModel.RequireIdentifier(resultId, nameof(resultId));
            AIModel.RequireIdentifier(modelId, nameof(modelId));
            AIModel.RequireIdentifier(projectId, nameof(projectId));
            AIModel.RequireIdentifier(evaluatorSchemaVersion, nameof(evaluatorSchemaVersion));
            if (metrics == null)
                throw new ArgumentNullException(nameof(metrics));
            if (hasEvaluationDate && evaluationDate.Year < 1)
                throw new ArgumentException("Evaluation date must be a valid in-game date.", nameof(evaluationDate));
            if (string.IsNullOrWhiteSpace(provenance))
                throw new ArgumentException("Evaluation provenance is required.", nameof(provenance));
            if (campaignId != null &&
                (!Guid.TryParseExact(campaignId, "D", out Guid parsedCampaignId) ||
                 parsedCampaignId == Guid.Empty))
                throw new ArgumentException("Campaign ID must be a nonempty GUID.", nameof(campaignId));
            if (ownerCompanyId != null &&
                (!int.TryParse(ownerCompanyId, NumberStyles.None, CultureInfo.InvariantCulture, out int companyId) ||
                 companyId <= 0))
                throw new ArgumentException("Owner company ID must be positive.", nameof(ownerCompanyId));
            if ((campaignId == null) != (ownerCompanyId == null))
                throw new ArgumentException("Campaign and company identity must be supplied together.");
            if (specializationId != null && !AIModelCatalog.IsValidIdentifier(specializationId))
                throw new ArgumentException("Specialization ID must be valid.", nameof(specializationId));
            if (sourceVersionNumber.HasValue && sourceVersionNumber.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(sourceVersionNumber));

            _metrics = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, decimal> metric in metrics)
            {
                if (!AIModelCatalog.IsValidIdentifier(metric.Key))
                    throw new ArgumentException(
                        $"Invalid evaluation metric ID '{metric.Key}'.",
                        nameof(metrics));
                if (_metrics.ContainsKey(metric.Key))
                    throw new ArgumentException(
                        $"Duplicate evaluation metric ID '{metric.Key}'.",
                        nameof(metrics));
                _metrics.Add(metric.Key, metric.Value);
            }
            if (_metrics.Count == 0)
                throw new ArgumentException("Evaluation result must contain at least one metric.", nameof(metrics));
            _criterionResults = (criterionResults ??
                Enumerable.Empty<AIModelEvaluationCriterionResult>()).ToArray();
            if (_criterionResults.Any(result => result == null) ||
                _criterionResults.Select(result => result.CriterionId)
                    .Distinct(StringComparer.Ordinal).Count() != _criterionResults.Length ||
                (_criterionResults.Length > 0 &&
                 !_criterionResults.Select(result => result.CriterionId)
                     .OrderBy(id => id, StringComparer.Ordinal)
                     .SequenceEqual(_metrics.Keys.OrderBy(id => id, StringComparer.Ordinal), StringComparer.Ordinal)))
                throw new ArgumentException("Criterion results must uniquely match the recorded metrics.", nameof(criterionResults));

            ResultId = resultId;
            CampaignId = campaignId == null
                ? null
                : Guid.ParseExact(campaignId, "D").ToString("D");
            OwnerCompanyId = ownerCompanyId;
            ModelId = modelId;
            SpecializationId = specializationId;
            ProjectId = projectId;
            SourceVersionNumber = sourceVersionNumber;
            EvaluatorSchemaVersion = evaluatorSchemaVersion;
            EvaluationDate = evaluationDate;
            HasEvaluationDate = hasEvaluationDate;
            OverallResult = overallResult;
            Passed = passed;
            Provenance = provenance;
        }
    }
}
