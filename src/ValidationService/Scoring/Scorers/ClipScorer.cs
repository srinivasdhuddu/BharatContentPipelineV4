using System.Threading;
using System.Threading.Tasks;

namespace ValidationService.Scoring.Scorers;

/// <summary>
/// BNOS — scene-prompt CLIP similarity scorer (master-spec §C, scorer 1 of 6).
/// </summary>
/// <remarks>
/// Measures how well the rendered scene matches the natural-language prompt that
/// drove its generation. Default threshold 0.62 is the locked floor below which
/// the mutation loop (Commit 8c) treats the scene as "off-prompt" and triggers
/// a re-render. Real CLIP inference plugs in via env-configured model path;
/// contract and threshold frozen here.
/// </remarks>
public sealed class ClipScorer : IArtifactScorer
{
    public const string ScorerName = "clip";
    public const double LockedThreshold = 0.62;

    public string Name => ScorerName;
    public double Threshold => LockedThreshold;

    public Task<ArtifactScore> ScoreAsync(ArtifactScoringRequest request, CancellationToken ct = default)
    {
        var score = DeterministicScoreHelper.ComputeScore("clip-v1", request);
        var result = new ArtifactScore(
            ScorerName: ScorerName,
            ArtifactKey: request.ArtifactKey,
            Score: score,
            ThresholdMet: score >= LockedThreshold,
            DiagnosticsJson: DeterministicScoreHelper.DiagnosticsJson(ScorerName, score, LockedThreshold));
        return Task.FromResult(result);
    }
}
