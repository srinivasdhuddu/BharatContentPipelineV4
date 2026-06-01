using AssetFactoryService.Services;
using AssetFactoryService.Services.ComfyUI;
using AssetFactoryService.Services.Generators;
using SharedLibrary.HttpClients;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
using SharedLibrary.Interfaces;
using SharedLibrary.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddHttpClient();

// ─── V3.1 AssetFactoryService ────────────────────────────────────────────────
// Pipeline: Prompt → Generate → Validate → Normalize → StyleMatch → NativityGuard → Tag → Store
//
// All collaborators are singletons so state (mesh store, asset registry, bandit
// feedback sink) is shared across requests. Real model integrations land in later
// slices behind the same interfaces.

// Generators (one per kind) registered individually, then fronted by a resolver.
// RCOS-INFRA-3 (KAN-347): legacy Stub* generators replaced by Cinema-OS-aligned
// providers. NO stock-library paths exist — real Cinema OS produces story-driven
// generated cinema, not stitched stock clips.
//   - Image / Sprite → ComfyUI workflow (generic text2img wiring is its own epic
//     — declared honestly via reason "generic_text2img_not_wired").
//   - Video / Clip   → IBlenderJobService (L8/L8.5 Geometry Nodes + EEVEE Next).
//     Default NotWiredBlenderJobService → honest-failure receipt until BL.x lands.
//   - Voice          → ICinemaVoiceProvider (Cinema OS contract over Sarvam Bulbul).
//     Default NotWiredCinemaVoiceProvider → honest-failure receipt until the
//     AssetFactoryService → VoiceService bridge lands as its own epic.
//   - Music / SFX    → honest-failure reason "cinema_score_not_wired" (the
//     emotion-driven cinematic scoring is its own epic; stock libraries are
//     explicitly REJECTED by the Cinema OS charter).
builder.Services.AddSingleton<IAssetGenerator, ImageAssetGenerator>();
builder.Services.AddSingleton<IAssetGenerator, SpriteAssetGenerator>();
builder.Services.AddSingleton<IAssetGenerator, VideoAssetGenerator>();
builder.Services.AddSingleton<IAssetGenerator, AudioAssetGenerator>();
builder.Services.AddSingleton<IAssetGeneratorResolver, AssetGeneratorResolver>();

// Cinema OS provider defaults (honest "not wired" until their real epics land).
builder.Services.AddSingleton<SharedLibrary.RenderEngines.Blender.IBlenderJobService,
                              SharedLibrary.RenderEngines.Blender.NotWiredBlenderJobService>();
builder.Services.AddSingleton<SharedLibrary.Cinematic.ICinemaVoiceProvider,
                              SharedLibrary.Cinematic.NotWiredCinemaVoiceProvider>();

// RCOS-INFRA-3: L1 IReceiptBus so the asset pipeline can persist signed
// cinema.asset.provider.unavailable.v1 receipts when a provider is missing.
// Root dir is configurable via Receipts:RootDir; defaults to a container path.
{
    string? configured = builder.Configuration["Receipts:RootDir"];
    string rootDir = !string.IsNullOrWhiteSpace(configured)
        ? configured
        : System.IO.Path.Combine(builder.Environment.ContentRootPath, "infra", "receipts");
    builder.Services.AddSingleton<SharedLibrary.Receipts.IReceiptBus>(
        new SharedLibrary.Receipts.FileReceiptBus(rootDir));
}

// Pipeline collaborators
builder.Services.AddSingleton<INativityGuard, HeuristicNativityGuard>();
builder.Services.AddSingleton<IStyleMatchClient, HttpStyleMatchClient>();
builder.Services.AddSingleton<IAssetMeshStore, InMemoryAssetMeshStore>();
builder.Services.AddSingleton<IAssetRanker, FixedWeightsRanker>();
builder.Services.AddSingleton<LinUCBBandit>(_ => new LinUCBBandit(alpha: 0.25));
builder.Services.AddSingleton<ILinUCBBandit>(sp => sp.GetRequiredService<LinUCBBandit>());
builder.Services.AddSingleton<IBanditFeedbackSink>(sp => sp.GetRequiredService<LinUCBBandit>());
builder.Services.AddSingleton<IAssetRegistry, InMemoryAssetRegistry>();
builder.Services.AddSingleton<IAssetFactory, AssetFactory>();

