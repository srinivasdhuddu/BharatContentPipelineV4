using ValidationService.Scoring;
using ValidationService.Scoring.Scorers;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(o => o.ListenAnyIP(8080));

// ─── BNOS Commit 8b — locked 6-scorer suite (master-spec §C) ─────────────────
// All scorers are deterministic by design: same artifact path + reference path =>
// byte-identical score. Real ONNX model inference plugs in via env-configured
// model paths in a follow-up commit; the contract and threshold ladder are
// frozen here.
builder.Services.AddSingleton<IArtifactScorer, ClipScorer>();
builder.Services.AddSingleton<IArtifactScorer, InsightFaceScorer>();
builder.Services.AddSingleton<IArtifactScorer, SyncNetScorer>();
builder.Services.AddSingleton<IArtifactScorer, BrisqueScorer>();
builder.Services.AddSingleton<IArtifactScorer, AestheticScorer>();
builder.Services.AddSingleton<IArtifactScorer, PerceptualHashScorer>();

builder.Services.AddSingleton<IValidationOrchestrator>(sp =>
    new DefaultValidationOrchestrator(sp.GetServices<IArtifactScorer>()));

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "ValidationService");

var app = builder.Build();

if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();

/// <summary>
/// BNOS — public partial Program declaration so test projects can use
/// <c>WebApplicationFactory&lt;Program&gt;</c> against ValidationService.
/// </summary>
public partial class Program;
