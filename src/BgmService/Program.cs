using BgmService.Services;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
var builder = WebApplication.CreateBuilder(args);

// Kestrel bindings:
//  • In-container (Docker)  →  respect the ASPNETCORE_URLS / HTTP_PORTS env vars (http://+:8080)
//    so that other services in the compose network can reach http://mediaservice:8080.
//  • Local development       →  default to localhost:5293 to preserve prior behavior.
if (builder.Environment.IsDevelopment() &&
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) &&
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("HTTP_PORTS")))
{
    builder.WebHost.ConfigureKestrel(options =>
    {
        options.ListenLocalhost(5293);
    });
}

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// Image generation (GPT-Image character + scene) is owned by AssetFactoryService — see CL.3.
// MediaService no longer registers ICharacterImageService / IImageGenerationService.
// Callers must use AssetFactoryService at /api/assets/* per §2.6 Microservice Independence Rule.

// TTS (Sarvam Bulbul) is owned by VoiceService — see CL.2.
// MediaService no longer registers an ISarvamTTSService. Callers must use
// VoiceService at /api/voice/* per §2.6 Microservice Independence Rule.

// Register Pixabay Music service for fetching background music
builder.Services.AddHttpClient<IBackgroundMusicService>()
    .AddTypedClient<IBackgroundMusicService>((httpClient, sp) =>
    {
        var config = sp.GetRequiredService<IConfiguration>();
        var pixabayApiKey = config["Pixabay:ApiKey"] ?? Environment.GetEnvironmentVariable("PIXABAY_API_KEY")
            ?? throw new InvalidOperationException("Pixabay:ApiKey configuration or PIXABAY_API_KEY environment variable is required");
        var bgmLibraryPath = config["MediaStorage:BgmLibraryPath"] ?? @"C:\BharatPipeline\media\bgm\library";
        return new PixabayMusicService(httpClient, pixabayApiKey, bgmLibraryPath);
    });

// Register FFmpeg audio mixing service for combining narration with background music
// CL.4: AudioMixController + FFmpegAudioMixingService deleted (zero live consumers —
// ContentService.PipelineOrchestrator.MixAudioAsync is a TODO stub that never HTTP-called us).
// When VideoLabService stands up (VL.0), it will own audio mixing against the RenderIR contract.

// Register Thumbnail service for generating unique thumbnails per channel
// CL.5: moved to AssetFactoryService (thumbnails are image assets — see CL.3 spirit).

// Register Video Orchestration service configuration
// CL.5: VideoController + VideoOrchestrationService deleted (CL.1 ghosts — they HTTP-called
// the deleted videoservice). When VideoLabService stands up (VL.0), it will own per-channel video orchestration.

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "BgmService");

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();
