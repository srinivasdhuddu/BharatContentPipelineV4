// AI.0 — AssetIntelligenceService bootstrap.
//
// Owns schema 'ai' (per ADR-0010).  On startup creates the schema + tables
// idempotently (mirroring the LabService pattern) so cold-start CI doesn't
// need EF migrations.
//
// DI wiring binds the cold-start heuristic implementations from SharedLibrary;
// MLN.x supersedes piece-by-piece behind the same interfaces.

using AssetIntelligenceService.Data;
using AssetIntelligenceService.Services;
using AssetIntelligenceService.Services.Stores;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
using Microsoft.EntityFrameworkCore;
using SharedLibrary.Intelligence.Assets;
using SharedLibrary.Intelligence.Assets.V2.Drift;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Fitness;
using SharedLibrary.Intelligence.Assets.V2.Predictive;
using SharedLibrary.Intelligence.Assets.V2.Provenance;

var builder = WebApplication.CreateBuilder(args);

// ─── Configuration ────────────────────────────────────────────────────────────
var sqlConn = builder.Configuration.GetConnectionString("SqlServer")
    ?? throw new InvalidOperationException("ConnectionStrings:SqlServer is required.");
var mediaRoot = builder.Configuration["MediaStorage:BasePath"] ?? "/app/media";

// ─── EF Core ──────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AiDbContext>(o => o.UseSqlServer(sqlConn));

// ─── AI sub-pipeline (cold-start heuristic impls; MLN.x supersedes) ───────────
builder.Services.AddSingleton<IAssetRegistryStore, EfAssetRegistryStore>();
builder.Services.AddSingleton<IAssetPlanner, HeuristicAssetPlanner>();
builder.Services.AddSingleton<IGlobalLibrarian>(sp =>
    new FsGlobalLibrarian(sp.GetRequiredService<IAssetRegistryStore>(), mediaRoot));
builder.Services.AddSingleton<IAvailabilityProbe, ExactKeyAvailabilityProbe>();
builder.Services.AddSingleton<IEtaCalculator, HeuristicEtaCalculator>();
builder.Services.AddSingleton<IReadinessGate, InProcessReadinessGate>();
builder.Services.AddSingleton<IAssetWorkerPool>(sp =>
    new InMemoryAssetWorkerPool(
        builder.Configuration.GetValue<int?>("AssetIntelligence:WorkerPoolCapacity") ?? 256));
builder.Services.AddSingleton<IJobWorkspaceBuilder>(_ => new FsJobWorkspaceBuilder(mediaRoot));

// ─── ALS2-2 — Asset Library v2 EF-bound stores ────────────────────────────────
// All six bind onto AiDbContext via IServiceProvider scope creation, so they
// stay singleton-safe (DbContext is scoped per request).
builder.Services.AddSingleton<SharedLibrary.Intelligence.Assets.V2.FindOrGenerate.IAssetRegistry, EfV2AssetRegistry>();
builder.Services.AddSingleton<IAssetBlobStore, EfV2AssetBlobStore>();
builder.Services.AddSingleton<IAssetUsageEventLog, EfV2AssetUsageEventLog>();
builder.Services.AddSingleton<IAssetPredictiveQueue, EfV2AssetPredictiveQueue>();
builder.Services.AddSingleton<IAssetGenerationProposalStore, EfV2AssetGenerationProposalStore>();
builder.Services.AddSingleton<IAssetProvenanceStore, EfV2AssetProvenanceStore>();

// ALS2-3 — scanner→registry seeder bridge (one-shot helper, not hosted).
builder.Services.AddSingleton<AssetLibraryV2RegistrySeeder>();

// ALS2-4 — drift approval pump (Approved + ResolvedAssetId IS NULL → predictive queue).
builder.Services.AddSingleton<AssetIntelligenceService.Services.Drift.IDriftApprovalResolver,
                              AssetIntelligenceService.Services.Drift.EfDriftApprovalResolver>();
builder.Services.AddHostedService<AssetIntelligenceService.Services.Drift.DriftApprovalPump>();

// ─── Plumbing ─────────────────────────────────────────────────────────────────
builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.SetIsOriginAllowed(_ => true).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "AssetIntelligenceService");

var app = builder.Build();

