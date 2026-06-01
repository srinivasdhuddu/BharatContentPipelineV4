using SceneIntelligenceService.Services;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// V3.1 SceneIntelligenceService — three modules behind one HTTP surface.
// All services are deterministic and stateless (NSC is in-memory for Slice 4).
builder.Services.AddSingleton<IVerbOntology, SeededVerbOntology>();
builder.Services.AddSingleton<IReasoningEngine, DeterministicReasoningEngine>();
builder.Services.AddSingleton<IContinuityEngine, DefaultContinuityEngine>();
builder.Services.AddSingleton<ICostEstimator, FixedRateCostEstimator>();
builder.Services.AddSingleton<IPlanBuilder, DefaultPlanBuilder>();
builder.Services.AddSingleton<INeuralStoryboardCache, InMemoryNeuralStoryboardCache>();

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "SceneIntelligenceService");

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

namespace SceneIntelligenceService
{
    /// <summary>
    /// P1.6 — Unique entry-point marker. Used by <c>WebApplicationFactory&lt;T&gt;</c>
    /// in <c>AuthBehaviorTests</c> to disambiguate from other services' global
    /// <c>Program</c> types. Must be a non-static class so it is a valid
    /// generic type argument.
    /// </summary>
    public sealed class TestEntryPointMarker { }
}
