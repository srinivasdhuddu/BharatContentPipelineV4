// FB.2 — HeuristicFeedbackEngine: composes store + aggregator. Cold-start façade.
// Sister of HeuristicRenderJobDispatcher: pure orchestration, no I/O of its own. The bus
// emit is delegated to a caller-supplied delegate (kept here so SharedLibrary stays free
// of RabbitMQ.Client / IBus references — wiring happens in the consuming service).
using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Feedback.V1;

namespace SharedLibrary.Intelligence.Feedback;

public sealed class HeuristicFeedbackEngine : IFeedbackEngine
{
    private readonly IFeedbackStore _store;
    private readonly IFeedbackAggregator _aggregator;
    private readonly Func<LabFeedbackEmittedEvent, CancellationToken, Task>? _emitAsync;

    public HeuristicFeedbackEngine(
        IFeedbackStore store,
        IFeedbackAggregator aggregator,
        Func<LabFeedbackEmittedEvent, CancellationToken, Task>? emitAsync = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _aggregator = aggregator ?? throw new ArgumentNullException(nameof(aggregator));
        _emitAsync = emitAsync;
    }

    public async Task<FeedbackAggregate?> RecordAsync(FeedbackEvent evt, CancellationToken ct = default)
    {
        var inserted = await _store.AppendAsync(evt, ct).ConfigureAwait(false);
        if (!inserted) return null; // idempotent — duplicate EventId

        var agg = await _aggregator.ApplyAsync(evt, ct).ConfigureAwait(false);

        if (_emitAsync is not null)
        {
            var bus = new LabFeedbackEmittedEvent(
                EventId: evt.EventId,
                JobId: evt.JobId,
                TargetType: evt.TargetType,
                TargetKey: evt.TargetKey,
                Kind: evt.Kind,
                Score: evt.Score,
                Actor: evt.Actor,
                EmittedAtUtc: DateTime.UtcNow);
            await _emitAsync(bus, ct).ConfigureAwait(false);
        }

        return agg;
    }
}
