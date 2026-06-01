using CinematicRenderService.Services;
using CinematicRenderService.Services.Blender;
using CinematicRenderService.Services.RenderQueue;
using CinematicRenderService.Engines;
using CinematicRenderService.Data;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
using Microsoft.EntityFrameworkCore;
using SharedLibrary.Contracts.Blender.V1;
using SharedLibrary.HttpClients;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Intelligence.Render;
using SharedLibrary.Interfaces;
using SharedLibrary.Messaging;
using SharedLibrary.Ml;
using SharedLibrary.RenderEngines;
using SharedLibrary.RenderEngines.Blender;
using RqJobStore = SharedLibrary.Intelligence.Render.IRenderJobStore;
using RqInMemJobStore = SharedLibrary.Intelligence.Render.InMemoryRenderJobStore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// V3.1 CinematicRenderService :5012 � FFmpeg backend consuming RenderIR.
// All compilers are deterministic singletons. The runner is the only stateful
// boundary (process exec), gated behind an interface so tests can swap a stub.
builder.Services.AddSingleton<IWorldSimOverlay, DefaultWorldSimOverlay>();
builder.Services.AddSingleton<IFfmpegCommandBuilder, FfmpegCommandBuilder>();
builder.Services.AddSingleton<IFfmpegRunner, ProcessFfmpegRunner>();
builder.Services.AddSingleton<CinematicRenderService.Services.IRenderJobStore, CinematicRenderService.Services.InMemoryRenderJobStore>();
builder.Services.AddSingleton<IPreviewFrameRenderer, FfmpegPreviewFrameRenderer>();
builder.Services.AddHttpClient<IPerformanceScoreClient, HttpPerformanceScoreClient>();
builder.Services.AddSingleton<ICinematicRenderer, CinematicRenderer>();

// RM.1�RM.4 � four IRenderEngine implementations (locked count, lint-guarded).
// BL.2 � IBlenderJobService is now RabbitMQ-backed when the bus is configured;
// falls back to NotWired (throws with BL.x pointer) when bus DI isn't wired
// (dev-mode without infra).  EstimateAsync works for ETA pre-flight regardless.
var hasBus = !string.IsNullOrWhiteSpace(builder.Configuration.GetSection("RabbitMq")["HostName"]);
if (hasBus)
{
    builder.Services.AddBharatMessageBus(builder.Configuration);
    builder.Services.AddSingleton<BlenderJobCompletionRegistry>();
    builder.Services.AddSingleton<IBlenderJobService, RabbitMqBlenderJobService>();
    builder.Services.AddMessageHandler<BlenderJobCompletedEvent, BlenderJobCompletedHandler>(
        exchange: "blender", routingKey: "blender.job.completed");
    builder.Services.AddMessageHandler<BlenderJobFailedEvent, BlenderJobFailedHandler>(
        exchange: "blender", routingKey: "blender.job.failed");

    // BL.10 � durable side-channel audit for restart-safety.  EF impl when
    // ConnectionStrings:BlenderJobAuditDb is set, in-memory otherwise (dev/tests).
    // BlenderJobRecoveryHostedService re-publishes Pending rows on startup.
    // P1.3 � under !IsDevelopment(), a missing conn string is a prod
    //        misconfiguration; refuse to silently degrade to non-durable store.
    //        Reason-trace Ns: cinema.prelaunch.real-db.
    var blConn = builder.Configuration.GetConnectionString("BlenderJobAuditDb");
    if (!string.IsNullOrWhiteSpace(blConn))
    {
        builder.Services.AddDbContextFactory<BlDbContext>(o => o.UseSqlServer(blConn));
        builder.Services.AddSingleton<IBlenderJobAuditStore, EfBlenderJobAuditStore>();
    }
    else if (builder.Environment.IsDevelopment())
    {
        builder.Services.AddSingleton<IBlenderJobAuditStore, InMemoryBlenderJobAuditStore>();
    }
    else
    {
        throw new InvalidOperationException(
            "cinema.prelaunch.real-db|prod|BlenderJobAuditDb-required");
    }
    builder.Services.AddHostedService<BlenderJobRecoveryHostedService>();
}
else
{
    builder.Services.AddSingleton<IBlenderJobService, NotWiredBlenderJobService>();
}
builder.Services.AddSingleton<IRenderDirector, HeuristicRenderDirector>();
builder.Services.AddSingleton<IRenderEngine, SlideshowEngine>();

// P-CLEAN S10 (2026-05-30) — `Parallax2_5DEngine` and `RealParallax2_5DEngine`
// dusted to `DustForTheCinemaOS/ParallaxFakeTier/`. They were 2.5D
// depth-warp fakes pretending to be cinema 3D — substitution-debt against
// the universal Cinema OS AIM. The frozen `RenderMode.Parallax2_5D` enum
// value (Contract D-2 append-only) is retained; dispatcher calls for that
// mode now fail honestly with "no engine wired" until N20 Phase E lands
// the `RprV1RenderEngine` adapter over Rpr.V1 (RiggedArmatureBpyScript +
// EeveeNextRunner + ThirtySecondDemoComposer) as the real production
// Tier C/D/E engine.
//
// SlideshowEngine remains registered as the honest Tier A cost-floor
// fallback (Contract D-2 `ShotTier.A_Slideshow=0`).

builder.Services.AddSingleton<IRenderEngine, BlenderParametricEngine>();
builder.Services.AddSingleton<IRenderEngine, BlenderAutoDirectedEngine>();

