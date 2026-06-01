using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Constants;
using SharedLibrary.Enums;
using SharedLibrary.Models;

namespace TranslationService.Services;

/// <summary>
/// Translates scripts using a SINGLE Claude API call for all 10 Indian languages.
///
/// Why batch?
/// ──────────────────────────────────────────────────────────────────────────
/// Old approach (11 parallel calls):
///   • Each call sends the full script ~2,700 tokens × 11 = ~30,000 input tokens/min
///   • Instantly hits the 30k tokens/min rate limit
///
/// New approach (1 batch call):
///   • Script sent once ~2,700 tokens → one response with all 10 translations
///   • ~90% token reduction, zero rate limit issues, faster overall
/// ──────────────────────────────────────────────────────────────────────────
/// </summary>
public class ClaudeTranslationService : ITranslationService
{
    private const string ClientName = "Claude";

    private static readonly JsonSerializerOptions OutOpts = new()
    {
        PropertyNamingPolicy   = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private static readonly JsonSerializerOptions InOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // Languages that go into the batch (English is a pass-through — no API call needed)
    private static readonly Language[] BatchLanguages =
    [
        Language.Hindi, Language.Telugu, Language.Tamil, Language.Kannada,
        Language.Malayalam, Language.Bengali, Language.Marathi,
        Language.Gujarati, Language.Punjabi, Language.Odia
    ];

    private readonly IHttpClientFactory _http;
    private readonly IConfiguration     _config;
    private readonly ILogger<ClaudeTranslationService> _logger;

    public ClaudeTranslationService(IHttpClientFactory http, IConfiguration config,
                                    ILogger<ClaudeTranslationService> logger)
    {
        _http   = http;
        _config = config;
        _logger = logger;
    }

    // ── TranslateAllAsync: ONE batch call for all 10 languages ────────────────

    public async Task<List<LanguageVariant>> TranslateAllAsync(Script script,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Batch translating script '{Title}' into {Count} languages (1 API call)",
            script.Title, BatchLanguages.Length);

        var model     = _config["Claude:Model"]     ?? "claude-opus-4-6";
        var maxTokens = int.Parse(_config["Claude:MaxTokens"] ?? "16000");

        var body = new ClaudeRequest
        {
            Model     = model,
            MaxTokens = maxTokens,
            System    = BuildBatchSystemPrompt(),
            Messages  = [new ClaudeMessage { Role = "user", Content = BuildBatchUserPrompt(script) }]
        };

        var client = _http.CreateClient(ClientName);
        var json   = JsonSerializer.Serialize(body, OutOpts);

        var resp = await client.PostAsync("/v1/messages",
            new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json")), ct);

        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync(ct);
            _logger.LogError("Claude batch translation error {Status}: {Body}",
                (int)resp.StatusCode, err);
            throw new InvalidOperationException(
                $"Claude batch translation failed {(int)resp.StatusCode}: {err}");
        }

        var raw     = await resp.Content.ReadAsStringAsync(ct);
        var apiResp = JsonSerializer.Deserialize<ClaudeResponse>(raw, InOpts)
            ?? throw new InvalidOperationException("Empty Claude batch response.");

        var text = apiResp.Content?.FirstOrDefault(c => c.Type == "text")?.Text
            ?? throw new InvalidOperationException("No text in Claude batch response.");

        // Parse the batch response and build variants
        var variants = ParseBatchResponse(text, script.JobId);

        // Prepend the English pass-through variant
        variants.Insert(0, CreateEnglishVariant(script));

        _logger.LogInformation("Batch translation complete. Got {Count} language variants.",
            variants.Count);

        return variants;
    }

    // ── TranslateAsync: single language (used for retries / on-demand) ────────

