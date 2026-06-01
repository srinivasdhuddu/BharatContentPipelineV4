using System;

namespace SharedLibrary.Messaging;

/// <summary>
/// PERF.5 — RabbitMQ consumer / publisher tuning knobs.
///
/// Locked profiles mirror <c>docs/perf-budgets.md §4</c>:
///   • <see cref="ConsumerProfiles.CpuBound"/>   — render workers, Blender producers (prefetch 1).
///   • <see cref="ConsumerProfiles.IoBound"/>    — asset-resolver, audit, REST proxies (prefetch 16).
///   • <see cref="ConsumerProfiles.BurstMix"/>   — default fallback when the consumer doesn't label itself (prefetch 8).
///
/// Publisher confirms are batched (max <see cref="PublisherConfirmsBatchSize"/> pending
/// or <see cref="PublisherConfirmsFlushInterval"/> elapsed, whichever comes first) so the
/// "wait-for-ack" round-trip doesn't dominate throughput on chatty exchanges.
///
/// Wired by <c>RabbitMqConsumerHost</c> (consumer side) + <c>RabbitMqMessageBus</c>
/// (publisher side); per-consumer registration deferred to RM.0 so each new
/// consumer picks its profile at the registration call-site.
/// </summary>
public sealed record ConsumerTuningOptions(
    ushort PrefetchCount,
    bool PrefetchGlobal = false,
    int MaxConcurrentConsumers = 1)
{
    public static ConsumerTuningOptions Default => ConsumerProfiles.BurstMix;
}

/// <summary>Locked profiles — see <c>docs/perf-budgets.md §4</c>.</summary>
public static class ConsumerProfiles
{
    public static readonly ConsumerTuningOptions CpuBound =
        new(PrefetchCount: 1,  PrefetchGlobal: false, MaxConcurrentConsumers: 1);

    public static readonly ConsumerTuningOptions IoBound =
        new(PrefetchCount: 16, PrefetchGlobal: false, MaxConcurrentConsumers: 4);

    public static readonly ConsumerTuningOptions BurstMix =
        new(PrefetchCount: 8,  PrefetchGlobal: false, MaxConcurrentConsumers: 2);
}

/// <summary>Publisher confirms are batched — see <c>RabbitMqMessageBus.PublishAsync</c>.</summary>
public static class PublisherTuning
{
    public const int PublisherConfirmsBatchSize = 64;
    public static readonly TimeSpan PublisherConfirmsFlushInterval = TimeSpan.FromMilliseconds(250);
}
