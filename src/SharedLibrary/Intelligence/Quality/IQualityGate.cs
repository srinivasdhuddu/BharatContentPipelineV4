// QG.1 — Quality Gate interfaces (cold-start seams).
// Two-tier: many <see cref="IQualityJudge"/> instances + one <see cref="IQualityGate"/> that
// composes them. Production swap = inject ML.NET-backed judges (story-coherence head, loudness
// head) without touching the gate or its callers.
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Quality.V1;

namespace SharedLibrary.Intelligence.Quality;

/// <summary>
/// One judge = one quality dimension. Pure: (request, feedback-snapshot) → verdict.
/// Implementations MUST NOT do I/O on the bus or the FB store directly — they receive
/// any feedback aggregate they need pre-fetched by the gate (so gate can batch reads).
/// </summary>
public interface IQualityJudge
{
    /// <summary>The dimension this judge owns. One judge per dimension; gate dedups by this.</summary>
    string Dimension { get; }

    /// <summary>Evaluate. Must return a result whose <see cref="QualityCheckResult.Dimension"/> equals <see cref="Dimension"/>.</summary>
    Task<QualityCheckResult> JudgeAsync(QualityGateRequest request, CancellationToken ct = default);
}

/// <summary>
/// Composes registered judges, runs them in parallel, aggregates verdicts (worst wins),
/// and emits <see cref="QualityGateBlockedEvent"/> on Block via the caller-supplied delegate.
/// </summary>
public interface IQualityGate
{
    /// <summary>Names of judges this gate will run. Stable order, surfaced for operator UI.</summary>
    IReadOnlyList<string> Dimensions { get; }

    Task<QualityGateOutcome> EvaluateAsync(QualityGateRequest request, CancellationToken ct = default);
}