// --- RQ.6 � Async render queue: pool + store + gate + composite dispatcher + worker --
// Triad pattern (sister of AI.5/AI.6/AI.7): IRenderWorkerPool (bounded Channel),
// IRenderJobStore (idempotent ConcurrentDictionary), IRenderReadinessGate (exactly-once
// RenderReadyEvent). CompositeRenderJobDispatcher routes by Mode to the 4 IRenderEngine
// impls registered above. RenderQueueWorker BackgroundService dequeues + dispatches +
// records + publishes the 3 RQ bus events on the `render` exchange.
//
// Gating discipline: queue triad + controller always registered (so POST /api/render/batches
// works in dev for tests); BackgroundService only when bus is configured (no point dequeuing
// when there's nowhere to publish progress/ready/failed events).
builder.Services.AddSingleton<IRenderWorkerPool, InMemoryRenderWorkerPool>();

// --- RQ.8 � EF supersession of store + gate when ConnectionStrings:RenderQueueDb is set --
// Sister-of-AI EF supersession pattern: cold-start in-memory triad keeps dev/tests simple,
// EF variants kick in when a connection string is configured. Hangfire-backed worker pool
// fan-out (cross-pod scale) is genuinely orthogonal � deferred to RQ.8.Phase2 since it's
// concurrency, not durability. Uses AddDbContextFactory so the singleton store + gate can
// spin a fresh DbContext per call without scope coupling to the BackgroundService.
// P1.3 � under !IsDevelopment(), a missing RenderQueueDb conn string is
//        a prod misconfiguration; refuse to silently degrade to a non-durable
//        store + in-process readiness gate. Reason-trace Ns:
//        cinema.prelaunch.real-db.
var rqConn = builder.Configuration.GetConnectionString("RenderQueueDb");
if (!string.IsNullOrWhiteSpace(rqConn))
{
    builder.Services.AddDbContextFactory<RqDbContext>(o => o.UseSqlServer(rqConn));
    builder.Services.AddSingleton<RqJobStore, EfRenderJobStore>();
    builder.Services.AddSingleton<IRenderReadinessGate, SqlRenderReadinessGate>();
}
else if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<RqJobStore, RqInMemJobStore>();
    builder.Services.AddSingleton<IRenderReadinessGate, InProcessRenderReadinessGate>();
}
else
{
    throw new InvalidOperationException(
        "cinema.prelaunch.real-db|prod|RenderQueueDb-required");
}
builder.Services.AddSingleton<IRenderJobDispatcher, CompositeRenderJobDispatcher>();
if (hasBus)
{
    builder.Services.AddHostedService<RenderQueueWorker>();
}

// --- COST.Bridge.Phase3 � producer-side cost meter wiring (ffmpeg compute time) --
// Books render time as Video/RenderSeconds (units = elapsed wall-clock seconds, English
// bookkeeping). Pattern is identical to ScriptService/VoiceService/TranslationService.
builder.Services.AddSingleton<IPricingTable, StaticPricingTable>();
builder.Services.AddSingleton<ICostLedger, InMemoryCostLedger>();
builder.Services.AddSingleton<CostMeterHttpForwarder>();
builder.Services.AddSingleton<ICostMeter>(sp =>
{
    var ledger = sp.GetRequiredService<ICostLedger>();
    var pricing = sp.GetRequiredService<IPricingTable>();
    var forwarder = sp.GetRequiredService<CostMeterHttpForwarder>();
    return new MeasuringCostMeter(ledger, pricing, forwarder.ForwardAsync);
});
builder.Services.AddHttpClient(CostMeterHttpForwarder.ClientName, client =>
{
    var baseUrl = builder.Configuration["Services:Orchestrator"]
                  ?? builder.Configuration["OrchestratorService:BaseUrl"]
                  ?? "http://orchestratorservice:8080";
    client.BaseAddress = new Uri(baseUrl);
});

// --- A.7 / KAN-13 � LipSync facade --------------------------------------------
// Thin HTTP client into LipSyncService (port 5029). Used by RenderController
// for talking-close-up clips and by the upcoming Director (A.8) when a scene
// shot is tagged dialogue=true. Default URL targets the compose-network host.
builder.Services.Configure<CinematicRenderService.Services.LipSync.LipSyncClientOptions>(
    builder.Configuration.GetSection("LipSync"));
builder.Services.AddHttpClient<
    CinematicRenderService.Services.LipSync.ILipSyncClient,
    CinematicRenderService.Services.LipSync.HttpLipSyncClient>((sp, c) =>
{
    var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<
        CinematicRenderService.Services.LipSync.LipSyncClientOptions>>().Value;
    c.BaseAddress = new Uri(opts.BaseUrl);
    c.Timeout = TimeSpan.FromMinutes(25);
});

// P1.6 � SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "CinematicRenderService");

// ── P-CLEAN S5 (cinema.roster.di) — universal product seam defaults ─────────
// 5 protocol-seam interfaces (ICharacterRoster, IStoryRegistry,
// IShotGraphEngine, IFormatBudget, ILeadCharacterRouter) registered with
// honest Null* defaults. POC adapters that ship hard-coded character /
// story / tier data plug in by registering AFTER this line (last-write-wins).
SharedLibrary.Intelligence.Roster.V1.RosterServiceCollectionExtensions
    .AddBharatRosterSeams(builder.Services);

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();

/// <summary>Test hook so WebApplicationFactory can pick up Program.</summary>
public partial class Program { }
