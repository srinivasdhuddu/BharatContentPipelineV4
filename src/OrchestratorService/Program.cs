using Hangfire;
using Hangfire.SqlServer;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using OrchestratorService.MessageHandlers.Render;
using OrchestratorService.Services;
using OrchestratorService.Services.Core;
using OrchestratorService.Services.StageExecutors;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.HttpClients;
using SharedLibrary.Interfaces;
using SharedLibrary.Messaging;
using SharedLibrary.Moderation;
using SharedLibrary.MotifAssets;
using SharedLibrary.Security;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
using SharedLibrary.Telemetry;
using SharedLibrary.YouTubeMonitoring;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// ── EF Core ──────────────────────────────────────────────────────────────────
var connStr = builder.Configuration.GetConnectionString("SqlServer")
    ?? throw new InvalidOperationException("ConnectionStrings:SqlServer not configured.");

builder.Services.AddDbContext<PipelineDbContext>(o => o.UseSqlServer(connStr));

// ── Hangfire ─────────────────────────────────────────────────────────────────
builder.Services.AddHangfire(cfg => cfg
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(connStr, new SqlServerStorageOptions
    {
        CommandBatchMaxTimeout       = TimeSpan.FromMinutes(5),
        SlidingInvisibilityTimeout   = TimeSpan.FromMinutes(5),
        QueuePollInterval            = TimeSpan.Zero,
        UseRecommendedIsolationLevel = true,
        DisableGlobalLocks           = true
    }));
builder.Services.AddHangfireServer();

// ── Service-to-service HTTP clients ──────────────────────────────────────────
// CL.8 — centralised registration via SharedLibrary.HttpClients. Each named
// client gets a per-service timeout + Polly retry policy (3 attempts, exp
// backoff). Base URL resolves from `Services:{ServiceName}` config or falls
// back to `http://{lowercase-name}:8080` matching docker-compose DNS.
// VideoService dropped (CL.1 deletion); MediaService dropped (CL.5 → BgmService).
builder.Services.AddBharatHttpClients(
    builder.Configuration,
    ServiceNames.Script,
    ServiceNames.Translation,
    ServiceNames.Voice,
    ServiceNames.Bgm,
    ServiceNames.AssetFactory,
    ServiceNames.CinematicRender,
    ServiceNames.YouTube,
    ServiceNames.Narrative);

// ── Pipeline Orchestrator Settings ───────────────────────────────────────────
builder.Services.Configure<PipelineOrchestratorSettings>(options =>
{
    var section = builder.Configuration.GetSection("PipelineOrchestrator");
    // CRITICAL: Sequential execution to prevent API throttling (default: true)
    options.SequentialLanguageExecution = section.GetValue("SequentialLanguageExecution", true);
    options.MaxConcurrentLanguages = section.GetValue("MaxConcurrentLanguages", 1);
    options.MaxRetriesPerStage = section.GetValue("MaxRetriesPerStage", 5);
    options.BaseRetryDelaySeconds = section.GetValue("BaseRetryDelaySeconds", 30);
    options.MaxRetryDelaySeconds = section.GetValue("MaxRetryDelaySeconds", 3600);
    options.RetryCheckIntervalSeconds = section.GetValue("RetryCheckIntervalSeconds", 30);
    options.AutoTriggerSecondaryLanguages = section.GetValue("AutoTriggerSecondaryLanguages", true);
    options.AutoUploadAfterReview = section.GetValue("AutoUploadAfterReview", false);
});

// ── Core Services ────────────────────────────────────────────────────────────
builder.Services.AddScoped<PipelineHttpClients>();
builder.Services.AddScoped<OrchestratorService.Services.Narrative.INarrativeChokepointClient,
                           OrchestratorService.Services.Narrative.HttpNarrativeChokepointClient>();
builder.Services.AddScoped<OrchestratorService.Services.Narrative.IAudienceTracePublishClient,
                           OrchestratorService.Services.Narrative.HttpAudienceTracePublishClient>();
builder.Services.AddScoped<OrchestratorService.Services.Narrative.IConductAndTraceWorkflow,
                           OrchestratorService.Services.Narrative.ConductAndTraceWorkflow>();
builder.Services.AddSingleton<OrchestratorService.Services.Narrative.INarrativePlanIdMint,
                              OrchestratorService.Services.Narrative.DeterministicNarrativePlanIdMint>();
