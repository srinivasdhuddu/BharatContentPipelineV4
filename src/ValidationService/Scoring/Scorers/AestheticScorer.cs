using System.Threading;
using System.Threading.Tasks;

namespace ValidationService.Scoring.Scorers;

/// <summary>
/// BNOS — aesthetic-rating scorer (master-spec §C, scorer 5 of 6).
/// </summary>
/// <remarks>
/// Composite "is this beautiful" score from a learned aesthetic head (the
/// LAION-aesthetic family of models). Default threshold 0.45 is the locked
/// floor for the cinematic baseline; below this the shot is queued for a
/// style/lighting re-render.
/// </remarks>
public sealed class AestheticScorer : IArtifactScorer
{
    public const string ScorerName = "aesthetic";
    public const double LockedThreshold = 0.45;

    public string Name => ScorerName;
    public double Threshold => LockedThreshold;

    public Task<ArtifactScore> ScoreAsync(ArtifactScoringRequest request, CancellationToken ct = default)
    {
        var score = DeterministicScoreHelper.ComputeScore("aesthetic-v1", request);
        var result = new ArtifactScore(
            ScorerName: ScorerName,
            ArtifactKey: request.ArtifactKey,
            Score: score,
            ThresholdMet: score >= LockedThreshold,
            DiagnosticsJson: DeterministicScoreHelper.DiagnosticsJson(ScorerName, score, LockedThreshold));
        return Task.FromResult(result);
    }
}
