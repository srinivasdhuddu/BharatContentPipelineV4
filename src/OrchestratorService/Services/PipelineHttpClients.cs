using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using OrchestratorService.Services.StageExecutors;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Models;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services;

/// <summary>
/// Typed HTTP client wrappers for calling the downstream microservices.
/// All service-to-service calls go through here.
/// </summary>
public class PipelineHttpClients
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase
    };

    private readonly IHttpClientFactory _http;
    private readonly IConfiguration     _config;
    private readonly ILogger<PipelineHttpClients> _logger;

    public PipelineHttpClients(IHttpClientFactory http, IConfiguration config,
                               ILogger<PipelineHttpClients> logger)
    {
        _http   = http;
        _config = config;
        _logger = logger;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SCRIPT SERVICE
    // ═══════════════════════════════════════════════════════════════════════════

    public async Task<Script> GenerateScriptAsync(CreateJobRequest req, Guid jobId, CancellationToken ct)
    {
        var client = _http.CreateClient("ScriptService");
        var body   = new
        {
            JobId     = jobId,
            req.Topic,
            req.Niche,
            req.ToneStyle,
            req.DurationMinutes,
            Language  = req.PrimaryLanguage
        };
        var resp = await PostJsonAsync<ApiResponse<Script>>(client, "/api/script/generate", body, ct);
        return resp?.Data ?? throw new InvalidOperationException("Script generation returned no data.");
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // TRANSLATION SERVICE - LOCALIZATION (not just translation)
    // ═══════════════════════════════════════════════════════════════════════════

    public async Task<List<LanguageVariant>> TranslateAllAsync(Script script, CancellationToken ct)
    {
        var client = _http.CreateClient("TranslationService");
        var resp   = await PostJsonAsync<ApiResponse<List<LanguageVariant>>>(
            client, "/api/translation/translate-all", script, ct);
        return resp?.Data ?? throw new InvalidOperationException("Translation returned no data.");
    }

    /// <summary>
    /// Translate/localize content for a specific language.
    /// This performs LOCALIZATION - adjusts tone, cultural context, narration style.
    /// </summary>
    public async Task<LocalizationResult> TranslateContentAsync(
        ScriptVersionEntity scriptVersion,
        Language targetLanguage,
        string? customPrompt,
        CancellationToken ct)
    {
        var client = _http.CreateClient("TranslationService");
        var body = new
        {
            scriptVersion.Title,
            scriptVersion.Description,
            scriptVersion.NarrationText,
            scriptVersion.Tags,
            scriptVersion.ThumbnailText,
            scriptVersion.ScenesJson,
            TargetLanguage = targetLanguage.ToString(),
            TargetLanguageCode = SharedLibrary.Constants.LanguageConstants.GetCode(targetLanguage),
            CustomPrompt = customPrompt,
            LocalizationMode = true // Adjust tone/cultural context, not just translate
        };
        
        var resp = await PostJsonAsync<ApiResponse<LocalizationResult>>(
            client, "/api/translation/localize", body, ct);
        return resp?.Data ?? throw new InvalidOperationException("Localization returned no data.");
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // VOICE SERVICE
    // ═══════════════════════════════════════════════════════════════════════════

    public async Task<string> SynthesiseVoiceAsync(LanguageVariant variant, CancellationToken ct)
    {
        var client = _http.CreateClient("VoiceService");
        var resp   = await PostJsonAsync<ApiResponse<string>>(
            client, "/api/voice/synthesise", variant, ct);
        return resp?.Data ?? throw new InvalidOperationException("Voice synthesis returned no data.");
    }

    /// <summary>
    /// Generate voice with configurable settings (emotion, speed, tone).
    /// </summary>
    public async Task<VoiceGenerationResult> GenerateVoiceAsync(
        Guid languageJobId,
        string narrationText,
        Language language,
        VoiceSettings settings,
        CancellationToken ct)
    {
        var client = _http.CreateClient("VoiceService");
        var body = new
        {
            LanguageJobId = languageJobId,
            NarrationText = narrationText,
            Language = language.ToString(),
            LanguageCode = SharedLibrary.Constants.LanguageConstants.GetCode(language),
            settings.VoiceId,
            settings.Emotion,
            settings.Speed,
            settings.Tone
        };
        
        var resp = await PostJsonAsync<ApiResponse<VoiceGenerationResult>>(
            client, "/api/voice/generate", body, ct);
        return resp?.Data ?? throw new InvalidOperationException("Voice generation returned no data.");
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // VIDEO SERVICE — REMOVED (X3.0)
    // ═══════════════════════════════════════════════════════════════════════════
    // The standalone VideoService was deleted at CL.1. All 2D rendering now flows
    // through CinematicRenderService's ffmpeg pipeline (see VideoStageExecutor +
    // CinematicRenderIRBuilder). These method signatures are retained only to
    // keep the deprecated ContentPipelineOrchestrator compiling; they throw
    // NotSupportedException so any accidental call is loud, not silent.

    [Obsolete("VideoService was removed at CL.1. Use CinematicRenderService via VideoStageExecutor.", error: false)]
    public Task<string> GenerateVideoAsync(LanguageVariant variant, string audioPath,
        CancellationToken ct)
        => throw new NotSupportedException(
            "VideoService was removed (CL.1). The legacy ContentPipelineOrchestrator fast-path " +
            "is deprecated — use the stage-executor pipeline (VideoStageExecutor) which routes " +
            "through CinematicRenderService.");

    /// <summary>
    /// DEPRECATED — kept only for source-compat with the legacy fast-path.
    /// All real callers now go through <c>VideoStageExecutor.TryCinematicDispatchAsync</c>.
    /// </summary>
    [Obsolete("VideoService was removed at CL.1. Use CinematicRenderService via VideoStageExecutor.", error: false)]
    public Task<VideoGenerationResult> GenerateVideoAsync(
        Guid languageJobId,
        string audioFilePath,
        string? audioUrl,
        string? scenesJson,
        string? title,
        string? narrationText,
        Language language,
        List<int>? scenesToRegenerate,
        CancellationToken ct)
        => throw new NotSupportedException(
            "VideoService was removed (CL.1). 2D renders now go through CinematicRenderService " +
            "via VideoStageExecutor → TryCinematicDispatchAsync. This call site should not exist.");

    // ═══════════════════════════════════════════════════════════════════════════
    // ASSET FACTORY SERVICE — scene image generation (used by cinematic render path)
    // CL.3: moved from MediaService to AssetFactoryService. Routes are now under
    //       /api/assets/* (was /api/media/*).
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Generate scene images for a language variant via AssetFactoryService's GPT-Image pipeline.
    /// Each image is persisted to the shared <c>/app/media</c> volume and its <c>LocalFilePath</c>
    /// is readable by CinematicRenderService when building the RenderIR.
    /// </summary>
    /// <param name="scenes">Scenes derived from narration sections (duration, visual description).</param>
    /// <param name="visualArtStyle">Art-style hint (e.g. "Traditional Indian painting").</param>
    /// <param name="niche">Content niche — drives background/setting prompts.</param>
    /// <param name="scriptId">Script version id (used for dedup + filename keying).</param>
    /// <param name="languageCode">ISO-style language code; maps to variant number internally.</param>
    public async Task<List<SceneImageResult>> GenerateSceneImagesAsync(
        List<SceneDescription> scenes,
        string visualArtStyle,
        ContentNiche niche,
        Guid scriptId,
        string languageCode,
        CancellationToken ct)
    {
        var client = _http.CreateClient("AssetFactoryService");
        var body = new
        {
            Scenes = scenes,
            CharacterRefs = new Dictionary<string, object>(), // cinematic-lite: no character refs yet
            VisualArtStyle = visualArtStyle,
            Niche = niche,
            ScriptId = scriptId,
            LanguageCode = languageCode
        };
        var resp = await PostJsonAsync<List<SceneImageResult>>(
            client, "/api/assets/generate-scenes-for-channel", body, ct);
        return resp ?? throw new InvalidOperationException("Scene image generation returned no data.");
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // CINEMATIC RENDER SERVICE (V3.1 — Parallax2_5D / Cinematic Full)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Submit a cinematic render request for jobs with RenderMode != Slideshow.
    /// The CinematicRenderService accepts a <c>RenderIR</c> payload and returns
    /// a render job id (<c>RenderResponseDto</c>). Polling for completion is
    /// handled by the caller via <see cref="GetCinematicRenderStatusAsync"/>.
    /// </summary>
    /// <param name="jobId">Top-level pipeline job id (not the language job id).</param>
    /// <param name="renderIr">Pre-built RenderIR (scenes, audio, style, motion plan).</param>
    /// <param name="assetIds">Optional asset ids (characters, BGM, overlays) to bind.</param>
    public async Task<CinematicRenderResponse> SubmitCinematicRenderAsync(
        Guid jobId,
        object renderIr,
        IReadOnlyList<Guid>? assetIds,
        CancellationToken ct)
    {
        var client = _http.CreateClient("CinematicRenderService");
        var body = new { JobId = jobId, Ir = renderIr, AssetIds = assetIds };
        var resp = await PostJsonAsync<CinematicRenderResponse>(
            client, "/api/render/render", body, ct)
            ?? throw new InvalidOperationException("Cinematic render returned no data.");
        return resp;
    }

    /// <summary>Poll cinematic render status by render id.</summary>
    public async Task<CinematicRenderJobStatus?> GetCinematicRenderStatusAsync(
        Guid renderId,
        CancellationToken ct)
    {
        var client = _http.CreateClient("CinematicRenderService");
        try
        {
            var resp = await client.GetAsync($"/api/render/status/{renderId}", ct);
            if (!resp.IsSuccessStatusCode) return null;
            var json = await resp.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<CinematicRenderJobStatus>(json, JsonOpts);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Cinematic render status poll failed. RenderId={RenderId}", renderId);
            return null;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // YOUTUBE SERVICE
    // ═══════════════════════════════════════════════════════════════════════════

    public async Task<string> UploadToYouTubeAsync(LanguageVariant variant, CancellationToken ct)
    {
        var client = _http.CreateClient("YouTubeService");
        var resp   = await PostJsonAsync<ApiResponse<string>>(
            client, "/api/youtube/upload", variant, ct);
        return resp?.Data ?? throw new InvalidOperationException("YouTube upload returned no data.");
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // BGM SERVICE — Bug #9 fix: select a background music track from the local
    // library mounted into both bgmservice and cinematicrenderservice. Returns
    // the absolute container-path of the chosen mp3, or null if the library is
    // empty / unreachable. Caller treats null as "render without BGM".
    // ═══════════════════════════════════════════════════════════════════════════

    public async Task<string?> SelectBgmTrackAsync(
        string? niche,
        string? mood,
        double? durationSec,
        CancellationToken ct)
    {
        var client = _http.CreateClient("BgmService");
        try
        {
            var qs = new List<string>();
            if (!string.IsNullOrWhiteSpace(niche))    qs.Add($"niche={Uri.EscapeDataString(niche)}");
            if (!string.IsNullOrWhiteSpace(mood))     qs.Add($"mood={Uri.EscapeDataString(mood)}");
            if (durationSec is > 0)                   qs.Add($"durationSec={durationSec.Value:F2}");
            var path = "/api/bgmselect/track" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "");

            var resp = await client.GetAsync(path, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("BGM select returned {Status}; rendering without music.", (int)resp.StatusCode);
                return null;
            }
            var json = await resp.Content.ReadAsStringAsync(ct);
            var dto  = JsonSerializer.Deserialize<BgmSelectDto>(json, JsonOpts);
            return string.IsNullOrWhiteSpace(dto?.TrackPath) ? null : dto.TrackPath;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "BGM select call failed; rendering without music.");
            return null;
        }
    }

    /// <summary>
    /// Upload video to YouTube with full metadata.
    /// </summary>
    public async Task<YouTubeUploadResult> UploadToYouTubeAsync(
        Guid languageJobId,
        string videoFilePath,
        string title,
        string description,
        List<string> tags,
        Language language,
        CancellationToken ct)
    {
        var client = _http.CreateClient("YouTubeService");
        var body = new
        {
            LanguageJobId = languageJobId,
            VideoFilePath = videoFilePath,
            Title = title,
            Description = description,
            Tags = tags,
            Language = language.ToString(),
            LanguageCode = SharedLibrary.Constants.LanguageConstants.GetCode(language),
            PrivacyStatus = "private", // Start as private, can be made public after review
            CategoryId = "22" // People & Blogs (can be configured)
        };
        
        var resp = await PostJsonAsync<ApiResponse<YouTubeUploadResult>>(
            client, "/api/youtube/upload-full", body, ct);
        return resp?.Data ?? throw new InvalidOperationException("YouTube upload returned no data.");
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // HELPER METHODS
    // ═══════════════════════════════════════════════════════════════════════════

    private async Task<T?> PostJsonAsync<T>(HttpClient client, string path, object body, CancellationToken ct)
    {
        var json    = JsonSerializer.Serialize(body, JsonOpts);
        var content = new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
        
        HttpResponseMessage resp;
        try
        {
            resp = await client.PostAsync(path, content, ct);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP request failed for {Path}", path);
            throw;
        }

        var raw = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogError("Service call failed {Path}: {Status} — {Body}", path, (int)resp.StatusCode, raw);
            
            // Create proper HttpRequestException with status code
            throw new HttpRequestException(
                $"Service {path} returned {(int)resp.StatusCode}: {raw}", 
                null, 
                resp.StatusCode);
        }

        return JsonSerializer.Deserialize<T>(raw, JsonOpts);
    }
}

// ═══════════════════════════════════════════════════════════════════════════════
// CINEMATIC RENDER SERVICE — DTO mirrors
// (Kept here to avoid a SharedLibrary ↔ CinematicRenderService dependency cycle.)
// Shape MUST match CinematicRenderService.Controllers.RenderController records.
// ═══════════════════════════════════════════════════════════════════════════════

/// <summary>Mirror of <c>RenderResponseDto</c> from CinematicRenderService.</summary>
public sealed class CinematicRenderResponse
{
    public Guid RenderId { get; set; }
    public string Status { get; set; } = "Queued";
    public string? OutputPath { get; set; }
}

/// <summary>Mirror of <c>RenderJob</c> from CinematicRenderService.</summary>
/// <remarks>
/// CinematicRenderService serializes <c>RenderStatus</c> as a numeric enum
/// (Queued=0, Running=1, Succeeded=2, Failed=3) and uses property name
/// <c>id</c> for the render id. We accept both shapes.
/// </remarks>
public sealed class CinematicRenderJobStatus
{
    [System.Text.Json.Serialization.JsonPropertyName("id")]
    public Guid RenderId { get; set; }
    public int Status { get; set; }
    public string? OutputPath { get; set; }
    public string? Error { get; set; }
    public double? ProgressPercent { get; set; }

    public bool IsSucceeded => Status == 2;
    public bool IsFailed    => Status == 3;
    public string StatusName => Status switch
    {
        0 => "Queued",
        1 => "Running",
        2 => "Succeeded",
        3 => "Failed",
        _ => $"Unknown({Status})"
    };
}

/// <summary>
/// Shape returned by <c>BgmService GET /api/bgmselect/track</c>.
/// Property names mirror the <c>BgmSelectResponse</c> record on the server side.
/// </summary>
internal sealed class BgmSelectDto
{
    public string? TrackPath { get; set; }
    public string? FileName { get; set; }
    public int PoolSize { get; set; }
    public string? LibraryPath { get; set; }
}