// ── P1.5 (cinema.prelaunch.keys) — IKeyProvider DI registration ─────────────
// Replaces direct ReceiptKeys.{D,E,N,Fixture} references in prod code.
// Development -> CharterTripleKeyProvider; Non-Development -> EnvKeyProvider
// (throws on missing RECEIPT_KEYS__D/E/N).
builder.Services.AddBharatReceiptKeys(builder.Environment);

// ── P-CLEAN S5 (cinema.roster.di) — universal product seam defaults ─────────
// 5 protocol-seam interfaces (ICharacterRoster, IStoryRegistry,
// IShotGraphEngine, IFormatBudget, ILeadCharacterRouter) registered with
// honest Null* defaults. POC adapters that ship hard-coded character /
// story / tier data plug in by registering AFTER this line (last-write-wins).
SharedLibrary.Intelligence.Roster.V1.RosterServiceCollectionExtensions
    .AddBharatRosterSeams(builder.Services);

// ─── Image-gen surface (CL.3) ────────────────────────────────────────────────
// Character + scene image generation. A.3 / KAN-10 introduces the local
// ComfyUI path (SDXL + InstantID + IPAdapter-FaceID + LoRA) as the cinematic
// default. Provider selected via `CharacterImage:Provider` configuration:
//   "comfyui"    -> ComfyUiCharacterImageService  (cost: 0)
//   "gpt-image"  -> GPTImageCharacterService      (cloud, paid; legacy)
// Default is "comfyui" so cinematic jobs stop hitting Azure unless explicitly
// opted in. The setting is read at startup.
builder.Services.Configure<ComfyUiOptions>(builder.Configuration.GetSection("ComfyUI"));
builder.Services.AddHttpClient(ComfyUiClient.ClientName, (sp, c) =>
{
    var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ComfyUiOptions>>().Value;
    c.BaseAddress = new Uri(opts.BaseUrl);
    c.Timeout = TimeSpan.FromMinutes(15);
});
builder.Services.AddSingleton<IComfyUiClient, ComfyUiClient>();

var characterImageProvider = (builder.Configuration["CharacterImage:Provider"] ?? "comfyui").ToLowerInvariant();
if (characterImageProvider == "gpt-image")
{
    builder.Services.AddHttpClient<ICharacterImageService>()
        .AddTypedClient<ICharacterImageService>((httpClient, sp) =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            var (apiKey, endpoint, deployment, apiVersion) = ResolveAzureOpenAIImageConfig(config);
            var mediaBasePath = config["MediaStorage:BasePath"] ?? "/app/media";
            var meter = sp.GetService<ICostMeter>();
            return new GPTImageCharacterService(httpClient, apiKey, endpoint, deployment, apiVersion, mediaBasePath, meter);
        });
}
else
{
    builder.Services.AddSingleton<ICharacterImageService, ComfyUiCharacterImageService>();
    // Also register concretely so CharacterFactoryController can downcast for
    // explicit seed/lora control.
    builder.Services.AddSingleton<ComfyUiCharacterImageService>(sp =>
        (ComfyUiCharacterImageService)sp.GetRequiredService<ICharacterImageService>());
}

// ─── A.6 / KAN-6 — Environment matte painting (ComfyUI landscape) ────────────
builder.Services.Configure<AssetFactoryService.Services.Environments.EnvironmentMatteOptions>(
    builder.Configuration.GetSection("EnvironmentMatte"));
builder.Services.AddSingleton<
    AssetFactoryService.Services.Environments.IEnvironmentMatteService,
    AssetFactoryService.Services.Environments.ComfyUiEnvironmentMatteService>();