    public async Task<LanguageVariant> TranslateAsync(Script script, Language targetLanguage,
        CancellationToken ct = default)
    {
        if (targetLanguage == Language.English)
            return CreateEnglishVariant(script);

        var langName  = LanguageConstants.LanguageDisplayNames[targetLanguage];
        var model     = _config["Claude:Model"]     ?? "claude-opus-4-6";
        var maxTokens = int.Parse(_config["Claude:SingleMaxTokens"] ?? "4096");

        _logger.LogInformation("Single translation to {Language}", langName);

        var body = new ClaudeRequest
        {
            Model     = model,
            MaxTokens = maxTokens,
            System    = BuildSingleSystemPrompt(langName),
            Messages  = [new ClaudeMessage { Role = "user", Content = BuildSingleUserPrompt(script, langName) }]
        };

        var client = _http.CreateClient(ClientName);
        var json   = JsonSerializer.Serialize(body, OutOpts);

        var resp = await client.PostAsync("/v1/messages",
            new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json")), ct);

        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException(
                $"Claude single translation error {(int)resp.StatusCode}: {err}");
        }

        var raw     = await resp.Content.ReadAsStringAsync(ct);
        var apiResp = JsonSerializer.Deserialize<ClaudeResponse>(raw, InOpts)
            ?? throw new InvalidOperationException("Empty Claude response.");

        var text = apiResp.Content?.FirstOrDefault(c => c.Type == "text")?.Text
            ?? throw new InvalidOperationException("No text in Claude response.");

        return ParseSingleTranslation(text, script.JobId, targetLanguage);
    }

    // ── Batch prompt ──────────────────────────────────────────────────────────

    private static string BuildBatchSystemPrompt() =>
        """
        You are an expert translator and cultural localiser for Indian languages.
        You translate YouTube content about Hindu philosophy, history, culture, and technology.

        Translation rules (apply to EVERY language):
        1. Translate naturally — adapt idioms to sound native in each target language.
        2. Preserve Sanskrit terms (Dharma, Karma, Moksha, Atman, Brahman) with brief inline explanations in the target language.
        3. Keep proper nouns, scripture names, and place names as-is.
        4. Preserve section markers EXACTLY: [HOOK] [INTRO] [SECTION_1] [SECTION_2] [SECTION_3] [CONCLUSION] [CTA]
        5. Output ONLY valid JSON — no explanation, no markdown fences, nothing else.

        Output format — a single JSON object with one key per language:
        {
          "Hindi":     { "title": "...", "description": "...", "tags": ["tag1","tag2"], "narration": "full narration with section markers" },
          "Telugu":    { "title": "...", "description": "...", "tags": ["tag1","tag2"], "narration": "..." },
          "Tamil":     { ... },
          "Kannada":   { ... },
          "Malayalam": { ... },
          "Bengali":   { ... },
          "Marathi":   { ... },
          "Gujarati":  { ... },
          "Punjabi":   { ... },
          "Odia":      { ... }
        }

        All 10 keys are required. Output nothing except this JSON object.
        """;

    private static string BuildBatchUserPrompt(Script script) =>
        $"""
        Translate the following YouTube script into all 10 Indian languages listed above.

        === ENGLISH TITLE ===
        {script.Title}

        === ENGLISH DESCRIPTION ===
        {script.Description}

        === ENGLISH TAGS ===
        {string.Join(", ", script.Tags)}

        === ENGLISH NARRATION ===
        {script.NarrationText}

        Output the JSON object with all 10 language translations. Nothing else.
        """;

    // ── Single-language prompt (for retry / individual call) ──────────────────

    private static string BuildSingleSystemPrompt(string langName) =>
        $$"""
        You are an expert translator and cultural localiser for {{langName}}.
        You translate YouTube content about Indian philosophy, history, culture, and technology.

        Rules:
        1. Translate naturally — adapt idioms to sound native in {{langName}}.
        2. Preserve Sanskrit terms with brief inline explanations.
        3. Keep proper nouns and scripture names as-is.
        4. Preserve section markers: [HOOK] [INTRO] [SECTION_1] [SECTION_2] [SECTION_3] [CONCLUSION] [CTA]
        5. Output ONLY a JSON object — no text before or after.

        Output format:
        {"title":"...","description":"...","tags":["tag1","tag2"],"narration":"full narration"}
        """;

    private static string BuildSingleUserPrompt(Script script, string langName) =>
        $"""
        Translate into {langName}:

        TITLE: {script.Title}
        DESCRIPTION: {script.Description}
        TAGS: {string.Join(", ", script.Tags)}
        NARRATION:
        {script.NarrationText}

        Output ONLY the JSON object.
        """;

