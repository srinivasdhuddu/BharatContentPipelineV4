using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Contracts._Catalog;

/// <summary>
/// WIRE.3 — declarative catalog of every <c>Envelope&lt;T&gt;</c> payload that crosses
/// the RabbitMQ bus.  One row per (PayloadType × routing key).
///
/// This is the source of truth used by:
///   • <c>MessageCatalogTests</c> (CI) — asserts every entry has a real CLR type and
///     non-empty exchange + routing key.
///   • <c>TopologyDeclarer</c> (RELI.2) — reads the catalog at startup to declare bindings.
///   • <c>WIRE.7</c> live smoke — fans-in across all 14 services to confirm wiring.
///
/// Adding a new event:
///   1. Author the payload type under <c>SharedLibrary/Contracts/{Domain}/V{N}/</c>.
///   2. Append a new <see cref="MessageContract"/> row below.
///   3. Update <c>MessageCatalogTests.cs</c> if the producer/consumer set changes.
/// </summary>
public sealed record MessageContract(
    Type Payload,
    string Exchange,
    string RoutingKey,
    string Producer,
    ImmutableArray<string> Consumers,
    int SchemaVersion = 1);

public static class MessageCatalog
{
    /// <summary>Locked exchanges (mirror of <c>BusOptions</c> defaults — kept in sync by hand).</summary>
    public static class Exchanges
    {
        public const string Asset    = "asset";
        public const string Render   = "render";
        public const string Blender  = "blender";
        public const string Voice    = "voice";
        public const string VideoLab = "videolab";
        public const string Feedback = "feedback";
        public const string Cost     = "cost";
        public const string Job      = "job";
    }

