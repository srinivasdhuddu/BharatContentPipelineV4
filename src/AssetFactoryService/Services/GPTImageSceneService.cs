using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;

namespace AssetFactoryService.Services;

/// <summary>
/// Generates scene images using Azure OpenAI's Image Edits API with character reference images
/// to maintain 80%+ character consistency across scenes.
/// If the deployed model / api-version does not support /images/edits (e.g. gpt-image-1.5 on
/// api-version 2024-02-01), the service transparently falls back to /images/generations with
/// a text-only prompt (character consistency drops to ~50% but generation still succeeds).
/// </summary>
public class GPTImageSceneService : IImageGenerationService
{
    private readonly HttpClient _httpClient;
    private readonly string _azureApiKey;
    private readonly string _imageEditsEndpoint;
    private readonly string _imageGenerationsEndpoint;
    private readonly string _mediaBasePath;
    private readonly ICostMeter? _meter;
    private bool _editsNotSupported; // latch — once we learn edits returns 404/405, skip it forever
    private const int DelayBetweenSceneMs = 3000;

    public GPTImageSceneService(
        HttpClient httpClient,
        string azureApiKey,
        string azureEndpoint,
        string deployment,
        string apiVersion,
        string mediaBasePath = "C:/BharatPipeline/media",
        ICostMeter? meter = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _azureApiKey = azureApiKey ?? throw new ArgumentNullException(nameof(azureApiKey));
        if (string.IsNullOrWhiteSpace(azureEndpoint)) throw new ArgumentNullException(nameof(azureEndpoint));
        if (string.IsNullOrWhiteSpace(deployment)) throw new ArgumentNullException(nameof(deployment));
        _mediaBasePath = mediaBasePath ?? throw new ArgumentNullException(nameof(mediaBasePath));
        _meter = meter;
        var root = azureEndpoint.TrimEnd('/');
        _imageEditsEndpoint       = $"{root}/openai/deployments/{deployment}/images/edits?api-version={apiVersion}";
        _imageGenerationsEndpoint = $"{root}/openai/deployments/{deployment}/images/generations?api-version={apiVersion}";
    }

    /// <summary>
    /// Generates a single scene image. Prefers /images/edits with character reference images;
    /// falls back to /images/generations if the deployed model doesn't support edits.
    /// </summary>
    public async Task<SceneImageResult> GenerateSceneImageAsync(SceneImageRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Scene);

        var prompt = BuildScenePrompt(request);
        var hasCharacterRefs = request.CharactersInScene?.Any(
            c => c.ImageBytes != null && c.ImageBytes.Length > 0) == true;

        byte[] imageBytes;
        string? imageUrl = null;

        // Try /images/edits only when (a) the model supports it and (b) we have refs to send.
        if (!_editsNotSupported && hasCharacterRefs)
        {
            var editsResult = await TryEditsAsync(request, prompt);
            if (editsResult.HasValue)
            {
                (imageBytes, imageUrl) = editsResult.Value;
                return await SaveAsync(request, imageBytes, imageUrl);
            }
            // else: edits not supported — latch and fall through to generations
        }

