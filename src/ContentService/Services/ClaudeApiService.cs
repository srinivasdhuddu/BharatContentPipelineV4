using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SharedLibrary.Models;

namespace ContentService.Services;

/// <summary>
/// Infrastructure-layer client for the Anthropic Claude API.
/// Responsible solely for HTTP communication, prompt construction, JSON parsing,
/// and mapping the raw API response to <see cref="GeneratedScript"/>.
/// All application-level concerns (logging, IDs, orchestration) live in
/// <see cref="ContentGenerationService"/>.
/// </summary>
public class ClaudeApiService : IClaudeApiService
{
    internal const string ClientName = "Claude";

    private static readonly JsonSerializerOptions OutOpts = new()
    {
        PropertyNamingPolicy   = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly JsonSerializerOptions InOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory       _http;
    private readonly IConfiguration           _config;
    private readonly ILogger<ClaudeApiService> _logger;

    public ClaudeApiService(IHttpClientFactory http, IConfiguration config,
                            ILogger<ClaudeApiService> logger)
    {
        _http   = http;
        _config = config;
        _logger = logger;
    }

    public async Task<GeneratedScript> GenerateScriptAsync(ScriptRequest request)
    {
        var model     = _config["Claude:Model"]     ?? "claude-sonnet-4-20250514";
        var maxTokens = int.Parse(_config["Claude:MaxTokens"] ?? "8192");

        _logger.LogDebug(
            "Claude API call. Model={Model} MaxTokens={MaxTokens} Topic={Topic}",
            model, maxTokens, request.Topic);

        var body = new ClaudeRequest
        {
            Model     = model,
            MaxTokens = maxTokens,
            System    = BuildSystemPrompt(request),
            Messages  = [new ClaudeMessage { Role = "user", Content = BuildUserPrompt(request) }]
        };

        var client = _http.CreateClient(ClientName);
        var json   = JsonSerializer.Serialize(body, OutOpts);
        var resp   = await client.PostAsync("/v1/messages",
            new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json")));

        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync();
            _logger.LogError("Claude API error {Status}: {Body}", (int)resp.StatusCode, err);
            throw new InvalidOperationException($"Claude API returned {(int)resp.StatusCode}: {err}");
        }

        var raw     = await resp.Content.ReadAsStringAsync();
        var apiResp = JsonSerializer.Deserialize<ClaudeResponse>(raw, InOpts)
            ?? throw new InvalidOperationException("Empty Claude response.");

        var text = apiResp.Content?.FirstOrDefault(c => c.Type == "text")?.Text
            ?? throw new InvalidOperationException("No text block in Claude response.");

        return ParseResponse(text, request);
    }

    // ── Prompts ───────────────────────────────────────────────────────────────

    private static string BuildSystemPrompt(ScriptRequest req)
    {
        var sceneRange  = SceneRange(req.TargetDurationMinutes);
        var moodValues  = string.Join(" | ", Enum.GetNames<MoodKeyword>());
        var nicheValues = string.Join(" | ", Enum.GetNames<ContentNiche>());

        return $$"""
            You are a professional screenwriter producing COMPLETE PRODUCTION PACKAGES
            for the supplied niche: a full Character Bible, a scene-by-scene breakdown,
            and all platform metadata — immediately ready for AI image generation,
            voice synthesis, and automated video assembly.

            The system is niche-agnostic and culture-agnostic. Honour the conventions
            and iconographic standards intrinsic to the requested niche; do not import
            assumptions from any other niche.

            ══════════════════════════════════════════════════════════════════════
            STEP 1 — BUILD THE CHARACTER BIBLE FIRST (before writing a single scene)
            ══════════════════════════════════════════════════════════════════════
            Every recurring character needs a complete entry in the characters array.
            These descriptions are LOCKED — they must NEVER change between scenes.

            Required fields for each character:
            • characterId          slug (lowercase-hyphenated) — used as the scene reference key
            • name                 Display name as appropriate for the niche
            • role                 Protagonist | Supporting | Narrator
            • physicalDescription  DETAILED: face shape, apparent age, skin tone, eye colour/shape,
                                   eyebrow style, nose, lips, hair (colour/texture/length), build,
                                   height impression, posture
            • clothing             EXACT: garment names, fabric, primary + accent colours,
                                   draping style, footwear, jewellery (material + placement),
                                   weapons/accessories carried
            • distinctiveFeatures  Every iconographic marker needed for instant recognisability
            • personalityExpression Default expression + body language for neutral shots
            • artStyleNotes        Character-specific style tokens + any negative prompts

            NICHE-FAITHFUL CHARACTER STANDARDS (universal rule, no exceptions):
            • Source every iconographic detail from the niche's own canonical tradition.
              Each recurring figure must be described with the depth and precision the
              niche demands — skin tone, garments, fabric, colours, jewellery, weapons,
              regalia, hair, beard, posture, characteristic accessories.
            • Period or setting accuracy: where the niche has a historical period, cite
              the era / dynasty / region in artStyleNotes (e.g. "<period>, <century>").
            • For animal or non-human characters: lock species markings, colour patterns,
              and expressions so they remain consistent across every scene.
            • For modern / contemporary niches: lock exact clothing colours, device/prop
              details, and environment cues.
            • Never blend or borrow iconography across niches. A character belongs to
              exactly one tradition and renders to that tradition's standards.

            ══════════════════════════════════════════════════════════════════════
            STEP 2 — WRITE THE SCENES (referencing the Character Bible)
            ══════════════════════════════════════════════════════════════════════
            Each scene's visualDescription must REFERENCE characters by name followed by
            "[see Character Bible]", then describe the action.
            Example: "<Character Name> [see Character Bible] performs <the scene action>
                       in <the established setting>, <camera framing>, <lighting cue>."

            The image generator will condition on the reference image; your description
            tells it what to DO with the character, not what the character LOOKS like.

            ══════════════════════════════════════════════════════════════════════
            OUTPUT — single valid JSON object, no markdown fences, no prose outside it
            ══════════════════════════════════════════════════════════════════════
            {
              "title":            "YouTube title — compelling, SEO-optimised, under 70 chars",
              "description":      "YouTube description with hashtags and timestamps, 500–1000 chars",
              "tags":             ["tag1", "tag2"],
              "thumbnailText":    "Punchy thumbnail overlay copy — max 8 words",
              "seoKeywords":      ["keyword1", "keyword2"],
              "durationEstimate": "e.g. '9 min 45 sec'",
              "narrationText":    "Full narration with [HOOK] [INTRO] [SECTION_1] [SECTION_2] [SECTION_3] [CONCLUSION] [CTA] markers",
              "visualArtStyle":   "ONE locked style for the entire video — e.g. 'painterly cinematic with warm directional light, no photorealism' (style language must be appropriate to the requested niche)",
              "niche":            "One of: {{nicheValues}}",
              "language":         "BCP-47 code (e.g. 'en', 'hi', 'te')",
              "overallMood":      "One of: {{moodValues}}",
              "characters": [
                {
                  "characterId":          "<character-id-slug>",
                  "name":                 "<Display Name>",
                  "role":                 "Protagonist",
                  "physicalDescription":  "...",
                  "clothing":             "...",
                  "distinctiveFeatures":  "...",
                  "personalityExpression":"...",
                  "artStyleNotes":        "...",
                  "referenceImageUrl":    "",
                  "referenceImagePath":   ""
                }
              ],
              "scenes": [
                {
                  "sceneNumber":       1,
                  "visualDescription": "Character Name [see Character Bible] <action and composition> — <setting> — <camera angle> — <lighting>",
                  "narrationSegment":  "Exact narration for this scene",
                  "durationSeconds":   45,
                  "mood":              "One of: {{moodValues}}",
                  "bgmVolumeLevel":    0.15,
                  "charactersInScene": ["character-id-slug"],
                  "sceneSetting":      "Physical location — e.g. '<setting> at <time-of-day with light quality>'",
                  "cameraAngle":       "wide shot | medium shot | close-up | over-the-shoulder | aerial | POV",
                  "lightingMood":      "e.g. 'soft golden dawn light' | 'dramatic chiaroscuro' | 'cool moonlit silver'"
                }
              ]
            }

            ══════════════════════════════════════════════════════════════════════
            SCENE COUNT — proportional to target duration
            ══════════════════════════════════════════════════════════════════════
            Target: {{req.TargetDurationMinutes}} minutes → generate {{sceneRange}} scenes.
            • Every scene's narrationSegment concatenated must equal narrationText verbatim.
            • bgmVolumeLevel: 0.08–0.20 under narration; 0.35–0.55 for silent/transition scenes.
            • charactersInScene may be [] for environment-only establishing shots.
            • Vary cameraAngle — never repeat the same angle more than twice in a row.

            ══════════════════════════════════════════════════════════════════════
            ABSOLUTE RULES
            ══════════════════════════════════════════════════════════════════════
            ✗ NEVER alter a character's physical description, clothing, or distinctive features
              between scenes — reference the Character Bible every time.
            ✗ NEVER define a character not visually present in at least one scene.
            ✓ ACCURATE  — cite the niche's authoritative sources, historical facts, and references where relevant.
            ✓ RESPECTFUL — honour every tradition, community, and regional identity.
            ✓ ENGAGING  — powerful hook, narrative arc, rhetorical questions, vivid imagery.
            ✓ SEO       — title, tags, and keywords maximise YouTube discoverability.
            """;
    }

    /// <summary>Returns the target scene-count range string for a given duration.</summary>
    private static string SceneRange(int minutes) => minutes switch
    {
        <= 12 => "5–8",
        <= 22 => "10–15",
        _     => "15–20"
    };

    private static string BuildUserPrompt(ScriptRequest req) =>
        $"""
        Generate a complete YouTube production package for:

        Topic:           {req.Topic}
        Niche:           {req.Niche}
        Tone/Style:      {(string.IsNullOrWhiteSpace(req.ToneStyle) ? "Educational, engaging, respectful, inspiring" : req.ToneStyle)}
        Target Duration: {req.TargetDurationMinutes} minutes
        Language:        {req.PrimaryLanguage}

        Return ONLY the JSON object. No other text.
        """;

    // ── Response parser ───────────────────────────────────────────────────────

    private GeneratedScript ParseResponse(string rawText, ScriptRequest request)
    {
        var jsonText = StripFences(rawText).Trim();

        ClaudeScriptDto dto;
        try
        {
            dto = JsonSerializer.Deserialize<ClaudeScriptDto>(jsonText, InOpts)
                ?? throw new InvalidOperationException("Deserialised to null.");
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Failed to parse Claude JSON. Preview={Preview}",
                jsonText[..Math.Min(500, jsonText.Length)]);
            throw new InvalidOperationException("Claude returned malformed JSON.", ex);
        }

        // Assign a stable GUID to each character and build a slug→GUID lookup so
        // scene CharactersInScene references can be rewritten to the same IDs.
        var slugToGuid = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var characters = (dto.Characters ?? []).Select(c =>
        {
            var guid = Guid.NewGuid().ToString();
            if (!string.IsNullOrWhiteSpace(c.CharacterId))
                slugToGuid[c.CharacterId] = guid;
            return MapCharacter(c, guid);
        }).ToList();

        return new GeneratedScript
        {
            ScriptId         = Guid.NewGuid(),
            GeneratedAt      = DateTime.UtcNow,
            Title            = dto.Title            ?? string.Empty,
            Description      = dto.Description      ?? string.Empty,
            Tags             = dto.Tags             ?? [],
            ThumbnailText    = dto.ThumbnailText    ?? string.Empty,
            SEOKeywords      = dto.SeoKeywords      ?? [],
            DurationEstimate = dto.DurationEstimate ?? string.Empty,
            NarrationText    = dto.NarrationText    ?? string.Empty,
            VisualArtStyle   = dto.VisualArtStyle   ?? string.Empty,
            Niche            = dto.Niche            ?? request.Niche.ToString(),
            Language         = dto.Language         ?? request.PrimaryLanguage,
            OverallMood      = ParseMood(dto.OverallMood),
            Characters       = characters,
            Scenes           = (dto.Scenes ?? []).Select(s => MapScene(s, slugToGuid)).ToList(),
        };
    }

