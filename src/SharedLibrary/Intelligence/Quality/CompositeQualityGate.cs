// QG.2 — CompositeQualityGate: runs all registered judges in parallel, aggregates with
// worst-wins, emits QualityGateBlockedEvent on Block via caller-supplied delegate.
//
// Sister of HeuristicFeedbackEngine (FB.2): pure orchestration, no I/O. SharedLibrary stays
// free of bus libraries — wiring of the emit delegate happens in the consuming service.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Quality.V1;

namespace SharedLibrary.Intelligence.Quality;

public sealed class CompositeQualityGate : IQualityGate
{
    private readonly IReadOnlyList<IQualityJudge> _judges;
    private readonly Func<QualityGateBlockedEvent, CancellationToken, Task>? _emitAsync;

    public CompositeQualityGate(
        IEnumerable<IQualityJudge> judges,
        Func<QualityGateBlockedEvent, CancellationToken, Task>? emitAsync = null)
    {
        if (judges is null) throw new ArgumentNullException(nameof(judges));
        _judges = judges.ToList();
        if (_judges.Count == 0) throw new ArgumentException("at least one judge required", nameof(judges));

        // Reject duplicate dimensions — one judge per dimension is the contract.
        var dups = _judges.GroupBy(j => j.Dimension, StringComparer.Ordinal)
                          .Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (dups.Count > 0)
            throw new ArgumentException($"duplicate dimensions: {string.Join(',', dups)}", nameof(judges));

        _emitAsync = emitAsync;
    }

    public IReadOnlyList<string> Dimensions => _judges.Select(j => j.Dimension).ToList();

    public async Task<QualityGateOutcome> EvaluateAsync(QualityGateRequest request, CancellationToken ct = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));

        var tasks = _judges.Select(j => j.JudgeAsync(request, ct)).ToArray();
        var checks = await Task.WhenAll(tasks).ConfigureAwait(false);

        // Worst-wins aggregation (Block > Warn > Pass).
        var overall = checks.Length == 0
            ? QualityVerdict.Pass
            : checks.Max(c => c.Verdict);

        var outcome = new QualityGateOutcome(
            request.JobId,
            request.TargetType,
            request.TargetKey,
            overall,
            checks,
            DateTime.UtcNow);

        if (overall == QualityVerdict.Block && _emitAsync is not null)
        {
            var failed = checks.Where(c => c.Verdict == QualityVerdict.Block)
                               .Select(c => c.Dimension).ToList();
            var summary = string.Join("; ",
                checks.Where(c => c.Verdict == QualityVerdict.Block).Select(c => c.Reason));
            var bus = new QualityGateBlockedEvent(
                JobId: request.JobId,
                TargetType: request.TargetType,
                TargetKey: request.TargetKey,
                FailedDimensions: failed,
                ReasonSummary: summary,
                BlockedAtUtc: outcome.EvaluatedAtUtc);
            await _emitAsync(bus, ct).ConfigureAwait(false);
        }

        return outcome;
    }
}