// ─── Ensure ai schema exists + ai.* tables (idempotent) ──────────────────────
using (var scope = app.Services.CreateScope())
{
    var db     = scope.ServiceProvider.GetRequiredService<AiDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        await db.Database.ExecuteSqlRawAsync(
            "IF NOT EXISTS (SELECT * FROM sys.schemas WHERE name='ai') EXEC('CREATE SCHEMA ai')");

        await db.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID('ai.AssetManifests','U') IS NULL
BEGIN
    CREATE TABLE ai.AssetManifests (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        JobId           UNIQUEIDENTIFIER NOT NULL,
        PrimaryLanguage NVARCHAR(40)     NOT NULL,
        LanguagesJson   NVARCHAR(MAX)    NOT NULL,
        Source          NVARCHAR(120)    NOT NULL,
        PlannedAtUtc    DATETIME2        NOT NULL CONSTRAINT DF_ai_AssetManifests_PlannedAtUtc DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_ai_AssetManifests_Job ON ai.AssetManifests(JobId);
END;

IF OBJECT_ID('ai.AssetItems','U') IS NULL
BEGIN
    CREATE TABLE ai.AssetItems (
        Id                          UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        ManifestId                  UNIQUEIDENTIFIER NOT NULL,
        Kind                        NVARCHAR(40)     NOT NULL,
        Name                        NVARCHAR(200)    NOT NULL,
        Nativity                    NVARCHAR(40)     NOT NULL,
        StyleHash                   NVARCHAR(80)     NOT NULL,
        AssetItemKey                NVARCHAR(400)    NOT NULL,
        RequiredBySceneNumbersJson  NVARCHAR(MAX)    NOT NULL
    );
    CREATE UNIQUE INDEX UX_ai_AssetItems_Manifest_Key ON ai.AssetItems(ManifestId, AssetItemKey);
END;

IF OBJECT_ID('ai.AssetResolutions','U') IS NULL
BEGIN
    CREATE TABLE ai.AssetResolutions (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        JobId           UNIQUEIDENTIFIER NOT NULL,
        ManifestId      UNIQUEIDENTIFIER NOT NULL,
        AssetItemKey    NVARCHAR(400)    NOT NULL,
        Verdict         NVARCHAR(40)     NOT NULL,
        RegistryAssetId UNIQUEIDENTIFIER NULL,
        GenerationJobId UNIQUEIDENTIFIER NULL,
        ResolvedAtUtc   DATETIME2        NOT NULL CONSTRAINT DF_ai_AssetResolutions_ResolvedAtUtc DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_ai_AssetResolutions_Job_Item ON ai.AssetResolutions(JobId, AssetItemKey);
END;

IF OBJECT_ID('ai.AssetRegistry','U') IS NULL
BEGIN
    CREATE TABLE ai.AssetRegistry (
        Id                UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        Kind              NVARCHAR(40)     NOT NULL,
        Name              NVARCHAR(200)    NOT NULL,
        Version           INT              NOT NULL,
        Nativity          NVARCHAR(40)     NOT NULL,
        StyleHash         NVARCHAR(80)     NOT NULL,
        ClipEmbeddingJson NVARCHAR(MAX)    NULL,
        QualityScore      REAL             NULL,
        RelativePath      NVARCHAR(500)    NOT NULL,
        CreatedAtUtc      DATETIME2        NOT NULL CONSTRAINT DF_ai_AssetRegistry_CreatedAtUtc DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_ai_AssetRegistry_Key ON ai.AssetRegistry(Kind, Name, Nativity, StyleHash);
END;

IF OBJECT_ID('ai.GenerationStats','U') IS NULL
BEGIN
    CREATE TABLE ai.GenerationStats (
        Id            UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        Kind          NVARCHAR(40)     NOT NULL,
        Nativity      NVARCHAR(40)     NOT NULL,
        AvgGenSeconds INT              NOT NULL,
        SampleCount   INT              NOT NULL,
        UpdatedAtUtc  DATETIME2        NOT NULL CONSTRAINT DF_ai_GenerationStats_UpdatedAtUtc DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_ai_GenerationStats_Kind_Nativity ON ai.GenerationStats(Kind, Nativity);
END;

-- ALS2-2 — Asset Library v2 store extensions (idempotent).
IF COL_LENGTH('ai.AssetRegistry','Sha256') IS NULL
    ALTER TABLE ai.AssetRegistry ADD Sha256 NVARCHAR(64) NULL;
IF COL_LENGTH('ai.AssetRegistry','Bcp47') IS NULL
    ALTER TABLE ai.AssetRegistry ADD Bcp47 NVARCHAR(40) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_ai_AssetRegistry_Sha256' AND object_id = OBJECT_ID('ai.AssetRegistry'))
    CREATE UNIQUE INDEX UX_ai_AssetRegistry_Sha256 ON ai.AssetRegistry(Sha256) WHERE Sha256 IS NOT NULL;

IF OBJECT_ID('ai.AssetProvenance','U') IS NULL
BEGIN
    CREATE TABLE ai.AssetProvenance (
        AssetId               UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        ParentAssetIdsJson    NVARCHAR(MAX)    NOT NULL,
        Prompt                NVARCHAR(4000)   NOT NULL,
        ModelId               NVARCHAR(200)    NOT NULL,
        WeightsHash           NVARCHAR(80)     NOT NULL,
        Seed                  BIGINT           NOT NULL CONSTRAINT DF_ai_AssetProvenance_Seed DEFAULT (0),
        ClipNeighbourIdsJson  NVARCHAR(MAX)    NOT NULL,
        RecordedAtUtc         DATETIME2        NOT NULL CONSTRAINT DF_ai_AssetProvenance_RecordedAtUtc DEFAULT (SYSUTCDATETIME())
    );
END;

IF OBJECT_ID('ai.AssetBlobIndex','U') IS NULL
BEGIN
    CREATE TABLE ai.AssetBlobIndex (
        Sha256        NVARCHAR(64)  NOT NULL PRIMARY KEY,
        RelativePath  NVARCHAR(512) NOT NULL,
        Bytes         BIGINT        NOT NULL CONSTRAINT DF_ai_AssetBlobIndex_Bytes DEFAULT (0),
        WrittenAtUtc  DATETIME2     NOT NULL CONSTRAINT DF_ai_AssetBlobIndex_WrittenAtUtc DEFAULT (SYSUTCDATETIME())
    );
END;
");
        logger.LogInformation("AssetIntelligenceService: ai schema verified & ai.* tables ensured.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "AssetIntelligenceService: failed to ensure ai schema. Continuing startup.");
    }

    // PAE §3.4 — ensure [pae] schema + AssetCache tables (idempotent).
    // Single-writer convention: AssetIntelligenceService owns asset-domain
    // schemas (ai + pae). Mirrors the ai-bootstrap pattern just above.
    try
    {
        await SharedLibrary.Intelligence.Pae.V1.PaeSchemaMigration
            .ApplyAsync(sqlConn);
        logger.LogInformation("AssetIntelligenceService: pae schema verified & pae.* AssetCache tables ensured.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "AssetIntelligenceService: failed to ensure pae schema. Continuing startup.");
    }
}

if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();

public partial class Program { }