    // ── Parsers ───────────────────────────────────────────────────────────────

    private List<LanguageVariant> ParseBatchResponse(string raw, Guid jobId)
    {
        var json = StripFences(raw.Trim());

        Dictionary<string, TranslationPayload>? batch;
        try
        {
            batch = JsonSerializer.Deserialize<Dictionary<string, TranslationPayload>>(json, InOpts);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Batch JSON parse failed. Raw (500): {Raw}",
                json[..Math.Min(500, json.Length)]);
            batch = null;
        }

        if (batch is null || batch.Count == 0)
        {
            _logger.LogWarning("Batch translation returned no parseable data — falling back to empty variants.");
            return BatchLanguages.Select(lang => CreateEmptyVariant(jobId, lang)).ToList();
        }

        var variants = new List<LanguageVariant>();

        foreach (var lang in BatchLanguages)
        {
            var langKey = lang.ToString(); // e.g. "Hindi", "Telugu"
            if (batch.TryGetValue(langKey, out var payload) && payload is not null)
            {
                variants.Add(new LanguageVariant
                {
                    JobId                 = jobId,
                    Language              = lang,
                    TranslatedTitle       = payload.Title,
                    TranslatedDescription = payload.Description,
                    TranslatedTags        = payload.Tags ?? [],
                    TranslatedNarration   = payload.Narration,
                    Status                = LanguageVariantStatus.Pending
                });
            }
            else
            {
                _logger.LogWarning("No translation found for {Language} in batch response.", lang);
                variants.Add(CreateEmptyVariant(jobId, lang));
            }
        }

        return variants;
    }

    private LanguageVariant ParseSingleTranslation(string raw, Guid jobId, Language language)
    {
        var json = StripFences(raw.Trim());

        TranslationPayload payload;
        try
        {
            payload = JsonSerializer.Deserialize<TranslationPayload>(json, InOpts)
                ?? new TranslationPayload { Narration = raw };
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Single translation JSON parse failed for {Lang}.", language);
            payload = new TranslationPayload { Narration = raw };
        }

        return new LanguageVariant
        {
            JobId                 = jobId,
            Language              = language,
            TranslatedTitle       = payload.Title,
            TranslatedDescription = payload.Description,
            TranslatedTags        = payload.Tags ?? [],
            TranslatedNarration   = payload.Narration,
            Status                = LanguageVariantStatus.Pending
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static LanguageVariant CreateEnglishVariant(Script script) =>
        new()
        {
            JobId                 = script.JobId,
            Language              = Language.English,
            TranslatedTitle       = script.Title,
            TranslatedDescription = script.Description,
            TranslatedTags        = script.Tags,
            TranslatedNarration   = script.NarrationText,
            Status                = LanguageVariantStatus.Pending
        };

    private static LanguageVariant CreateEmptyVariant(Guid jobId, Language lang) =>
        new()
        {
            JobId    = jobId,
            Language = lang,
            Status   = LanguageVariantStatus.Failed,
            ErrorMessage = "Translation not returned in batch response."
        };

    private static string StripFences(string text)
    {
        if (!text.StartsWith("```")) return text;
        var start = text.IndexOf('\n') + 1;
        var end   = text.LastIndexOf("```");
        return end > start ? text[start..end].Trim() : text;
    }

    // ── DTOs ──────────────────────────────────────────────────────────────────

    private sealed class ClaudeRequest
    {
        [JsonPropertyName("model")]      public string Model     { get; set; } = "";
        [JsonPropertyName("max_tokens")] public int    MaxTokens { get; set; }
        [JsonPropertyName("system")]     public string System    { get; set; } = "";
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

    private sealed class TranslationPayload
    {
        [JsonPropertyName("title")]       public string        Title       { get; set; } = "";
        [JsonPropertyName("description")] public string        Description { get; set; } = "";
        [JsonPropertyName("tags")]        public List<string>? Tags        { get; set; }
        [JsonPropertyName("narration")]   public string        Narration   { get; set; } = "";
    }
}