builder.Services.AddScoped<IPipelineOrchestrator, ContentPipelineOrchestrator>();

// V3.1 — event-sourced orchestrator backing store.
builder.Services.AddScoped<IJobEventStore, SqlJobEventStore>();

// ── Execution Dispatcher (abstraction for future RabbitMQ migration) ─────────
// Currently uses Hangfire - can be replaced with RabbitMQ without changing orchestrator
builder.Services.AddScoped<IExecutionDispatcher, HangfireExecutionDispatcher>();

// ── New Pipeline Orchestrator Core ───────────────────────────────────────────
builder.Services.AddScoped<IPipelineOrchestratorCore, PipelineOrchestratorCore>();

// ── Job-level status roll-up (per-language StageStatus → Job.Status / Job.ContentStatus)
// See docs/PIPELINE_RULES.md §8
builder.Services.AddScoped<IJobStatusProjector, JobStatusProjector>();

// ── Retry Strategy ───────────────────────────────────────────────────────────
builder.Services.AddSingleton<IRetryStrategy, ExponentialBackoffRetryStrategy>();

// ── FB.Wire / QG.Wire — Feedback Loop + Quality Gate (cold-start, in-process) ────
// Closes COS-critique Gaps #3 and #4 *at runtime*, not just contract layer:
// • IFeedbackEngine is called on every approve/reject in ApprovalController, so
//   operator decisions become the rolling-window AcceptRate signal immediately.
// • IQualityGate composes every registered IQualityJudge (cold-start: AcceptRateJudge
//   only — AudioLoudnessJudge + StoryCoherenceJudge come online when CinematicRender
//   and ScriptService start emitting their numeric signals).
// Production swap path:
//   IFeedbackStore        → EF-backed `fb` schema
//   IFeedbackAggregator   → Redis sorted-sets / TimescaleDB
//   IQualityJudge (extra) → ML.NET-backed coherence/loudness heads
// All swaps are single-line DI replacements behind unchanged interfaces.
builder.Services.AddSingleton<SharedLibrary.Intelligence.Feedback.IFeedbackStore,
    SharedLibrary.Intelligence.Feedback.InMemoryFeedbackStore>();
builder.Services.AddSingleton<SharedLibrary.Intelligence.Feedback.IFeedbackAggregator,
    SharedLibrary.Intelligence.Feedback.RollingWindowFeedbackAggregator>();
builder.Services.AddSingleton<SharedLibrary.Intelligence.Feedback.IFeedbackEngine,
    SharedLibrary.Intelligence.Feedback.HeuristicFeedbackEngine>();
// Each judge is registered as IQualityJudge so CompositeQualityGate picks them all up
// via constructor-injected IEnumerable<IQualityJudge>.
builder.Services.AddSingleton<SharedLibrary.Intelligence.Quality.IQualityJudge,
    SharedLibrary.Intelligence.Quality.AcceptRateJudge>();
builder.Services.AddSingleton<SharedLibrary.Intelligence.Quality.IQualityGate,
    SharedLibrary.Intelligence.Quality.CompositeQualityGate>();

// ── COST.Wire — Producer-side cost meter (cold-start, in-process) ──────────────────
// Closes COS-critique Gap #6 *at runtime*. The existing CostTrackingService is the
// consumer-side aggregate (LanguageJobId-keyed, EF-backed); this is the *producer-side
// meter* that any service can call with what it has at the call site (JobId + Language
// + units). The Orchestrator subscribes to CostMeterRecordedEvent on the bus and folds
// each producer event into CostTrackingService. Both layers coexist by design:
// • Producers: SharedLibrary.Intelligence.Cost.ICostMeter
// • Aggregate: SharedLibrary.Interfaces.ICostTrackingService (existing)
// Production swap path:
//   IPricingTable → ConfigurablePricingTable (Azure App Config + hot reload)
//   ICostLedger   → EF-backed `cost` schema (CostEvents table + per-job rollup view)
builder.Services.AddSingleton<SharedLibrary.Intelligence.Cost.IPricingTable,
    SharedLibrary.Intelligence.Cost.StaticPricingTable>();
builder.Services.AddSingleton<SharedLibrary.Intelligence.Cost.ICostLedger,
    SharedLibrary.Intelligence.Cost.InMemoryCostLedger>();
builder.Services.AddSingleton<SharedLibrary.Intelligence.Cost.ICostMeter,
    SharedLibrary.Intelligence.Cost.MeasuringCostMeter>();

