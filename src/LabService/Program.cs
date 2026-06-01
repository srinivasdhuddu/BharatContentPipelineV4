using LabService.Data;
using LabService.Services;
using Microsoft.EntityFrameworkCore;
using SharedLibrary.HttpClients;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
var builder = WebApplication.CreateBuilder(args);

// ─── Configuration ────────────────────────────────────────────────────────────
var sqlConn = builder.Configuration.GetConnectionString("SqlServer")
    ?? throw new InvalidOperationException("ConnectionStrings:SqlServer is required.");

// ─── EF Core ──────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<LabDbContext>(o => o.UseSqlServer(sqlConn));

// ─── Domain services ──────────────────────────────────────────────────────────
builder.Services.AddScoped<IAssetScanner, FileSystemAssetScanner>();
builder.Services.AddScoped<ISceneEditorService, SceneEditorService>();
builder.Services.AddScoped<ILabHttpDispatcher, LabHttpDispatcher>();

// ─── Outbound HTTP clients ────────────────────────────────────────────────────
// CL.5: dropped "MediaService" client. After CL.3, all asset generation goes to AssetFactoryService;
// LabService no longer talks to BGM/MediaFile endpoints directly (the client UI hits /api/media/* via Ocelot).
// CL.8: centralised registration via SharedLibrary.HttpClients with Polly retry.
builder.Services.AddBharatHttpClients(
    builder.Configuration,
    ServiceNames.AssetFactory,
    ServiceNames.CinematicRender);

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
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "LabService");

var app = builder.Build();

// ─── Ensure lab schema exists and EF migrations applied (idempotent) ─────────
using (var scope = app.Services.CreateScope())
{
    var db     = scope.ServiceProvider.GetRequiredService<LabDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        await db.Database.ExecuteSqlRawAsync(
            "IF NOT EXISTS (SELECT * FROM sys.schemas WHERE name='lab') EXEC('CREATE SCHEMA lab')");

        // EnsureCreated is a no-op when the DB already exists (it's shared with orchestrator).
        // So we explicitly CREATE TABLE IF NOT EXISTS for every lab.* table we own.
        await db.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID('lab.AssetMetadata','U') IS NULL
BEGIN
    CREATE TABLE lab.AssetMetadata (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        RelativePath    NVARCHAR(500)    NOT NULL,
        AssetKind       INT              NOT NULL,
        DisplayName     NVARCHAR(300)    NULL,
        Tags            NVARCHAR(1000)   NULL,
        IsFavorite      BIT              NOT NULL CONSTRAINT DF_lab_AssetMetadata_IsFavorite DEFAULT (0),
        ReuseCount      INT              NOT NULL CONSTRAINT DF_lab_AssetMetadata_ReuseCount DEFAULT (0),
        JobId           UNIQUEIDENTIFIER NULL,
        Language        NVARCHAR(50)     NULL,
        CreatedAt       DATETIME2        NOT NULL CONSTRAINT DF_lab_AssetMetadata_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt       DATETIME2        NOT NULL CONSTRAINT DF_lab_AssetMetadata_UpdatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_lab_AssetMetadata_RelativePath ON lab.AssetMetadata(RelativePath);
    CREATE INDEX IX_lab_AssetMetadata_AssetKind ON lab.AssetMetadata(AssetKind);
    CREATE INDEX IX_lab_AssetMetadata_Job_Lang ON lab.AssetMetadata(JobId, Language);
END;

IF OBJECT_ID('lab.SceneEdits','U') IS NULL
BEGIN
    CREATE TABLE lab.SceneEdits (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        JobId           UNIQUEIDENTIFIER NOT NULL,
        Language        NVARCHAR(50)     NOT NULL,
        SceneNumber     INT              NOT NULL,
        Version         INT              NOT NULL,
        Narration       NVARCHAR(MAX)    NULL,
        VisualHint      NVARCHAR(1000)   NULL,
        DurationMs      INT              NULL,
        ImageUrl        NVARCHAR(500)    NULL,
        EditedBy        NVARCHAR(200)    NULL,
        EditedAt        DATETIME2        NOT NULL CONSTRAINT DF_lab_SceneEdits_EditedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_lab_SceneEdits_Job_Lang_Scene ON lab.SceneEdits(JobId, Language, SceneNumber, Version DESC);
END;
");
        logger.LogInformation("LabService: lab schema verified & lab.* tables ensured.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "LabService: failed to ensure lab schema. Continuing startup.");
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
