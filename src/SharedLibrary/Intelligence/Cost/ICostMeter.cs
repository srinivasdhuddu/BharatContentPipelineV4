// COST.1 — Cost Meter interfaces (cold-start seams).
// Sister of IFeedbackEngine (FB.1). Three-tier: pricing → ledger → meter façade.
// Production swap: ConfigurablePricingTable reading from Azure App Config + EF-backed
// ledger writing to a `cost` schema. All swaps drop in behind unchanged interfaces.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces; // CostCategory

namespace SharedLibrary.Intelligence.Cost;

/// <summary>
/// Maps (Category, UnitType) → USD price per unit. Pure: no I/O, no caching.
/// Implementations supply their own lookup (config dictionary, DB row, MLN.x prediction).
/// </summary>
public interface IPricingTable
{
    /// <summary>
    /// Compute USD cost for a measured unit. Returns 0 if the (category, unitType) pair
    /// is unknown — meter then logs a warning so ops can backfill the price entry.
    /// </summary>
    decimal Price(CostCategory category, string unitType, long units);

    /// <summary>True if a price row exists for the (category, unitType) pair.</summary>
    bool HasPriceFor(CostCategory category, string unitType);
}

/// <summary>
/// Idempotent append-only store of CostEvents + rolling per-job aggregate.
/// Cold-start = ConcurrentDictionary; production = EF-backed `cost` schema.
/// </summary>
public interface ICostLedger
{
    /// <summary>Returns true if newly inserted; false if EventId already present (idempotent).</summary>
    Task<bool> AppendAsync(CostEvent evt, CancellationToken ct = default);

    Task<CostAggregate?> GetAggregateAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>Newest-first stream of events for a given job.</summary>
    Task<IReadOnlyList<CostEvent>> ListByJobAsync(Guid jobId, int take = 200, CancellationToken ct = default);
}

/// <summary>
/// Producer-side façade: services call <c>RecordAsync</c> with what they already have at
/// the call site (units + unit-type) and the meter handles pricing, idempotent storage,
/// and bus emit. Cold-start: <see cref="MeasuringCostMeter"/>.
/// </summary>
public interface ICostMeter
{
    /// <summary>
    /// Idempotent record. Returns the updated per-job aggregate if newly inserted, or null
    /// if the EventId was a duplicate. The meter computes <c>AmountUsd</c> via IPricingTable
    /// when the caller passes <c>amountUsd: null</c>; pass an explicit decimal to override
    /// (e.g. exact figure from the upstream API response).
    /// </summary>
    Task<CostAggregate?> RecordAsync(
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
        CancellationToken ct = default);

    /// <summary>Read the current per-job rollup (drives the live $/job dashboard).</summary>
    Task<CostAggregate?> GetAggregateAsync(Guid jobId, CancellationToken ct = default);
}