// ── Versioning Service (NEVER overwrite - always create new versions) ────────
builder.Services.AddScoped<IVersioningService, VersioningService>();

// ── Provenance Service (audit trail for all actions) ─────────────────────────
builder.Services.AddScoped<IProvenanceService, ProvenanceService>();

// ── Cost Tracking Service ────────────────────────────────────────────────────
builder.Services.AddScoped<ICostTrackingService, CostTrackingService>();

// ── Content Review Service (AI-powered review before upload) ─────────────────
builder.Services.AddScoped<IContentReviewService, ContentReviewService>();

// ── P1.8 — Content Moderation Gate (signed pre-publish block) ────────────────
//    Reason-trace Ns: cinema.prelaunch.moderation. Depends on IKeyProvider
//    (registered above via AddBharatReceiptKeys in P1.5). Real OneVideo
//    publish-path orchestrator is itself a deferred surface; the gate is
//    registered here so any future caller in OrchestratorService can resolve
//    it directly. Honest note: the legacy UploadStageExecutor does NOT call
//    the gate — the real Cinema OS does not push to YouTube; YouTube is
//    monitored read-only via IYouTubeVideoMonitor below.
builder.Services.AddBharatContentModeration();

// ── P1.8 — YouTube Video Monitor (read-only) ─────────────────────────────────
//    Reason-trace Ns: cinema.prelaunch.ytmonitor. Strict-prod / lenient-dev:
//      Development -> StubYouTubeVideoMonitor (deterministic, no network).
//      Non-Dev     -> YouTubeDataApiV3VideoMonitor, requires
//                     YOUTUBE_DATA_API__KEY in IConfiguration.
builder.Services.AddBharatYouTubeMonitoring(builder.Configuration, builder.Environment);

// ── P1.10 — Real Motif Library (signed asset manifest + resolver) ────────────
//    Reason-trace Ns: cinema.prelaunch.motif-library. Strict-prod / lenient-dev:
//      Development -> StubMotifAssetResolver (empty, honest "missing" signal).
//      Non-Dev     -> FileSystemMotifAssetResolver, requires
//                     BHARAT_MOTIF_LIBRARY__MANIFEST_PATH in IConfiguration.
//    Honest scope: pairs the symbolic CinemaOS.Music.MotifLibrary.Default()
//    palette (8 owned motif ids) with real audio assets via a signed
//    MotifAssetManifestReceipt. The audio files themselves are a musician
//    deliverable (see assets/bgm/motifs/README.md).
builder.Services.AddBharatMotifLibrary(builder.Configuration, builder.Environment);

// ── RM.5/RM.6 — Render-mode planner (chooses which IRenderEngine handles a job) ─
builder.Services.AddSingleton<SharedLibrary.RenderEngines.IRenderEnginePlanner,
    OrchestratorService.Services.Cinematic.HeuristicRenderEnginePlanner>();

// ── BL.8 — Blender queue health probe (lights up the planner's BlenderQueueHealth input).
//    Default = AssumeHealthyBlenderQueueProbe; ops swap in a real RabbitMQ-management
//    -API probe by registering IBlenderQueueHealthProbe before this line.
builder.Services.AddSingleton<SharedLibrary.RenderEngines.Blender.IBlenderQueueHealthProbe,
    SharedLibrary.RenderEngines.Blender.AssumeHealthyBlenderQueueProbe>();

// ── Phase H — Cognitive plane learning loop persistence ─────────────────────
// EfJobOutcomeStore: scoped (needs PipelineDbContext) — writes JobOutcomes on
// every render-completion; reads cached priors via JobOutcomePriorsCache (singleton).
// JobOutcomePriorsRefresher: BackgroundService that re-projects the cache every
// 60s. CognitivePlanController consumes the cache on every plan call.
builder.Services.AddSingleton<OrchestratorService.Services.JobOutcomePriorsCache>();
builder.Services.AddScoped<SharedLibrary.Intelligence.VideoLab.IJobOutcomeStore,
    OrchestratorService.Services.EfJobOutcomeStore>();
builder.Services.AddHostedService<OrchestratorService.Services.JobOutcomePriorsRefresher>();

