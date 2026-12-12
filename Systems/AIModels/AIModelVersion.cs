using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelVersion
    {
        public string ModelId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string SpecializationId { get; }
        public int VersionNumber { get; }
        public string ProjectId { get; }
        public string SourceTrainingProjectId => ProjectId;
        public string EvaluationResultId { get; }
        public string VersionId => CreateVersionId(ModelId, VersionNumber);
        public string EvaluatorSchemaVersion { get; }
        public AIModelGameDate ReleaseDate { get; }
        public int? PreviousVersionNumber { get; }
        public int? SourceVersionNumber => PreviousVersionNumber;
        public string PreviousVersionId => PreviousVersionNumber.HasValue
            ? CreateVersionId(ModelId, PreviousVersionNumber.Value)
            : null;
        public string SourceVersionId => PreviousVersionId;
        public ModelEvaluationResult Evaluation { get; }
        public AIModelTechnologySnapshot TechnologySnapshot { get; }

        public AIModelVersion(
            string modelId,
            int versionNumber,
            AIModelTrainingProject project,
            ModelEvaluationResult evaluation)
            : this(
                modelId,
                versionNumber,
                project,
                evaluation,
                evaluation != null ? evaluation.EvaluationDate : default(AIModelGameDate),
                AIModelTechnologySnapshot.Empty)
        {
        }

        public AIModelVersion(
            string modelId,
            int versionNumber,
            AIModelTrainingProject project,
            ModelEvaluationResult evaluation,
            AIModelGameDate releaseDate)
            : this(
                modelId,
                versionNumber,
                project,
                evaluation,
                releaseDate,
                AIModelTechnologySnapshot.Empty)
        {
        }

        public AIModelVersion(
            string modelId,
            int versionNumber,
            AIModelTrainingProject project,
            ModelEvaluationResult evaluation,
            AIModelGameDate releaseDate,
            AIModelTechnologySnapshot technologySnapshot)
        {
            AIModel.RequireIdentifier(modelId, nameof(modelId));
            if (versionNumber <= 0)
                throw new ArgumentOutOfRangeException(nameof(versionNumber));
            if (project == null)
                throw new ArgumentNullException(nameof(project));
            if (evaluation == null)
                throw new ArgumentNullException(nameof(evaluation));
            if (technologySnapshot == null)
                throw new ArgumentNullException(nameof(technologySnapshot));
            if (releaseDate.Year < 1)
                throw new ArgumentException("Release date must be a valid in-game date.", nameof(releaseDate));
            if (project.State != AIModelTrainingProjectState.Released ||
                project.Evaluation == null ||
                !project.Evaluation.Passed ||
                !string.Equals(project.Evaluation.ResultId, evaluation.ResultId, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "A version can only be created from a released project with its recorded passing evaluation.",
                    nameof(project));
            }
            if (!string.Equals(project.TargetModelId, modelId, StringComparison.Ordinal) ||
                !string.Equals(evaluation.ModelId, modelId, StringComparison.Ordinal) ||
                !string.Equals(evaluation.ProjectId, project.ProjectId, StringComparison.Ordinal) ||
                (evaluation.SpecializationId != null &&
                 (!string.Equals(evaluation.CampaignId, project.CampaignId, StringComparison.Ordinal) ||
                  !string.Equals(evaluation.OwnerCompanyId, project.OwnerCompanyId, StringComparison.Ordinal) ||
                  evaluation.SourceVersionNumber != project.SourceVersionNumber)) ||
                !evaluation.Passed ||
                !evaluation.HasEvaluationDate)
            {
                throw new ArgumentException(
                    "Project and passing evaluation must target the model and project recorded by this version.");
            }

            if (project.Kind == AIModelTrainingProjectKind.InitialDevelopment &&
                (project.SourceVersionNumber.HasValue || versionNumber != 1))
            {
                throw new ArgumentException(
                    "Initial development must release version 1 without a source version.",
                    nameof(project));
            }

            if (project.Kind == AIModelTrainingProjectKind.Improvement &&
                (!project.SourceVersionNumber.HasValue ||
                 project.SourceVersionNumber.Value + 1 != versionNumber))
            {
                throw new ArgumentException(
                    "Improvement version must immediately follow its source version.",
                    nameof(project));
            }

            ModelId = modelId;
            CampaignId = project.CampaignId;
            OwnerCompanyId = project.OwnerCompanyId;
            SpecializationId = evaluation.SpecializationId;
            VersionNumber = versionNumber;
            ProjectId = project.ProjectId;
            EvaluationResultId = evaluation.ResultId;
            EvaluatorSchemaVersion = evaluation.EvaluatorSchemaVersion;
            ReleaseDate = releaseDate;
            PreviousVersionNumber = project.SourceVersionNumber;
            Evaluation = evaluation;
            TechnologySnapshot = technologySnapshot;
        }

        public static string CreateVersionId(string modelId, int versionNumber)
        {
            AIModel.RequireIdentifier(modelId, nameof(modelId));
            if (versionNumber <= 0)
                throw new ArgumentOutOfRangeException(nameof(versionNumber));
            return modelId + ".version-" + versionNumber.ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
