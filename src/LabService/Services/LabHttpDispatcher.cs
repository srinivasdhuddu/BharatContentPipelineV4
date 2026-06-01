using System.Text.Json;
using LabService.Models;

namespace LabService.Services;

/// <summary>
/// Thin HTTP wrapper LabService uses to delegate heavy work back to the
/// specialist microservices (AssetFactoryService for image generation,
/// CinematicRenderService for re-rendering a single scene or whole variant).
/// </summary>
public interface ILabHttpDispatcher
{
    Task<string?> RegenerateSceneImageAsync(Guid jobId, string language, int sceneNumber,
        string visualDescription, string visualArtStyle, CancellationToken ct);

    Task<Guid?> SubmitReRenderAsync(Guid jobId, object renderIr, CancellationToken ct);

    /// <summary>
    /// Generate a one-off asset (scene image OR character portrait) from a free-text prompt.
    /// Delegates to AssetFactoryService and returns the resulting local file path under /app/media.
    /// </summary>
    Task<string?> GenerateStandaloneAssetAsync(string kind, string prompt, string? artStyle,
        int niche, CancellationToken ct);

    /// <summary>Variant returning both the file path and a user-friendly error message.</summary>
    Task<(string? LocalFilePath, string? Error)> GenerateStandaloneAssetDetailedAsync(
        string kind, string prompt, string? artStyle, int niche, CancellationToken ct);
}

public class LabHttpDispatcher : ILabHttpDispatcher
{
    private readonly IHttpClientFactory _http;
    private readonly ILogger<LabHttpDispatcher> _logger;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public LabHttpDispatcher(IHttpClientFactory http, ILogger<LabHttpDispatcher> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<string?> RegenerateSceneImageAsync(
        Guid jobId, string language, int sceneNumber,
        string visualDescription, string visualArtStyle, CancellationToken ct)
    {
        var client = _http.CreateClient("AssetFactoryService");
        // Use the existing generate-scenes endpoint with a single scene payload.
        var body = new
        {
            Scenes = new[]
            {
                new
                {
                    SceneNumber       = sceneNumber,
                    NarrationSegment  = visualDescription,
                    VisualDescription = visualDescription,
                    DurationSeconds   = 6,
                    CameraAngle       = "cinematic wide with subtle push-in",
                    LightingMood      = "warm golden-hour, soft volumetric light",
                    Mood              = "Contemplative"
                }
            },
            CharacterRefs  = new Dictionary<string, object>(),
            VisualArtStyle = visualArtStyle,
            Niche          = 0,
            ScriptId       = jobId,
            LanguageCode   = language.ToLowerInvariant()
        };
        try
        {
            using var resp = await client.PostAsJsonAsync("/api/assets/generate-scenes-for-channel", body, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("Regenerate scene image failed. Status={Status}", resp.StatusCode);
                return null;
            }
            var raw = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(raw);
            var first = doc.RootElement.EnumerateArray().FirstOrDefault();
            if (first.ValueKind != JsonValueKind.Object) return null;
            var local = first.TryGetProperty("localFilePath", out var lfp) ? lfp.GetString() : null;
            return local;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RegenerateSceneImage threw.");
            return null;
        }
    }

    public async Task<Guid?> SubmitReRenderAsync(Guid jobId, object renderIr, CancellationToken ct)
    {
        var client = _http.CreateClient("CinematicRenderService");
        var body = new { JobId = jobId, Ir = renderIr, AssetIds = (object?)null };
        try
        {
            using var resp = await client.PostAsJsonAsync("/api/render/render", body, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("ReRender submit failed. Status={Status}", resp.StatusCode);
                return null;
            }
            var raw = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("renderId", out var rid) && rid.ValueKind == JsonValueKind.String)
                return Guid.TryParse(rid.GetString(), out var g) ? g : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SubmitReRender threw.");
        }
        return null;
    }

    public async Task<string?> GenerateStandaloneAssetAsync(
        string kind, string prompt, string? artStyle, int niche, CancellationToken ct)
    {
        var (path, _) = await GenerateStandaloneAssetDetailedAsync(kind, prompt, artStyle, niche, ct);
        return path;
    }