// ── Innovation 4.1 — Replay Vault: persist JobCognitivePlan snapshots ────────
// CognitivePlanController saves a slim snapshot at plan-time; the render-completion
// handlers (Render*EventHandler) join the snapshot at outcome-time so the captured
// JobOutcomeRecord carries REAL Intent / PredictedEta / engine roster instead of
// the Phase-H placeholders. UPSERT-by-JobId; never deletes.
builder.Services.AddScoped<SharedLibrary.Intelligence.VideoLab.IJobCognitivePlanStore,
    OrchestratorService.Services.EfJobCognitivePlanStore>();

// ── Innovation 4.2 — Cinematic DNA Fingerprint cache ─────────────────────────
// Maps Fingerprint = hash(modeProfile, assetSlots, voice, bgm, sceneOrder) → SourceJobId.
// CognitivePlanController computes the fingerprint at plan-time and exposes the
// hit info on the response; RenderReadyEventHandler upserts on render success.
// UPSERT-by-Fingerprint; HitCount preserved across re-saves.
builder.Services.AddScoped<SharedLibrary.Intelligence.VideoLab.IRenderOutputCacheStore,
    OrchestratorService.Services.EfRenderOutputCacheStore>();

// ── Innovation 4.5b — Lifecycle-Gate Skip executor ────────────────────────────
// Side-effecting partner of RenderShortCircuitPlanner. Bumps the cache-hit
// counter and publishes a synthetic RenderReadyEvent to drive the existing
// render-completion lifecycle without paying for an actual render.
builder.Services.AddScoped<OrchestratorService.Services.IRenderShortCircuitExecutor,
    OrchestratorService.Services.RenderShortCircuitExecutor>();

// ── P-CLEAN S4c — Cinema OS Phase X · M.1 KAN-9 First Real Movie pilot REMOVED ─
// The entire original-pilot product (producer, verifier, renderer, ffmpeg/concat,
// Parallax/Cinematic3D/TalkingCharacter3D dispatchers, PhaseY tier guard +
// pending ledger) has been moved to DustForTheCinemaOS/PilotOne/. The
// original-pilot product was a single-narrative POC (lead+companion 5-min canonical
// script) and is incompatible with the 9-dial taxonomy lock (Contract D-2:
// Genre × Audience × Experience × Format × Duration × Language × Voice ×
// Channel × CulturalLane). It will return as data-driven seam implementations
// (ICharacterRoster, IStoryRegistry, IShotGraphEngine, IFormatBudget,
// ILeadCharacterRouter) introduced in P-CLEAN S5 (Wave 2 protocol seams).

// ── Innovation 4.5c — Render-artifact filesystem copier ───────────────────────
// Copies the source job's rendered MP4(s) into the target job's storage
// before the short-circuit publishes its synthetic RenderReadyEvent — so
// the projected VideoReady status points at a real video, not a phantom.
builder.Services.AddScoped<OrchestratorService.Services.IRenderArtifactCopier,
    OrchestratorService.Services.FilesystemRenderArtifactCopier>();

// ── Innovation 4.6 — Savings telemetry dashboard ──────────────────────────────
// Read-only aggregate over RenderOutputCache: total savings, top reused
// fingerprints, per-intent breakdown. Surfaces the cumulative ROI of all
// the cinematic-DNA cache machinery via GET /api/cognitive/savings.
builder.Services.AddScoped<OrchestratorService.Services.IRenderSavingsTelemetry,
    OrchestratorService.Services.EfRenderSavingsTelemetry>();

// ── Phase V.1 substrate — IDeterministicClock (cinema.determinism.substrate) ─
// Production wires the system clock. Test/replay harnesses inject FixedClock.
// This single seam retires DateTimeOffset.UtcNow direct reads as each
// Phase V.2 service-migration commit lands.
builder.Services.AddSingleton<SharedLibrary.Intelligence.Determinism.V1.IDeterministicClock,
    SharedLibrary.Intelligence.Determinism.V1.SystemClock>();

