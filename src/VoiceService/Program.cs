using Microsoft.Extensions.FileProviders;
using SharedLibrary.HttpClients;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Narrative.Audio;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
using SharedLibrary.Voice;
using VoiceService.Services;
using VoiceService.Services.Providers;

var builder = WebApplication.CreateBuilder(args);

// Configure Kestrel to listen on all interfaces at port 8080 (for Docker)
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(8080);
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// Sarvam AI HTTP Client for Indian language TTS
builder.Services.AddHttpClient("SarvamAI", (sp, client) =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    var key = cfg["SARVAM_API_KEY"] 
        ?? cfg["Sarvam:ApiKey"]
        ?? throw new InvalidOperationException("SARVAM_API_KEY is not configured.");

    client.BaseAddress = new Uri("https://api.sarvam.ai");
    client.DefaultRequestHeaders.Add("api-subscription-key", key);
    client.Timeout = TimeSpan.FromMinutes(5);
});

// AI4Bharat Indic-TTS sidecar (A.1 / KAN-15). Base URL config:
//   Services:IndicTts  ->  default http://indicttsservice:8080
builder.Services.AddHttpClient(IndicTtsVoiceProvider.ClientName, (sp, client) =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    var baseUrl = cfg["Services:IndicTts"] ?? "http://indicttsservice:8080";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromMinutes(5);
});

builder.Services.AddScoped<IVoiceService, SarvamVoiceService>();

// A.1 — Voice provider abstraction: register concrete providers as IVoiceProvider.
// Sarvam adapter wraps the existing SarvamVoiceService.
builder.Services.AddScoped<SarvamVoiceService>();
builder.Services.AddScoped<IVoiceProvider, SarvamVoiceProvider>();
builder.Services.AddSingleton<IVoiceProvider, IndicTtsVoiceProvider>();
builder.Services.AddScoped<IVoiceProviderRegistry>(sp =>
    new VoiceProviderRegistry(sp.GetServices<IVoiceProvider>()));
builder.Services.AddScoped<MultiSpeakerSynthesizer>();

// BNOS Layer 8 — phoneme alignment (deterministic stand-in until ASR aligner ships).
builder.Services.AddSingleton<IDeterministicPhonemeGenerator>(DeterministicPhonemeGenerator.Instance);
builder.Services.AddSingleton<IPhonemeAligner>(PhonemeAligner.Instance);

// ── COST.Bridge — producer-side cost meter (sister of ScriptService) ──
// Every successful Sarvam TTS call records a CostEvent and forwards a
// CostMeterRecordedEvent to OrchestratorService → ICostTrackingService rollup.
builder.Services.AddSingleton<IPricingTable, StaticPricingTable>();
builder.Services.AddSingleton<ICostLedger, InMemoryCostLedger>();
builder.Services.AddSingleton<CostMeterHttpForwarder>();
builder.Services.AddSingleton<ICostMeter>(sp => new MeasuringCostMeter(
    sp.GetRequiredService<ICostLedger>(),
    sp.GetRequiredService<IPricingTable>(),
    sp.GetRequiredService<CostMeterHttpForwarder>().ForwardAsync));
builder.Services.AddHttpClient(CostMeterHttpForwarder.ClientName, c =>
    c.BaseAddress = new Uri(
        builder.Configuration["Services:Orchestrator"]
        ?? builder.Configuration["OrchestratorService:BaseUrl"]
        ?? "http://orchestratorservice:8080"));

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "VoiceService");

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

// Set up static file serving for audio files
// Use Voice:OutputPath which matches where audio files are actually saved
var audioPath = app.Configuration["Voice:OutputPath"] ?? "/app/media/audio";
Directory.CreateDirectory(audioPath); // Ensure directory exists
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(audioPath),
    RequestPath = "/api/voice/audio",
    ServeUnknownFileTypes = true,
    DefaultContentType = "audio/wav"
});

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();