    public async Task<(string? LocalFilePath, string? Error)> GenerateStandaloneAssetDetailedAsync(
        string kind, string prompt, string? artStyle, int niche, CancellationToken ct)
    {
        var client = _http.CreateClient("AssetFactoryService");
        client.Timeout = TimeSpan.FromMinutes(3);
        var scriptId = Guid.NewGuid();
        var style = string.IsNullOrWhiteSpace(artStyle)
            ? "Cinematic photorealistic 2.5D, warm golden-hour lighting, rich saturated colors, film grain"
            : artStyle;

        try
        {
            if (string.Equals(kind, "CharacterImage", StringComparison.OrdinalIgnoreCase))
            {
                var body = new
                {
                    Character = new
                    {
                        CharacterId = scriptId.ToString("N").Substring(0, 8),
                        Name        = "Lab Character",
                        Description = prompt,
                        Age         = "adult",
                        Gender      = "neutral"
                    },
                    VisualArtStyle = style,
                    Niche          = niche,
                    ScriptId       = scriptId
                };
                using var resp = await client.PostAsJsonAsync("/api/assets/generate-character", body, ct);
                var raw = await resp.Content.ReadAsStringAsync(ct);
                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("GenerateStandalone character failed. Status={Status} Body={Body}",
                        resp.StatusCode, raw);
                    return (null, ExtractFriendlyError(raw, resp.StatusCode));
                }
                using var doc = JsonDocument.Parse(raw);
                var path = doc.RootElement.TryGetProperty("localFilePath", out var lfp) ? lfp.GetString() : null;
                return (path, path is null ? "AssetFactoryService response did not include a file path." : null);
            }
            else
            {
                var body = new
                {
                    Scenes = new[]
                    {
                        new
                        {
                            SceneNumber       = 1,
                            NarrationSegment  = prompt,
                            VisualDescription = prompt,
                            DurationSeconds   = 6,
                            CameraAngle       = "cinematic wide with subtle push-in",
                            LightingMood      = "warm golden-hour, soft volumetric light",
                            Mood              = "Contemplative",
                            SceneSetting      = string.Empty,
                            CharactersInScene = Array.Empty<string>()
                        }
                    },
                    CharacterRefs  = new Dictionary<string, object>(),
                    VisualArtStyle = style,
                    Niche          = niche,
                    ScriptId       = scriptId,
                    LanguageCode   = "english"
                };
                using var resp = await client.PostAsJsonAsync("/api/assets/generate-scenes-for-channel", body, ct);
                var raw = await resp.Content.ReadAsStringAsync(ct);
                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("GenerateStandalone scene failed. Status={Status} Body={Body}",
                        resp.StatusCode, raw);
                    return (null, ExtractFriendlyError(raw, resp.StatusCode));
                }
                using var doc = JsonDocument.Parse(raw);
                var first = doc.RootElement.EnumerateArray().FirstOrDefault();
                if (first.ValueKind != JsonValueKind.Object)
                    return (null, "AssetFactoryService returned an empty scene list.");
                var path = first.TryGetProperty("localFilePath", out var lfp) ? lfp.GetString() : null;
                return (path, path is null ? "AssetFactoryService response did not include a file path." : null);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GenerateStandaloneAsset threw.");
            return (null, ex.Message);
        }
    }

    private static string ExtractFriendlyError(string body, System.Net.HttpStatusCode status)
    {
        if (!string.IsNullOrEmpty(body))
        {
            if (body.Contains("billing_hard_limit_reached", StringComparison.OrdinalIgnoreCase))
                return "OpenAI billing hard limit reached — top up the API account to generate new assets.";
            if (body.Contains("insufficient_quota", StringComparison.OrdinalIgnoreCase))
                return "OpenAI quota exhausted — top up the API account to generate new assets.";
            if (body.Contains("invalid_api_key", StringComparison.OrdinalIgnoreCase))
                return "OpenAI API key is invalid — check AssetFactoryService configuration.";
            if (body.Contains("rate_limit", StringComparison.OrdinalIgnoreCase))
                return "OpenAI rate limit hit — wait a moment and try again.";
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            // Try common keys: "detail", "message", "title", "error.message".
            foreach (var key in new[] { "detail", "message", "title" })
            {
                if (doc.RootElement.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.String)
                {
                    var val = el.GetString();
                    if (!string.IsNullOrWhiteSpace(val)) return val!;
                }
            }
            if (doc.RootElement.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.Object
                && err.TryGetProperty("message", out var em) && em.ValueKind == JsonValueKind.String)
                return em.GetString() ?? $"AssetFactoryService returned {(int)status}.";
        }
        catch { /* body wasn't JSON */ }

        return $"AssetFactoryService returned {(int)status}. See labservice/assetfactoryservice logs for details.";
    }
}