    private static MoodKeyword ParseMood(string? value) =>
        Enum.TryParse<MoodKeyword>(value, ignoreCase: true, out var mood)
            ? mood
            : MoodKeyword.Contemplative;

    private static Character MapCharacter(ClaudeCharacterDto c, string guid) => new()
    {
        CharacterId           = guid,
        Name                  = c.Name                  ?? string.Empty,
        Role                  = c.Role                  ?? string.Empty,
        PhysicalDescription   = c.PhysicalDescription   ?? string.Empty,
        Clothing              = c.Clothing               ?? string.Empty,
        DistinctiveFeatures   = c.DistinctiveFeatures   ?? string.Empty,
        PersonalityExpression = c.PersonalityExpression ?? string.Empty,
        ArtStyleNotes         = c.ArtStyleNotes         ?? string.Empty,
        ReferenceImageUrl     = c.ReferenceImageUrl     ?? string.Empty,
        ReferenceImagePath    = c.ReferenceImagePath    ?? string.Empty,
    };

    private static SceneDescription MapScene(ClaudeSceneDto s,
        Dictionary<string, string> slugToGuid) => new()
    {
        SceneNumber       = s.SceneNumber,
        VisualDescription = s.VisualDescription ?? string.Empty,
        NarrationSegment  = s.NarrationSegment  ?? string.Empty,
        DurationSeconds   = s.DurationSeconds,
        Mood              = ParseMood(s.Mood),
        BGMVolumeLevel    = s.BgmVolumeLevel,
        // Rewrite Claude's slug IDs to the GUIDs assigned in ParseResponse.
        // Falls back to the original value if a slug has no mapping (defensive).
        CharactersInScene = (s.CharactersInScene ?? [])
            .Select(slug => slugToGuid.TryGetValue(slug, out var guid) ? guid : slug)
            .ToList(),
        SceneSetting      = s.SceneSetting      ?? string.Empty,
        CameraAngle       = s.CameraAngle       ?? string.Empty,
        LightingMood      = s.LightingMood      ?? string.Empty,
    };

