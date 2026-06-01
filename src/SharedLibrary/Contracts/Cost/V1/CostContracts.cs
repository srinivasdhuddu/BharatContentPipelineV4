// COST.0 — Cost Meter contracts (V1).
// Sister of FeedbackContracts (FB.0). Closes COS-critique Gap #6: producer services
// (ScriptService AOAI calls, VoiceService TTS, CinematicRenderService FFmpeg minutes,
// AssetIntelligenceService image generation) had no way to record per-call cost. The
// existing OrchestratorService.CostTrackingService is a *consumer-side aggregate* that
// requires a LanguageJobId — producers don't have it. This contract layer is the
// *producer-side meter*: any service can record with (JobId, Language, ServiceName,
// units) and the Orchestrator-side bridge (COST.Wire) translates to LanguageJobId
// before folding into the existing rollup.
//
// Lifecycle (one billed call → one meter row):
//   ScriptService finishes AOAI chat completion (1845 tokens)
//     → ICostMeter.RecordAsync(CostEvent { Units=1845, UnitType="tokens", ServiceName="ScriptService" })
//     → IPricingTable converts 1845 tokens × $0.03/1k → $0.0554 USD
//     → ICostLedger appends (idempotent on EventId) + updates per-job aggregate
//     → CostMeterRecordedEvent published on `cost` exchange
//     → Orchestrator bridge consumes → resolves LanguageJobId → CostTrackingService.RecordCostAsync
//
// All records are immutable + JSON-friendly (positional records, no DateTime defaults).
// CostCategory is reused from SharedLibrary.Interfaces to keep one enum across the
// producer-side meter and the consumer-side aggregate.
using System;
using System.Collections.Generic;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces; // for CostCategory

namespace SharedLibrary.Contracts.Cost.V1;

/// <summary>Locked unit types billed by upstream APIs. Loose strings so MLN.x can add new ones.</summary>
public static class CostUnits
{
    /// <summary>1 token ≈ 4 chars English; AOAI chat completions billed per 1k input/1k output.</summary>
    public const string Tokens          = "tokens";
    /// <summary>Character count — TranslationService / older voice APIs.</summary>
    public const string Characters      = "characters";
    /// <summary>Audio seconds — VoiceService TTS.</summary>
    public const string AudioSeconds    = "audio_seconds";
    /// <summary>Render compute seconds — CinematicRenderService FFmpeg/Blender wallclock.</summary>
    public const string RenderSeconds   = "render_seconds";
    /// <summary>1 image — AssetIntelligenceService gpt-image-1.5 generations / edits.</summary>
    public const string Images          = "images";
    /// <summary>Bytes stored — Storage cost category.</summary>
    public const string StorageBytes    = "storage_bytes";
    /// <summary>1 API call — flat-rate APIs (YouTube upload).</summary>
    public const string Calls           = "calls";
}

/// <summary>
/// One billed unit of work. Idempotency key = <see cref="EventId"/>; duplicate writes
/// with the same EventId are swallowed by the ledger (retry-safe at the call site).
/// </summary>
/// <param name="Units">How many of <paramref name="UnitType"/> were consumed (e.g. 1845 tokens).</param>
/// <param name="AmountUsd">USD cost for this single event. Computed by the meter via IPricingTable.</param>
/// <param name="IsRetry">True if this call was a retry of a previously-failed call (drives retry-cost rollup).</param>
public sealed record CostEvent(
    Guid EventId,
    Guid JobId,
    Language Language,
    PipelineStage Stage,
    CostCategory Category,
    /// <summary>Producer service name — must match SharedLibrary.HttpClients.ServiceNames.</summary>
    string ServiceName,
    /// <summary>Free-form operation tag for drill-down: "aoai.chat", "voice.tts.elevenlabs", "render.ffmpeg.compose".</summary> // LAW-6-FALLBACK-OK
    string Operation,
    long Units,
    string UnitType,
    decimal AmountUsd,
    bool IsRetry,
    DateTime CreatedAtUtc);

/// <summary>
/// Rolling per-job cost aggregate. Cold-start computes the full breakdown on every Apply;
/// fine for jobs in the &lt;500-event range. Production swap: TimescaleDB hypertable.
/// </summary>
public sealed record CostAggregate(
    Guid JobId,
    int TotalEvents,
    decimal TotalUsd,
    decimal RetryUsd,
    /// <summary>Per-CostCategory breakdown (Script / Translation / Voice / Video / Storage / Other).</summary>
    IReadOnlyDictionary<CostCategory, decimal> ByCategory,
    /// <summary>Per-Language breakdown (drives dashboard cost-per-language).</summary>
    IReadOnlyDictionary<Language, decimal> ByLanguage,
    /// <summary>Per-(ServiceName, Operation) breakdown — surfaces hotspot operations.</summary>
    IReadOnlyDictionary<string, decimal> ByOperation,
    DateTime LastUpdatedUtc);

// ---- Bus events (MessageCatalog reservation: cost.* exchange) ----

/// <summary>
/// Fan-out event emitted on every recorded CostEvent. Producer: any service running
/// the meter. Consumers: OrchestratorService (bridge to ICostTrackingService rollup),
/// MLN.x (cost prediction training), operator dashboard (live $/job).
/// </summary>
public sealed record CostMeterRecordedEvent(
    Guid EventId,
    Guid JobId,
    Language Language,
    PipelineStage Stage,
    CostCategory Category,
    string ServiceName,
    string Operation,
    long Units,
    string UnitType,
    decimal AmountUsd,
    bool IsRetry,
    DateTime EmittedAtUtc);
