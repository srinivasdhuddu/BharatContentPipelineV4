using TimelineService.Services;
using SharedLibrary.RenderIR;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// V3.1 TimelineService — stateless compiler from WorldState → TimelineLayer + RenderIR.
// All services are deterministic singletons; a full recompile is cheap enough that
// partial recompiles (TimelineEdited event path) are handled by re-running the
// compiler on the mutated WorldState in later slices.
builder.Services.AddSingleton<ILaneAssigner, DefaultLaneAssigner>();
builder.Services.AddSingleton<ICameraPolicy, EmotionDrivenCameraPolicy>();
builder.Services.AddSingleton<IBeatSync, DefaultBeatSync>();
builder.Services.AddSingleton<IVisemeMapper, DefaultVisemeMapper>();
builder.Services.AddSingleton<ITrackCompiler, DefaultTrackCompiler>();
builder.Services.AddSingleton<IRenderIRCompiler, DefaultRenderIRCompiler>();
builder.Services.AddSingleton<IDirectorAgent, RuleBasedDirectorAgent>();
builder.Services.AddSingleton<ITimelineService, DefaultTimelineService>();

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "TimelineService");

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