// ── RCOS-L1 — Receipt Bus (Ns cinema.rcos.receipts) ──────────────────────────
// Single seam through which every signed receipt produced by a live job
// (stage outcomes + the 13 orphan E12/E23..E32/E49/E50/E27 schemas) lands
// on disk at `infra/receipts/{jobId}/{schema}/{hash}.json`. GET endpoint
// at /api/receipts/{jobId} (see ReceiptsController). Charter triple keys
// are fixture (D=2753, E=17, N=3233); env/KeyVault path is operator-boundary.
//
// Root dir comes from `Receipts:RootDir`, defaulting to a container-friendly
// `/app/infra/receipts` mount (mapped in docker-compose) so receipts survive
// container restarts and a developer host (Windows) can fall back to
// `<contentRoot>/infra/receipts`.
{
    string? configured = builder.Configuration["Receipts:RootDir"];
    string rootDir = !string.IsNullOrWhiteSpace(configured)
        ? configured
        : System.IO.Path.Combine(builder.Environment.ContentRootPath, "infra", "receipts");
    var fileBus = new SharedLibrary.Receipts.FileReceiptBus(rootDir);

    // RCOS-L5 (KAN-348): expose the concrete file bus so the WorldController
    // can enumerate all jobs across the on-disk content-addressed store.
    // The L1 IReceiptBus contract only lists by jobId; world-wide aggregation
    // walks the file tree directly through FileReceiptBus.RootDir.
    builder.Services.AddSingleton(fileBus);

    // RCOS-L2 (KAN-350): live SSE fan-out at /hubs/receipts/{jobId}. The
    // BroadcastingReceiptBus decorates the file bus so every PublishAsync
    // notifies the singleton ReceiptBroadcaster after a durable write.
    builder.Services.AddSingleton<OrchestratorService.Hubs.IReceiptBroadcaster,
                                  OrchestratorService.Hubs.ReceiptBroadcaster>();
    builder.Services.AddSingleton<SharedLibrary.Receipts.IReceiptBus>(sp =>
        new OrchestratorService.Hubs.BroadcastingReceiptBus(
            fileBus,
            sp.GetRequiredService<OrchestratorService.Hubs.IReceiptBroadcaster>()));
}

// ── P1.5 (cinema.prelaunch.keys) — IKeyProvider DI registration ─────────────
// Replaces direct ReceiptKeys.{D,E,N,Fixture} references in prod code.
// Development -> CharterTripleKeyProvider (charter triple D=2753, E=17, N=3233).
// Non-Development -> EnvKeyProvider (reads RECEIPT_KEYS__D/E/N from env;
// missing values throw cinema.prelaunch.keys|prod|<key>-required).
builder.Services.AddBharatReceiptKeys(builder.Environment);

// ── P-CLEAN S5 (cinema.roster.di) — universal product seam defaults ─────────
// 5 protocol-seam interfaces (ICharacterRoster, IStoryRegistry,
// IShotGraphEngine, IFormatBudget, ILeadCharacterRouter) registered with
// honest Null* defaults. POC adapters that ship hard-coded character /
// story / tier data plug in by registering AFTER this line (last-write-wins).
SharedLibrary.Intelligence.Roster.V1.RosterServiceCollectionExtensions
    .AddBharatRosterSeams(builder.Services);

// ── RCOS-INFRA-2: CinemaOS subdomain probes ─────────────────────────────────
// 10 sealed CinemaOS subdomains (Ccg/Cpf/Cvs/Eci/Field/Music/Pcr/Reflect/
// Symbol/World) are now invoked once per real job by CinemaOsSubdomainRunner.
// Each probe emits one signed cinema.rcos.receipts.subdomain.v1 receipt via
// the L1 IReceiptBus. Per-domain Ns "cinema.<axis>.<sub>" echoed in every
// reason (charter rule #5; epic DoD).
builder.Services.AddSingleton<OrchestratorService.Stages.ICinemaOsSubdomainProbe, OrchestratorService.Stages.CcgSubdomainProbe>();
builder.Services.AddSingleton<OrchestratorService.Stages.ICinemaOsSubdomainProbe, OrchestratorService.Stages.CpfSubdomainProbe>();
builder.Services.AddSingleton<OrchestratorService.Stages.ICinemaOsSubdomainProbe, OrchestratorService.Stages.CvsSubdomainProbe>();
builder.Services.AddSingleton<OrchestratorService.Stages.ICinemaOsSubdomainProbe, OrchestratorService.Stages.EciSubdomainProbe>();
builder.Services.AddSingleton<OrchestratorService.Stages.ICinemaOsSubdomainProbe, OrchestratorService.Stages.FieldSubdomainProbe>();
builder.Services.AddSingleton<OrchestratorService.Stages.ICinemaOsSubdomainProbe, OrchestratorService.Stages.MusicSubdomainProbe>();
builder.Services.AddSingleton<OrchestratorService.Stages.ICinemaOsSubdomainProbe, OrchestratorService.Stages.PcrSubdomainProbe>();
builder.Services.AddSingleton<OrchestratorService.Stages.ICinemaOsSubdomainProbe, OrchestratorService.Stages.ReflectSubdomainProbe>();
builder.Services.AddSingleton<OrchestratorService.Stages.ICinemaOsSubdomainProbe, OrchestratorService.Stages.SymbolSubdomainProbe>();
builder.Services.AddSingleton<OrchestratorService.Stages.ICinemaOsSubdomainProbe, OrchestratorService.Stages.WorldSubdomainProbe>();
builder.Services.AddSingleton<OrchestratorService.Stages.CinemaOsSubdomainRunner>();