    /// <summary>
    /// The full catalog.  Initial seed = the 11 events under <c>Contracts/Events/V1/</c>
    /// authored at CL.9.  Producer / consumer service names track <c>SharedLibrary.HttpClients.ServiceNames</c>.
    /// </summary>
    public static readonly ImmutableArray<MessageContract> Entries =
    [
        new(typeof(SharedLibrary.Events.ScriptGeneratedEvent),
            Exchanges.Job,    "job.script.generated",
            "ScriptService",
            ["OrchestratorService", "TranslationService", "ContentService"]),

        new(typeof(SharedLibrary.Events.TranslationCompleteEvent),
            Exchanges.Job,    "job.translation.complete",
            "TranslationService",
            ["OrchestratorService", "VoiceService"]),

        new(typeof(SharedLibrary.Events.NarrationGeneratedEvent),
            Exchanges.Voice,  "voice.narration.generated",
            "VoiceService",
            ["OrchestratorService", "TimelineService"]),

        new(typeof(SharedLibrary.Events.BGMSelectedEvent),
            Exchanges.Job,    "job.bgm.selected",
            "BgmService",
            ["OrchestratorService", "TimelineService"]),

        new(typeof(SharedLibrary.Events.CharacterRefsReadyEvent),
            Exchanges.Asset,  "asset.character_refs.ready",
            "AssetFactoryService",
            ["OrchestratorService", "CinematicRenderService"]),

        new(typeof(SharedLibrary.Events.ImagesGeneratedEvent),
            Exchanges.Asset,  "asset.images.generated",
            "AssetFactoryService",
            ["OrchestratorService", "CinematicRenderService"]),

        new(typeof(SharedLibrary.Events.AudioMixedEvent),
            Exchanges.VideoLab, "videolab.audio.mixed",
            "TimelineService",
            ["OrchestratorService", "CinematicRenderService"]),

        new(typeof(SharedLibrary.Events.VideosRenderedEvent),
            Exchanges.Render,   "render.videos.rendered",
            "CinematicRenderService",
            ["OrchestratorService", "ContentService"]),

        new(typeof(SharedLibrary.Events.ReviewCompletedEvent),
            Exchanges.Job,    "job.review.completed",
            "ContentService",
            ["OrchestratorService", "YouTubeService"]),

        new(typeof(SharedLibrary.Events.PublishedEvent),
            Exchanges.Job,    "job.published",
            "YouTubeService",
            ["OrchestratorService", "ContentService"]),

        new(typeof(SharedLibrary.Events.JobEvent),
            Exchanges.Job,    "job.lifecycle",
            "OrchestratorService",
            ["ContentService"]),

        // ── BL.1 — Blender domain (CinematicRenderService ⇄ BlenderWorker) ───
        new(typeof(SharedLibrary.Contracts.Blender.V1.BlenderRenderCharacterCommand),
            Exchanges.Blender, "blender.render.character.requested",
            "CinematicRenderService",
            ["BlenderWorker"]),

        new(typeof(SharedLibrary.Contracts.Blender.V1.BlenderRenderSceneCommand),
            Exchanges.Blender, "blender.render.scene.requested",
            "CinematicRenderService",
            ["BlenderWorker"]),

        new(typeof(SharedLibrary.Contracts.Blender.V1.BlenderJobCompletedEvent),
            Exchanges.Blender, "blender.job.completed",
            "BlenderWorker",
            ["CinematicRenderService", "OrchestratorService"]),

        new(typeof(SharedLibrary.Contracts.Blender.V1.BlenderJobFailedEvent),
            Exchanges.Blender, "blender.job.failed",
            "BlenderWorker",
            ["CinematicRenderService", "OrchestratorService"]),

        // ── AI.7 — Asset Intelligence (AssetIntelligenceService → Orchestrator + CinematicRender) ───
        new(typeof(SharedLibrary.Contracts.Asset.V1.AssetReadyEvent),
            Exchanges.Asset, "asset.manifest.ready",
            "AssetIntelligenceService",
            ["OrchestratorService", "CinematicRenderService"]),

        new(typeof(SharedLibrary.Contracts.Asset.V1.AssetGeneratedEvent),
            Exchanges.Asset, "asset.item.generated",
            "AssetIntelligenceService",
            ["OrchestratorService"]),

        // ── RQ.0 — Render Queue (CinematicRenderService → Orchestrator) ─────────────────────────
        new(typeof(SharedLibrary.Contracts.Render.V1.RenderJobProgressEvent),
            Exchanges.Render, "render.job.progress",
            "CinematicRenderService",
            ["OrchestratorService"]),

        new(typeof(SharedLibrary.Contracts.Render.V1.RenderReadyEvent),
            Exchanges.Render, "render.batch.ready",
            "CinematicRenderService",
            ["OrchestratorService"]),

        new(typeof(SharedLibrary.Contracts.Render.V1.RenderBatchFailedEvent),
            Exchanges.Render, "render.batch.failed",
            "CinematicRenderService",
            ["OrchestratorService"]),

        // ── VL.0 — Video Lab IR (VideoLabService → Orchestrator + YouTube) ──────────────────────
        new(typeof(SharedLibrary.Contracts.VideoLab.V1.TimelineSnapshotCreatedEvent),
            Exchanges.VideoLab, "videolab.timeline.snapshot.created",
            "VideoLabService",
            ["OrchestratorService"]),

        new(typeof(SharedLibrary.Contracts.VideoLab.V1.VideoLabFinalizedEvent),
            Exchanges.VideoLab, "videolab.publish.finalized",
            "VideoLabService",
            ["OrchestratorService", "YouTubeService"]),

        // ── FB.0 — Feedback Loop (any Lab/auto-judge → MLN.x + QG + Orchestrator) ───────────────
        new(typeof(SharedLibrary.Contracts.Feedback.V1.LabFeedbackEmittedEvent),
            Exchanges.Feedback, "feedback.lab.emitted",
            "VideoLabService",
            ["OrchestratorService", "AssetIntelligenceService", "CinematicRenderService"]),

        // ── QG.0 — Quality Gate (gate runner → Orchestrator + MLN.x negative labels) ────────────
        new(typeof(SharedLibrary.Contracts.Quality.V1.QualityGateBlockedEvent),
            Exchanges.Feedback, "feedback.quality.blocked",
            "OrchestratorService",
            ["OrchestratorService", "AssetIntelligenceService", "CinematicRenderService"]),

        // ── COST.0 — Producer-side cost meter (any service → Orchestrator bridge + MLN.x) ──────
        new(typeof(SharedLibrary.Contracts.Cost.V1.CostMeterRecordedEvent),
            Exchanges.Cost, "cost.meter.recorded",
            "ScriptService",
            ["OrchestratorService"]),
    ];

    /// <summary>Look up every contract published on a given exchange.</summary>
    public static IEnumerable<MessageContract> ByExchange(string exchange) =>
        Entries.Where(e => string.Equals(e.Exchange, exchange, StringComparison.Ordinal));

    /// <summary>Look up every contract a given service consumes.</summary>
    public static IEnumerable<MessageContract> ConsumedBy(string serviceName) =>
        Entries.Where(e => e.Consumers.Contains(serviceName, StringComparer.Ordinal));

    /// <summary>Look up every contract a given service produces.</summary>
    public static IEnumerable<MessageContract> ProducedBy(string serviceName) =>
        Entries.Where(e => string.Equals(e.Producer, serviceName, StringComparison.Ordinal));
}
