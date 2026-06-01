using System.Threading;
using System.Threading.Tasks;

namespace ValidationService.Scoring.Scorers;

/// <summary>
/// BNOS — perceptual-hash continuity scorer (master-spec §C, scorer 6 of 6).
/// </summary>
/// <remarks>
/// Measures phash similarity between consecutive shots within a scene to catch
/// abrupt visual discontinuities (style drift, identity drift, lighting jumps).
/// Default threshold 0.70 is the locked floor for "feels like the same scene".
/// </remarks>
public sealed class PerceptualHashScorer : IArtifactScorer
{
    public const string ScorerName = "phash";
    public const double LockedThreshold = 0.70;

    public string Name => ScorerName;
    public double Threshold => LockedThreshold;

    public Task<ArtifactScore> ScoreAsync(ArtifactScoringRequest request, CancellationToken ct = default)
    {
        var score = DeterministicScoreHelper.ComputeScore("phash-v1", request);
        var result = new ArtifactScore(
            ScorerName: ScorerName,
            ArtifactKey: request.ArtifactKey,
            Score: score,
            ThresholdMet: score >= LockedThreshold,
            DiagnosticsJson: DeterministicScoreHelper.DiagnosticsJson(ScorerName, score, LockedThreshold));
        return Task.FromResult(result);
    }
}
