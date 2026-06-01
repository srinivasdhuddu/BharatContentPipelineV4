// COST.2 — MeasuringCostMeter: producer-side façade composing ledger + pricing + emit.
// Sister of HeuristicFeedbackEngine (FB.2). Pure orchestration, no I/O of its own.
// Bus emit is delegated to a caller-supplied delegate so SharedLibrary stays free of
// RabbitMQ.Client / IBus references — wiring happens in the consuming service.
using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;

namespace SharedLibrary.Intelligence.Cost;

public sealed class MeasuringCostMeter : ICostMeter
{
    private readonly ICostLedger _ledger;
    private readonly IPricingTable _pricing;
    private readonly Func<CostMeterRecordedEvent, CancellationToken, Task>? _emitAsync;

    public MeasuringCostMeter(
        ICostLedger ledger,
        IPricingTable pricing,
        Func<CostMeterRecordedEvent, CancellationToken, Task>? emitAsync = null)
    {
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _pricing = pricing ?? throw new ArgumentNullException(nameof(pricing));
        _emitAsync = emitAsync;
    }

    public async Task<CostAggregate?> RecordAsync(
        Guid eventId,
        Guid jobId,
        Language language,
        PipelineStage stage,
        CostCategory category,
        string serviceName,
        string operation,
        long units,
        string unitType,
        decimal? amountUsd = null,
        bool isRetry = false,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(serviceName)) throw new ArgumentException("serviceName required", nameof(serviceName));
        if (string.IsNullOrWhiteSpace(operation))   throw new ArgumentException("operation required",   nameof(operation));
        if (string.IsNullOrWhiteSpace(unitType))    throw new ArgumentException("unitType required",    nameof(unitType));
        if (units < 0) throw new ArgumentOutOfRangeException(nameof(units));

        // Caller-supplied amount wins (more accurate when upstream API returns exact $);
        // fall through to the pricing table when null.
        decimal usd = amountUsd ?? _pricing.Price(category, unitType, units);

        var evt = new CostEvent(
            EventId: eventId,
            JobId: jobId,
            Language: language,
            Stage: stage,
            Category: category,
            ServiceName: serviceName,
            Operation: operation,
            Units: units,
            UnitType: unitType,
            AmountUsd: usd,
            IsRetry: isRetry,
            CreatedAtUtc: DateTime.UtcNow);

        var inserted = await _ledger.AppendAsync(evt, ct).ConfigureAwait(false);
        if (!inserted) return null; // duplicate EventId — idempotent no-op

        var agg = await _ledger.GetAggregateAsync(jobId, ct).ConfigureAwait(false);

        if (_emitAsync is not null)
        {
            var bus = new CostMeterRecordedEvent(
                EventId: evt.EventId,
                JobId: evt.JobId,
                Language: evt.Language,
                Stage: evt.Stage,
                Category: evt.Category,
                ServiceName: evt.ServiceName,
                Operation: evt.Operation,
                Units: evt.Units,
                UnitType: evt.UnitType,
                AmountUsd: evt.AmountUsd,
                IsRetry: evt.IsRetry,
                EmittedAtUtc: DateTime.UtcNow);
            await _emitAsync(bus, ct).ConfigureAwait(false);
        }

        return agg;
    }

    public Task<CostAggregate?> GetAggregateAsync(Guid jobId, CancellationToken ct = default)
        => _ledger.GetAggregateAsync(jobId, ct);
}
