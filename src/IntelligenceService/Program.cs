using IntelligenceService.Data;
using IntelligenceService.Services;
using Microsoft.EntityFrameworkCore;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
var builder = WebApplication.CreateBuilder(args);

// ─── Configuration ────────────────────────────────────────────────────────────
var sqlConn = builder.Configuration.GetConnectionString("SqlServer")
    ?? throw new InvalidOperationException("ConnectionStrings:SqlServer is required.");

// ─── EF Core ──────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<IntelDbContext>(o => o.UseSqlServer(sqlConn));

// ─── Domain services ──────────────────────────────────────────────────────────
builder.Services.AddScoped<INarrativePlanRepository, NarrativePlanRepository>();
builder.Services.AddScoped<IMeasuredArtifactScoreRepository, MeasuredArtifactScoreRepository>();
builder.Services.AddScoped<INarrativeMutationRepository, NarrativeMutationRepository>();
builder.Services.AddScoped<IIntentConstraintsRepository, IntentConstraintsRepository>();
builder.Services.AddScoped<IAudienceTraceRepository, AudienceTraceRepository>();
builder.Services.AddScoped<IMemoryThreadRepository, MemoryThreadRepository>();
builder.Services.AddScoped<ICausalEdgeRepository, CausalEdgeRepository>();

// ─── Schema bootstrap (single writer per ADR-0010) ───────────────────────────
builder.Services.AddHostedService<IntelMigrationRunner>();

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
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "IntelligenceService");

var app = builder.Build();

if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();

/// <summary>
/// BNOS — public partial Program declaration so test projects can use
/// <c>WebApplicationFactory&lt;Program&gt;</c> against IntelligenceService.
/// </summary>
public partial class Program;
