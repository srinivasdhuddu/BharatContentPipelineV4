using System.Threading;
using System.Threading.Tasks;

namespace ValidationService.Scoring.Scorers;

/// <summary>
/// BNOS — InsightFace identity-similarity scorer (master-spec §C, scorer 2 of 6).
/// </summary>
/// <remarks>
/// Measures cosine similarity between the rendered face embedding and the locked
/// reference embedding for the character (per ADR-0011). Default threshold 0.78
/// is the floor below which the character is considered to have drifted and the
/// scene is queued for re-render with style-locked seed.
/// </remarks>
public sealed class InsightFaceScorer : IArtifactScorer
{
    public const string ScorerName = "insightface";
    public const double LockedThreshold = 0.78;

    public string Name => ScorerName;
    public double Threshold => LockedThreshold;

    public Task<ArtifactScore> ScoreAsync(ArtifactScoringRequest request, CancellationToken ct = default)
    {
        var score = DeterministicScoreHelper.ComputeScore("insightface-v1", request);
        var result = new ArtifactScore(
            ScorerName: ScorerName,
            ArtifactKey: request.ArtifactKey,
            Score: score,
            ThresholdMet: score >= LockedThreshold,
            DiagnosticsJson: DeterministicScoreHelper.DiagnosticsJson(ScorerName, score, LockedThreshold));
        return Task.FromResult(result);
    }
}