// ── Stage Executors (Universal Stage Engine) ─────────────────────────────────
builder.Services.AddScoped<IPipelineStageExecutor, ScriptStageExecutor>();
builder.Services.AddScoped<IPipelineStageExecutor, TranslationStageExecutor>();
builder.Services.AddScoped<IPipelineStageExecutor, VoiceStageExecutor>();
builder.Services.AddScoped<IPipelineStageExecutor, VideoStageExecutor>();
builder.Services.AddScoped<IPipelineStageExecutor, ReviewStageExecutor>();
builder.Services.AddScoped<IPipelineStageExecutor, UploadStageExecutor>();

// ── Background Worker (processes scheduled retries) ──────────────────────────
builder.Services.AddHostedService<PipelineBackgroundWorker>();

// ── RQ.7 — Render-queue completion consumers (closes the render→state-machine loop) ─
// CinematicRenderService publishes RenderReadyEvent when a batch reaches Done +
// RenderBatchFailedEvent when a batch is dead-lettered. Orchestrator consumes both,
// flips LanguageJob.VideoStatus, and triggers IJobStatusProjector for the rollup.
//
// Gated on RabbitMq:HostName configuration (sister of CinematicRenderService.Program.cs
// BL.2 gating) — dev-mode without infra still boots cleanly; the loop simply doesn't
// fire until a bus is configured. When configured, AddBharatMessageBus declares the
// 6 locked exchanges + DLX + per-context DLQs idempotently.
var hasBus = !string.IsNullOrWhiteSpace(builder.Configuration.GetSection("RabbitMq")["HostName"]);
if (hasBus)
{
    builder.Services.AddBharatMessageBus(builder.Configuration);
    builder.Services.AddMessageHandler<RenderReadyEvent, RenderReadyEventHandler>(
        exchange: RenderReadyEventHandler.Exchange,
        routingKey: RenderReadyEventHandler.RoutingKey);
    builder.Services.AddMessageHandler<RenderBatchFailedEvent, RenderBatchFailedEventHandler>(
        exchange: RenderBatchFailedEventHandler.Exchange,
        routingKey: RenderBatchFailedEventHandler.RoutingKey);
}

// ── CORS (for Angular dashboard) ─────────────────────────────────────────────
builder.Services.AddCors(o => o.AddPolicy("Dashboard", p =>
    p.WithOrigins("http://localhost:4200", "http://dashboard")
     .AllowAnyMethod()
     .AllowAnyHeader()));

// ── Health Checks ────────────────────────────────────────────────────────────
builder.Services.AddHealthChecks()
    .AddCheck<OrchestratorService.Services.Narrative.ConductAndTraceHealthCheck>(
        name: "conduct_and_trace",
        tags: new[] { "narrative", "side-path" });

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "OrchestratorService");

var app = builder.Build();

// ── Auto-create database schema on startup ────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PipelineDbContext>();
    // Use EnsureCreated for initial setup (creates schema if not exists)
    await db.Database.EnsureCreatedAsync();

    // Additive schema migrations for existing databases.
    // EnsureCreated does NOT add new columns to pre-existing tables, so we
    // apply additive ALTERs here (idempotent — check COL_LENGTH before adding).
    await db.Database.ExecuteSqlRawAsync(@"
IF COL_LENGTH('dbo.Jobs', 'DurationMinutes') IS NULL
BEGIN
    ALTER TABLE dbo.Jobs
    ADD DurationMinutes INT NOT NULL CONSTRAINT DF_Jobs_DurationMinutes DEFAULT(6);
END
");
}

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseCors("Dashboard");
app.UseAuthentication();
app.UseAuthorization();
app.UseHangfireDashboard("/hangfire");
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
// LEVEL3 Phase 16 — operational endpoints + structured request envelope counters.
app.MapHealthAndMetrics(serviceName: "OrchestratorService");
app.MapControllers();
app.Run();
