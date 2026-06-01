// VL.cog.feedback — Phase H: in-memory implementation of IJobOutcomeStore.
//
// Two roles:
//   1. The default DI registration when no SQL bus is configured. Lets dev
//      mode / contract tests run the full learning loop without a database.
//   2. The reference for what the EF implementation must mimic — the test
//      suite locks behaviour against this impl, then a thinner integration
//      test confirms the EF impl agrees.
//
// All behaviour matches the IJobOutcomeStore contract verbatim. No clock
// dependency: callers pass asOfUtc, matching RenderOutcomeJournal's purity.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Thread-safe, process-local <see cref="IJobOutcomeStore"/>. Suitable for
/// tests and dev mode; production swaps in <c>EfJobOutcomeStore</c>.
/// </summary>
public sealed class InMemoryJobOutcomeStore : IJobOutcomeStore
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, JobOutcomeRecord> _byJobId = new();
    private RenderOutcomePriors _cache = NeutralColdStart();

    /// <inheritdoc />
    public Task AppendAsync(JobOutcomeRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        lock (_gate)
        {
            _byJobId[record.JobId] = record; // idempotent on JobId
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<JobOutcomeRecord>> LoadRecentAsync(
        TimeSpan lookback,
        DateTimeOffset asOfUtc,
        CancellationToken ct = default)
    {
        var cutoff = asOfUtc - lookback;
        JobOutcomeRecord[] snapshot;
        lock (_gate)
        {
            snapshot = _byJobId.Values
                .Where(r => r.CompletedAtUtc >= cutoff)
                .OrderBy(r => r.CompletedAtUtc)
                .ToArray();
        }
        return Task.FromResult<IReadOnlyList<JobOutcomeRecord>>(snapshot);
    }

    /// <inheritdoc />
    public RenderOutcomePriors GetCachedPriors()
    {
        // Volatile read — _cache is rebound atomically in RefreshCacheAsync.
        return Volatile.Read(ref _cache);
    }

    /// <inheritdoc />
    public async Task RefreshCacheAsync(
        TimeSpan lookback,
        DateTimeOffset asOfUtc,
        CancellationToken ct = default)
    {
        var records = await LoadRecentAsync(lookback, asOfUtc, ct).ConfigureAwait(false);
        var fresh = RenderOutcomeJournal.Project(records, asOfUtc, lookback);
        Volatile.Write(ref _cache, fresh);
    }

    /// <summary>The cold-start cache value: zero samples, MinValue timestamp.</summary>
    public static RenderOutcomePriors NeutralColdStart() =>
        new(
            TotalSampleCount: 0,
            ByIntent:         Array.Empty<IntentPrior>(),
            ByEngine:         Array.Empty<EnginePrior>(),
            GeneratedAtUtc:   DateTimeOffset.MinValue);
}