    private static string StripFences(string text)
    {
        var m = Regex.Match(text, @"```(?:json)?\s*([\s\S]*?)```", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : text;
    }

    // ── Outbound HTTP DTOs ────────────────────────────────────────────────────

    private sealed class ClaudeRequest
    {
        [JsonPropertyName("model")]      public string             Model     { get; set; } = "";
        [JsonPropertyName("max_tokens")] public int                MaxTokens { get; set; }
        [JsonPropertyName("system")]     public string             System    { get; set; } = "";
        [JsonPropertyName("messages")]   public List<ClaudeMessage> Messages { get; set; } = [];
    }

    private sealed class ClaudeMessage
    {
        [JsonPropertyName("role")]    public string Role    { get; set; } = "";
        [JsonPropertyName("content")] public string Content { get; set; } = "";
    }

    private sealed class ClaudeResponse
    {
        [JsonPropertyName("content")] public List<ClaudeContent>? Content { get; set; }
    }

    private sealed class ClaudeContent
    {
        [JsonPropertyName("type")] public string Type { get; set; } = "";
        [JsonPropertyName("text")] public string Text { get; set; } = "";
    }

    // ── Inbound parse DTOs ────────────────────────────────────────────────────

    private sealed class ClaudeScriptDto
    {
        [JsonPropertyName("title")]            public string?       Title            { get; set; }
        [JsonPropertyName("description")]      public string?       Description      { get; set; }
        [JsonPropertyName("tags")]             public List<string>? Tags             { get; set; }
        [JsonPropertyName("thumbnailText")]    public string?       ThumbnailText    { get; set; }
        [JsonPropertyName("seoKeywords")]      public List<string>? SeoKeywords      { get; set; }
        [JsonPropertyName("durationEstimate")] public string?       DurationEstimate { get; set; }
        [JsonPropertyName("narrationText")]    public string?       NarrationText    { get; set; }
        [JsonPropertyName("visualArtStyle")]   public string?       VisualArtStyle   { get; set; }
        [JsonPropertyName("niche")]            public string?       Niche            { get; set; }
        [JsonPropertyName("language")]         public string?       Language         { get; set; }
        [JsonPropertyName("overallMood")]      public string?       OverallMood      { get; set; }
        [JsonPropertyName("characters")]       public List<ClaudeCharacterDto>? Characters { get; set; }
        [JsonPropertyName("scenes")]           public List<ClaudeSceneDto>?     Scenes     { get; set; }
    }

    private sealed class ClaudeCharacterDto
    {
        [JsonPropertyName("characterId")]           public string? CharacterId           { get; set; }
        [JsonPropertyName("name")]                  public string? Name                  { get; set; }
        [JsonPropertyName("role")]                  public string? Role                  { get; set; }
        [JsonPropertyName("physicalDescription")]   public string? PhysicalDescription   { get; set; }
        [JsonPropertyName("clothing")]              public string? Clothing               { get; set; }
        [JsonPropertyName("distinctiveFeatures")]   public string? DistinctiveFeatures   { get; set; }
        [JsonPropertyName("personalityExpression")] public string? PersonalityExpression { get; set; }
        [JsonPropertyName("artStyleNotes")]         public string? ArtStyleNotes         { get; set; }
        [JsonPropertyName("referenceImageUrl")]     public string? ReferenceImageUrl     { get; set; }
        [JsonPropertyName("referenceImagePath")]    public string? ReferenceImagePath    { get; set; }
    }

    private sealed class ClaudeSceneDto
    {
        [JsonPropertyName("sceneNumber")]       public int           SceneNumber       { get; set; }
        [JsonPropertyName("visualDescription")] public string?       VisualDescription { get; set; }
        [JsonPropertyName("narrationSegment")]  public string?       NarrationSegment  { get; set; }
        [JsonPropertyName("durationSeconds")]   public int           DurationSeconds   { get; set; }
        [JsonPropertyName("mood")]              public string?       Mood              { get; set; }
        [JsonPropertyName("bgmVolumeLevel")]    public double        BgmVolumeLevel    { get; set; }
        [JsonPropertyName("charactersInScene")] public List<string>? CharactersInScene { get; set; }
        [JsonPropertyName("sceneSetting")]      public string?       SceneSetting      { get; set; }
        [JsonPropertyName("cameraAngle")]       public string?       CameraAngle       { get; set; }
        [JsonPropertyName("lightingMood")]      public string?       LightingMood      { get; set; }
    }
}

/// <summary>
/// Registers <see cref="ClaudeApiService"/> and its named <see cref="HttpClient"/> in one call.
/// Validates <c>ANTHROPIC_API_KEY</c> at startup so the app fails fast rather than on first request.
/// </summary>
public static class ClaudeApiServiceExtensions
{
    public static IServiceCollection AddClaudeApiService(this IServiceCollection services)
    {
        // Read at registration time — throws immediately if the variable is absent,
        // preventing a silent failure on the first real API call.
        var apiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")
            ?? throw new InvalidOperationException(
                "ANTHROPIC_API_KEY environment variable is not set.");

        services.AddHttpClient(ClaudeApiService.ClientName, client =>
        {
            client.BaseAddress = new Uri("https://api.anthropic.com");
            client.DefaultRequestHeaders.Add("x-api-key", apiKey);
            client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
            client.Timeout = TimeSpan.FromSeconds(120);
        });

        services.AddScoped<IClaudeApiService, ClaudeApiService>();
        return services;
    }
}
