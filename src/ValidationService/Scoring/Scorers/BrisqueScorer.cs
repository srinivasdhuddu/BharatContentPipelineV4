using System.Threading;
using System.Threading.Tasks;

namespace ValidationService.Scoring.Scorers;

/// <summary>
/// BNOS — BRISQUE perceptual-quality scorer (master-spec §C, scorer 4 of 6).
/// </summary>
/// <remarks>
/// Measures image quality without a reference (no-reference IQA). BRISQUE
/// natively returns a distortion score where lower is better; this contract
/// flips it to [0, 1] where higher is better, so the threshold semantics match
/// the rest of the suite. Default threshold 0.50 is the floor for "watchable".
/// </remarks>
public sealed class BrisqueScorer : IArtifactScorer
{
    public const string ScorerName = "brisque";
    public const double LockedThreshold = 0.50;

    public string Name => ScorerName;
    public double Threshold => LockedThreshold;

    public Task<ArtifactScore> ScoreAsync(ArtifactScoringRequest request, CancellationToken ct = default)
    {
        var score = DeterministicScoreHelper.ComputeScore("brisque-v1", request);
        var result = new ArtifactScore(
            ScorerName: ScorerName,
            ArtifactKey: request.ArtifactKey,
            Score: score,
            ThresholdMet: score >= LockedThreshold,
            DiagnosticsJson: DeterministicScoreHelper.DiagnosticsJson(ScorerName, score, LockedThreshold));
        return Task.FromResult(result);
    }
}
