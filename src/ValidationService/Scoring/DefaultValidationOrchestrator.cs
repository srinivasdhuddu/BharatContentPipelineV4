using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ValidationService.Scoring;

/// <summary>BNOS — default <see cref="IValidationOrchestrator"/> implementation.</summary>
/// <remarks>
/// Runs scorers sequentially in registration order (locked: CLIP → InsightFace →
/// SyncNet → BRISQUE → aesthetic → phash). Each scorer is deterministic, so the
/// orchestrator is too. No clock, no DB, no I/O beyond what the scorers do.
/// </remarks>
public sealed class DefaultValidationOrchestrator : IValidationOrchestrator
{
    private readonly IReadOnlyList<IArtifactScorer> _scorers;

    public DefaultValidationOrchestrator(IEnumerable<IArtifactScorer> scorers)
    {
        ArgumentNullException.ThrowIfNull(scorers);
        _scorers = scorers.ToList();
        if (_scorers.Count == 0)
            throw new ArgumentException("At least one scorer must be registered.", nameof(scorers));

        var dupes = _scorers.GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                            .Where(g => g.Count() > 1)
                            .Select(g => g.Key)
                            .ToList();
        if (dupes.Count > 0)
            throw new ArgumentException($"Duplicate scorer names: {string.Join(", ", dupes)}", nameof(scorers));
    }

    public IReadOnlyList<string> ScorerNames => _scorers.Select(s => s.Name).ToList();

    public async Task<ValidationReport> ScoreAsync(ArtifactScoringRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.ArtifactKey))
            throw new ArgumentException("ArtifactKey is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.ArtifactPath))
            throw new ArgumentException("ArtifactPath is required.", nameof(request));

        var scores = new List<ArtifactScore>(_scorers.Count);
        foreach (var s in _scorers)
        {
            ct.ThrowIfCancellationRequested();
            scores.Add(await s.ScoreAsync(request, ct));
        }

        return new ValidationReport(
            JobId: request.JobId,
            NarrativePlanId: request.NarrativePlanId,
            ArtifactKey: request.ArtifactKey,
            Scores: scores,
            AllThresholdsMet: scores.All(x => x.ThresholdMet));
    }
}
