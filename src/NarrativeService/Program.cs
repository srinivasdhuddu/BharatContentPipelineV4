using SharedLibrary.Narrative.Audio;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Conducting;
using SharedLibrary.Narrative.Conversation;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Vm;
using NarrativeService.Hubs;
using NarrativeService.Services.Audience;
using NarrativeService.Services.SelfCorrection;
using SharedLibrary.HttpClients;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
var builder = WebApplication.CreateBuilder(args);

// Listen on 8080 inside the container.
builder.WebHost.ConfigureKestrel(options => options.ListenAnyIP(8080));

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddSignalR();

// BNOS — ADR-0012 chokepoint. NarrativeService IS the Cinematic Conductor.
builder.Services.AddSingleton<INarrativeScheduler>(new TopologicalNarrativeScheduler());
builder.Services.AddSingleton<IPerformanceCompiler>(PerformanceCompiler.Instance);
builder.Services.AddSingleton<IConversationScheduler>(ConversationScheduler.Instance);
builder.Services.AddSingleton<IPhonemeAligner>(PhonemeAligner.Instance);
builder.Services.AddSingleton<ICinematicConductor>(sp => new DefaultCinematicConductor(
    sp.GetRequiredService<INarrativeScheduler>(),
    sp.GetRequiredService<IPerformanceCompiler>(),
    sp.GetRequiredService<IConversationScheduler>(),
    sp.GetRequiredService<IPhonemeAligner>()));

// BNOS Commit 8c — self-correction loop wiring.
//   Mutation strategy chain (Commit 8a) is pure SharedLibrary singleton.
//   Mutation writer talks to IntelligenceService over HTTP (single-writer per ADR-0010).
builder.Services.AddSingleton<INarrativeMutationStrategy>(DefaultMutationStrategy.Instance);
builder.Services.AddHttpClient(ServiceNames.Intelligence, (sp, c) =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    var url = cfg[$"Services:{ServiceNames.Intelligence}:BaseUrl"]
              ?? cfg["IntelligenceService:BaseUrl"]
              ?? "http://intelligenceservice:8080";
    c.BaseAddress = new Uri(url);
});
builder.Services.AddSingleton<INarrativeMutationWriter, HttpNarrativeMutationWriter>();

// BNOS Phase I §H-4 — audience-trace write path. Single-writer per ADR-0010,
// shares the named Intelligence HttpClient registered above.
builder.Services.AddSingleton<IAudienceTraceWriter, HttpAudienceTraceWriter>();

// BNOS Phase I §H-4 follow-up — live publisher composes the deterministic
// audience simulator + reference VM + write path into a one-shot
// "publish traces for this plan+job" service. Wired here so the live render
// path (and its HTTP shim, AudienceTracesController) actually emit traces.
builder.Services.AddSingleton<IAudienceSimulator, DeterministicAudienceSimulator>();
builder.Services.AddSingleton<INarrativeVm>(_ => new NarrativeVm());
builder.Services.AddSingleton<IAudienceTracePublisher, LiveAudienceTracePublisher>();

// BNOS Commit 17 — Pareto-Bounded Multiverse-Lite (closes critic gap G5).
//   Phase I §G5 promotion: default is now Multiverse:Enabled=true. Operators
//   can opt out by explicitly setting the flag to false. Wiring is centralised
//   in SelfCorrectionRegistration so the soak test exercises the exact same path.
builder.Services.AddBharatSelfCorrection(builder.Configuration);

// BNOS Commit 9c — Brain Hub broadcaster (Cinematic IDE Whisper rail / Lens panel).
builder.Services.AddSingleton<IBrainHubBroadcaster, SignalRBrainHubBroadcaster>();

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "NarrativeService");

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.MapHub<BrainHub>("/hubs/brain");
app.Run();

/// <summary>Test entrypoint hook for WebApplicationFactory.</summary>
public partial class Program;
