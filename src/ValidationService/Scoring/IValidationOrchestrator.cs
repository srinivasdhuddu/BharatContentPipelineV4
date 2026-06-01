using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ValidationService.Scoring;

/// <summary>
/// BNOS — fans a single artifact across all 6 locked scorers and assembles a
/// <see cref="ValidationReport"/>. The mutation loop (Commit 8c) reads this
/// report and decides whether to retry the render.
/// </summary>
public interface IValidationOrchestrator
{
    /// <summary>Names of every registered scorer (in registration / locked order).</summary>
    IReadOnlyList<string> ScorerNames { get; }

    /// <summary>Run all registered scorers against one artifact.</summary>
    Task<ValidationReport> ScoreAsync(ArtifactScoringRequest request, CancellationToken ct = default);
}
