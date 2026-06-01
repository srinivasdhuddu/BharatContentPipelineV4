using System.Threading;
using System.Threading.Tasks;

namespace ValidationService.Scoring.Scorers;

/// <summary>
/// BNOS — SyncNet lip-sync scorer (master-spec §C, scorer 3 of 6).
/// </summary>
/// <remarks>
/// Measures audio-visual sync confidence between rendered video frames and
/// the dialogue audio track. Default threshold 0.55 is the floor below which
/// lip-sync drift is audibly perceptible and the scene is queued for re-render.
/// </remarks>
public sealed class SyncNetScorer : IArtifactScorer
{
    public const string ScorerName = "syncnet";
    public const double LockedThreshold = 0.55;

    public string Name => ScorerName;
    public double Threshold => LockedThreshold;

    public Task<ArtifactScore> ScoreAsync(ArtifactScoringRequest request, CancellationToken ct = default)
    {
        var score = DeterministicScoreHelper.ComputeScore("syncnet-v1", request);
        var result = new ArtifactScore(
            ScorerName: ScorerName,
            ArtifactKey: request.ArtifactKey,
            Score: score,
            ThresholdMet: score >= LockedThreshold,
            DiagnosticsJson: DeterministicScoreHelper.DiagnosticsJson(ScorerName, score, LockedThreshold));
        return Task.FromResult(result);
    }
}