// P-CLEAN S6 (2026-05-30): the legacy FirstMovieReferenceFaces data class +
// FirstMovieReferenceFacesOptions moved to DustForTheCinemaOS/CharacterBranches/
// (hard-coded three-character POC roster). Universal replacement is the
// ICharacterRoster seam registered via AddBharatRosterSeams above.

builder.Services.AddHttpClient<IImageGenerationService>()
    .AddTypedClient<IImageGenerationService>((httpClient, sp) =>
    {
        var config = sp.GetRequiredService<IConfiguration>();
        var (apiKey, endpoint, deployment, apiVersion) = ResolveAzureOpenAIImageConfig(config);
        var mediaBasePath = config["MediaStorage:BasePath"] ?? "/app/media";
        var meter = sp.GetService<ICostMeter>();
        return new GPTImageSceneService(httpClient, apiKey, endpoint, deployment, apiVersion, mediaBasePath, meter);
    });

// CL.5: Thumbnail generation moved here from MediaService — thumbnails are image assets.
builder.Services.AddSingleton<IThumbnailService>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var logger = sp.GetRequiredService<ILogger<ThumbnailService>>();
    var mediaBasePath = config["MediaStorage:BasePath"];
    return new ThumbnailService(logger, mediaBasePath);
});

// ─── COST.Bridge.Phase3 — producer-side cost meter wiring (gpt-image-1 calls) ──
// Pattern locked by tests/IntegrationTests/CostBridgeWiringLintTests.cs. Singletons
// so the in-mem ledger + named HttpClient handler pool are shared across requests.
// Phase 3 books image generation as Video/Images (1 unit per image, English bookkeeping).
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

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "AssetFactoryService");

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();

// ─── Helper: resolve Azure OpenAI Image-API config from IConfiguration / env. ──
// Image models often live on a separate Azure resource in a different region
// (e.g. gpt-image-1.5 in East US 2 vs the chat resource in another region), so
// we prefer image-specific overrides and fall back to the shared chat values.
static (string apiKey, string endpoint, string deployment, string apiVersion)
    ResolveAzureOpenAIImageConfig(IConfiguration config)
{
    var imageApiKey     = config["AzureOpenAI:ImageApiKey"]
                          ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_IMAGE_API_KEY");
    var imageEndpoint   = config["AzureOpenAI:ImageEndpoint"]
                          ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_IMAGE_ENDPOINT");
    var imageDeployment = config["AzureOpenAI:ImageDeployment"]
                          ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_IMAGE_DEPLOYMENT");
    var imageApiVersion = config["AzureOpenAI:ImageApiVersion"]
                          ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_IMAGE_API_VERSION");

    var apiKey = (!string.IsNullOrWhiteSpace(imageApiKey) ? imageApiKey : null)
                 ?? config["AzureOpenAI:ApiKey"]
                 ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY")
                 ?? throw new InvalidOperationException("AzureOpenAI:ApiKey / AZURE_OPENAI_API_KEY is required");

    var endpoint = ((!string.IsNullOrWhiteSpace(imageEndpoint) ? imageEndpoint : null)
                    ?? config["AzureOpenAI:Endpoint"]
                    ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")
                    ?? throw new InvalidOperationException("AzureOpenAI:Endpoint / AZURE_OPENAI_ENDPOINT is required"))
                   .TrimEnd('/');

    var deployment = (!string.IsNullOrWhiteSpace(imageDeployment) ? imageDeployment : null)
                     ?? config["AzureOpenAI:Deployment"]
                     ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT")
                     ?? throw new InvalidOperationException("AzureOpenAI:ImageDeployment / AZURE_OPENAI_IMAGE_DEPLOYMENT is required");

    var apiVersion = (!string.IsNullOrWhiteSpace(imageApiVersion) ? imageApiVersion : null)
                     ?? config["AzureOpenAI:ApiVersion"]
                     ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_API_VERSION")
                     ?? "2024-02-01";

    return (apiKey, endpoint, deployment, apiVersion);
}

/// <summary>Test hook so WebApplicationFactory can pick up Program.</summary>
public partial class Program { }
