using System.Threading;
using System.Threading.Tasks;

namespace ValidationService.Scoring;

/// <summary>
/// BNOS — contract for one of the 6 locked post-render scorers (master-spec §C):
/// CLIP, InsightFace, SyncNet, BRISQUE, aesthetic, perceptual-hash.
/// </summary>
/// <remarks>
/// <para>
/// Implementations MUST be deterministic for a given <see cref="ArtifactScoringRequest"/>:
/// same artifact path + reference path ⇒ byte-identical score. This is what lets
/// the mutation loop (Commit 8c) reason about whether a re-render actually
/// improved an objective metric.
/// </para>
/// <para>
/// Real ONNX model inference plugs in behind this interface via an environment-
/// configured model path. The contract — <see cref="Name"/>, <see cref="Threshold"/>,
/// scoring inputs and output shape — is frozen here in Commit 8b.
/// </para>
/// </remarks>
public interface IArtifactScorer
{
    /// <summary>Stable name used in <c>intel.MeasuredArtifactScores.ScorerName</c>.</summary>
    string Name { get; }

    /// <summary>The locked pass/fail threshold for this scorer in [0, 1].</summary>
    double Threshold { get; }

    /// <summary>Compute a score in [0, 1]. Higher = better.</summary>
    Task<ArtifactScore> ScoreAsync(ArtifactScoringRequest request, CancellationToken ct = default);
}