        (imageBytes, imageUrl) = await GenerationsAsync(request, prompt);
        return await SaveAsync(request, imageBytes, imageUrl);
    }

    private async Task<(byte[] bytes, string? url)?> TryEditsAsync(SceneImageRequest request, string prompt)
    {
        using var formContent = new MultipartFormDataContent();
        foreach (var character in request.CharactersInScene!)
        {
            if (character.ImageBytes == null || character.ImageBytes.Length == 0) continue;
            var imageContent = new ByteArrayContent(character.ImageBytes);
            imageContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            formContent.Add(imageContent, "image[]", $"{character.CharacterId}.png");
        }
        formContent.Add(new StringContent(prompt), "prompt");
        // NOTE: Azure ignores "model" in the body — deployment in URL wins. Kept for OpenAI compat.
        formContent.Add(new StringContent($"{request.Width}x{request.Height}"), "size");
        formContent.Add(new StringContent("high"), "quality");

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _imageEditsEndpoint) { Content = formContent };
        httpRequest.Headers.Add("api-key", _azureApiKey);

        var response = await _httpClient.SendAsync(httpRequest);
        var body = await response.Content.ReadAsStringAsync();

        // If the model/api-version doesn't support /images/edits, Azure returns 404 (path),
        // 400 "OperationNotSupported", or 405. Any of these → permanent fallback.
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed ||
            (response.StatusCode == HttpStatusCode.BadRequest && body.Contains("OperationNotSupported", StringComparison.OrdinalIgnoreCase)))
        {
            _editsNotSupported = true;
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Azure OpenAI /images/edits returned {(int)response.StatusCode} {response.ReasonPhrase}. Body: {body}");
        }
        return ExtractImage(body);
    }

    private async Task<(byte[] bytes, string? url)> GenerationsAsync(SceneImageRequest request, string prompt)
    {
        // Text-only generation. Character consistency is weakened without reference images;
        // the prompt builder is expected to include character descriptions for best results.
        var body = new
        {
            prompt,
            n = 1,
            size = $"{request.Width}x{request.Height}",
            quality = "high"
        };
        var json = JsonSerializer.Serialize(body);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _imageGenerationsEndpoint)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        httpRequest.Headers.Add("api-key", _azureApiKey);

        var response = await _httpClient.SendAsync(httpRequest);
        var respBody = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Azure OpenAI /images/generations returned {(int)response.StatusCode} {response.ReasonPhrase}. Body: {respBody}");
        }
        return ExtractImage(respBody);
    }

    private (byte[] bytes, string? url) ExtractImage(string responseJson)
    {
        using var doc = JsonDocument.Parse(responseJson);
        var dataElement = doc.RootElement.GetProperty("data")[0];
        if (dataElement.TryGetProperty("url", out var urlElement))
        {
            var imageUrl = urlElement.GetString();
            var bytes = _httpClient.GetByteArrayAsync(imageUrl!).GetAwaiter().GetResult();
            return (bytes, imageUrl);
        }
        if (dataElement.TryGetProperty("b64_json", out var b64Element))
        {
            var bytes = Convert.FromBase64String(b64Element.GetString() ?? string.Empty);
            return (bytes, null);
        }
        throw new InvalidOperationException("Azure OpenAI response did not contain image URL or base64 data");
    }

    private async Task<SceneImageResult> SaveAsync(SceneImageRequest request, byte[] imageBytes, string? imageUrl)
    {
        var localDir = Path.Combine(_mediaBasePath, request.ScriptId.ToString(), "scenes");
        Directory.CreateDirectory(localDir);
        var localPath = Path.Combine(localDir, $"scene_{request.Scene.SceneNumber}_v{request.VariantNumber}.png");
        await File.WriteAllBytesAsync(localPath, imageBytes);

        // COST.Bridge.Phase3 — emit AFTER durability boundary (image bytes safe on disk before
        // any meter risk). Scene images are language-agnostic — booked against Language.English
        // as the bookkeeping convention. 1 call = 1 image.
        if (_meter is not null)
        {
            try
            {
                await _meter.RecordAsync(
                    eventId: Guid.NewGuid(),
                    jobId: request.ScriptId,
                    language: Language.English,
                    stage: PipelineStage.Video,
                    category: CostCategory.Video,
                    serviceName: "AssetFactoryService",
                    operation: "aoai.image.scene",
                    units: 1,
                    unitType: CostUnits.Images);
            }
            catch (Exception costEx)
            {
                // COST.Bridge: meter.RecordAsync failed — best-effort, never break image generation.
                Console.Error.WriteLine($"COST.Bridge: meter.RecordAsync failed: {costEx.Message}");
            }
        }

        return new SceneImageResult
        {
            SceneNumber = request.Scene.SceneNumber,
            VariantNumber = request.VariantNumber,
            ImageUrl = imageUrl ?? string.Empty,
            LocalFilePath = localPath,
            FileSizeBytes = imageBytes.Length
        };
    }

    /// <summary>
    /// Generates images for all scenes sequentially with 3-second delays between each.
    /// Creates the specified number of variants per scene.
    /// </summary>
    public async Task<List<SceneImageResult>> GenerateAllScenesAsync(
        List<SceneDescription> scenes,
        Dictionary<string, CharacterReferenceResult> characterRefs,
        string visualArtStyle,
        ContentNiche niche,
        Guid scriptId,
        int variantCount = 2)
    {
        ArgumentNullException.ThrowIfNull(scenes);
        ArgumentNullException.ThrowIfNull(characterRefs);

        var results = new List<SceneImageResult>();

        for (int sceneIndex = 0; sceneIndex < scenes.Count; sceneIndex++)
        {
            var scene = scenes[sceneIndex];

            // Generate each variant for this scene
            for (int variant = 1; variant <= variantCount; variant++)
            {
                // Get character references for characters in this scene
                var charactersInScene = scene.CharactersInScene
                    .Where(charId => characterRefs.ContainsKey(charId))
                    .Select(charId => characterRefs[charId])
                    .ToList();

                var request = new SceneImageRequest
                {
                    Scene = scene,
                    CharactersInScene = charactersInScene,
                    VisualArtStyle = visualArtStyle,
                    Niche = niche,
                    Mood = scene.Mood,
                    ScriptId = scriptId,
                    VariantNumber = variant,
                    Width = 1536,
                    Height = 1024
                };

                var result = await GenerateSceneImageAsync(request);
                results.Add(result);

                // Delay between scene generations to avoid rate limiting
                // Skip delay after the last variant of the last scene
                bool isLastScene = sceneIndex == scenes.Count - 1;
                bool isLastVariant = variant == variantCount;
                if (!(isLastScene && isLastVariant))
                {
                    await Task.Delay(DelayBetweenSceneMs);
                }
            }
        }

        return results;
    }

    /// <summary>
    /// Generates scene images for all scenes using only the specified variant number.
    /// Used for channel-specific generation where each language channel needs only one variant.
    /// </summary>
    public async Task<List<SceneImageResult>> GenerateScenesForVariantAsync(
        List<SceneDescription> scenes,
        Dictionary<string, CharacterReferenceResult> characterRefs,
        string visualArtStyle,
        ContentNiche niche,
        Guid scriptId,
        int variantNumber)
    {
        ArgumentNullException.ThrowIfNull(scenes);
        ArgumentNullException.ThrowIfNull(characterRefs);

        var results = new List<SceneImageResult>();

        for (int sceneIndex = 0; sceneIndex < scenes.Count; sceneIndex++)
        {
            var scene = scenes[sceneIndex];

            // Get character references for characters in this scene
            var charactersInScene = scene.CharactersInScene
                .Where(charId => characterRefs.ContainsKey(charId))
                .Select(charId => characterRefs[charId])
                .ToList();

            var request = new SceneImageRequest
            {
                Scene = scene,
                CharactersInScene = charactersInScene,
                VisualArtStyle = visualArtStyle,
                Niche = niche,
                Mood = scene.Mood,
                ScriptId = scriptId,
                VariantNumber = variantNumber,
                Width = 1536,
                Height = 1024
            };

            var result = await GenerateSceneImageAsync(request);
            results.Add(result);

            // Delay between scene generations to avoid rate limiting (skip after last scene)
            if (sceneIndex < scenes.Count - 1)
            {
                await Task.Delay(DelayBetweenSceneMs);
            }
        }

        return results;
    }

    /// <summary>
    /// Builds the scene prompt incorporating character names and visual descriptions.
    /// For variant 2, adds different camera angle and lighting keywords for channel differentiation.
    /// </summary>
    private static string BuildScenePrompt(SceneImageRequest request)
    {
        var scene = request.Scene;
        var promptParts = new List<string>();

        // Scene visual description referencing character names
        var characterNames = request.CharactersInScene?
            .Select(c => c.CharacterId)
            .ToList() ?? new List<string>();

        // Build main scene description with character consistency instruction
        if (characterNames.Count > 0)
        {
            var charNamesStr = string.Join(", ", characterNames);
            promptParts.Add($"Scene featuring {charNamesStr}, exactly as shown in the reference images.");
        }

        // Add the visual description from the scene
        if (!string.IsNullOrWhiteSpace(scene.VisualDescription))
        {
            promptParts.Add(scene.VisualDescription);
        }

        // Add scene setting/environment
        if (!string.IsNullOrWhiteSpace(scene.SceneSetting))
        {
            promptParts.Add($"Setting: {scene.SceneSetting}.");
        }

        // Add camera angle - vary for variant 2
        var cameraAngle = GetCameraAngleForVariant(scene.CameraAngle, request.VariantNumber);
        if (!string.IsNullOrWhiteSpace(cameraAngle))
        {
            promptParts.Add($"Camera: {cameraAngle}.");
        }

        // Add lighting - vary for variant 2
        var lighting = GetLightingForVariant(scene.LightingMood, request.VariantNumber);
        if (!string.IsNullOrWhiteSpace(lighting))
        {
            promptParts.Add($"Lighting: {lighting}.");
        }

        // Add mood description
        promptParts.Add($"Mood: {GetMoodDescription(scene.Mood)}.");

        // Combine niche style, mood style, and locked visualArtStyle for art direction
        var nicheStyle = GetNicheStyle(request.Niche);
        var moodStyle = GetMoodStyle(scene.Mood);
        promptParts.Add($"Style: {nicheStyle}, {moodStyle}.");

        // Add locked visual art style from script
        if (!string.IsNullOrWhiteSpace(request.VisualArtStyle))
        {
            promptParts.Add($"Art style: {request.VisualArtStyle}.");
        }

        // Add quality and consistency directives
        promptParts.Add("High quality, detailed, consistent character appearances throughout.");

        return string.Join(" ", promptParts);
    }

    /// <summary>
    /// Generates variant-specific camera angle and lighting prompt for channel differentiation.
    /// Variant 1 (primary) uses scene.CameraAngle + scene.LightingMood as-is.
    /// Variant 2 switches camera angle (wide → medium, close-up → 3/4 view) and varies lighting/time of day.
    /// This creates visually DIFFERENT images for the SAME narrative moment — avoiding YouTube duplicate flags.
    /// </summary>
    public static (string CameraAngle, string Lighting) GenerateVariantPrompt(SceneDescription scene, int variantNumber)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var cameraAngle = GetCameraAngleForVariant(scene.CameraAngle, variantNumber);
        var lighting = GetLightingForVariant(scene.LightingMood, variantNumber);

        return (cameraAngle, lighting);
    }

    /// <summary>
    /// Returns camera angle with variations for different variants.
    /// Variant 2 gets a slightly different angle for channel differentiation.
    /// </summary>
    private static string GetCameraAngleForVariant(string baseCameraAngle, int variantNumber)
    {
        if (string.IsNullOrWhiteSpace(baseCameraAngle))
        {
            return variantNumber == 1 ? "medium shot" : "medium shot with slight low angle";
        }

        if (variantNumber == 1)
        {
            return baseCameraAngle;
        }

        // Variant 2: Switch camera angles for visual differentiation across channels
        // (wide → medium, close-up → 3/4 view) to create visually different images
        return baseCameraAngle.ToLowerInvariant() switch
        {
            "wide shot" => "medium shot",
            "close-up" => "three-quarter view",
            "medium shot" => "medium-wide shot with subtle low angle",
            "over-the-shoulder" => "reverse angle over-the-shoulder",
            "establishing shot" => "medium establishing shot with dramatic sweep",
            "two-shot" => "two-shot with diagonal composition",
            _ => $"{baseCameraAngle} with alternative framing"
        };
    }

    /// <summary>
    /// Returns lighting mood with variations for different variants.
    /// Variant 2 gets different lighting keywords for channel differentiation.
    /// </summary>
    private static string GetLightingForVariant(string baseLighting, int variantNumber)
    {
        if (string.IsNullOrWhiteSpace(baseLighting))
        {
            return variantNumber == 1 ? "natural ambient lighting" : "soft diffused lighting";
        }

        if (variantNumber == 1)
        {
            return baseLighting;
        }

        // Variant 2: Vary lighting/time of day for visual differentiation across channels
        return baseLighting.ToLowerInvariant() switch
        {
            "soft dawn light" => "golden hour evening light",
            "golden hour" => "soft morning twilight",
            "dramatic chiaroscuro" => "high contrast side lighting",
            "warm candlelight" => "amber torch light glow",
            "moonlit" => "early dawn pre-sunrise",
            "bright daylight" => "late afternoon diffused light",
            "sunset glow" => "sunrise golden radiance",
            "mystical glow" => "ethereal blue hour luminescence",
            _ => $"{baseLighting} with altered time of day"
        };
    }

    /// <summary>
    /// Returns a description string for the mood keyword.
    /// </summary>
    private static string GetMoodDescription(MoodKeyword mood)
    {
        return mood switch
        {
            MoodKeyword.Serene => "calm, peaceful, and tranquil atmosphere",
            MoodKeyword.Devotional => "deeply reverential and spiritually surrendered",
            MoodKeyword.Dramatic => "intense, emotionally charged, high-stakes",
            MoodKeyword.Triumphant => "victorious and uplifting",
            MoodKeyword.Mysterious => "enigmatic and suspenseful",
            MoodKeyword.Contemplative => "reflective and introspective",
            MoodKeyword.Epic => "grand in scale and heroic in tone",
            MoodKeyword.Gentle => "warm, soft, and nurturing",
            MoodKeyword.Mystical => "otherworldly and transcendent",
            MoodKeyword.Hopeful => "optimistic and forward-looking",
            _ => "neutral atmosphere"
        };
    }

    /// <summary>
    /// Returns style hints appropriate for the content niche.
    /// </summary>
    private static string GetNicheStyle(ContentNiche niche)
    {
        return niche switch
        {
            ContentNiche.HinduPhilosophy => "traditional Indian temple art, warm divine golden light",
            ContentNiche.Vedas => "sacred fire ritual, ancient manuscript aesthetic",
            ContentNiche.IndianHistory => "historical cinematic painting, architectural grandeur",
            ContentNiche.MoralStories => "colorful storybook illustration, lush Indian forest",
            ContentNiche.TechForBharat => "modern clean infographic, blue saffron tones",
            _ => "rich detailed Indian visual style"
        };
    }

    /// <summary>
    /// Returns visual style modifiers based on the mood keyword.
    /// </summary>
    private static string GetMoodStyle(MoodKeyword mood)
    {
        return mood switch
        {
            MoodKeyword.Serene => "soft light, calm atmosphere",
            MoodKeyword.Dramatic => "intense lighting, dynamic composition",
            MoodKeyword.Devotional => "golden glow, reverent mood",
            MoodKeyword.Triumphant => "bright victorious tones",
            MoodKeyword.Mysterious => "soft shadows, intriguing depth",
            MoodKeyword.Contemplative => "muted tones, thoughtful atmosphere",
            MoodKeyword.Epic => "grand sweeping light, heroic composition",
            MoodKeyword.Gentle => "warm soft glow, nurturing atmosphere",
            MoodKeyword.Mystical => "ethereal luminescence, transcendent aura",
            MoodKeyword.Hopeful => "bright uplifting light, optimistic tones",
            _ => "balanced natural atmosphere"
        };
    }
}
