using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SharedLibrary.Constants;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Models;

namespace ScriptService.Services;

public class ClaudeScriptService : IScriptGenerationService
{
    public const string ClientName    = "Claude";
    public const string NarrationSep  = "---NARRATION---";

    private static readonly JsonSerializerOptions OutOpts = new()
    {
        PropertyNamingPolicy   = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private static readonly JsonSerializerOptions InOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory         _http;
    private readonly IConfiguration             _config;
    private readonly ILogger<ClaudeScriptService> _logger;

    public ClaudeScriptService(IHttpClientFactory http, IConfiguration config,
                               ILogger<ClaudeScriptService> logger)
    {
        _http   = http;
        _config = config;
        _logger = logger;
    }

    public async Task<Script> GenerateAsync(CreateJobRequest request, Guid jobId, CancellationToken ct = default)
    {
        var model          = _config["Claude:Model"]          ?? "claude-sonnet-4-6";
        var baseMaxTokens  = int.Parse(_config["Claude:MaxTokens"]   ?? "4096");
        var tokensPerMin   = int.Parse(_config["Claude:TokensPerMin"] ?? "900");
        var duration       = request.DurationMinutes > 0 ? request.DurationMinutes : 6;

        // Claude's `max_tokens` is a hard ceiling on the response. For an 11-minute script
        // in an Indic language (≈3-4 tokens per word in UTF-8), 4096 truncates to ~250 words.
        // Scale with duration so long scripts aren't clipped. Non-English script uses ~1.4×.
        var langMultiplier = request.PrimaryLanguage == Language.English ? 1.0 : 1.4;
        var maxTokens = Math.Max(baseMaxTokens, (int)Math.Ceiling(duration * tokensPerMin * langMultiplier));

        _logger.LogInformation(
            "Generating script. Topic={Topic} Niche={Niche} Model={Model} Language={Lang} Duration={Min}m MaxTokens={Tokens}",
            request.Topic, request.Niche, model, request.PrimaryLanguage, duration, maxTokens);

        var systemPrompt = BuildSystemPrompt(request);
        var userPrompt   = BuildUserPrompt(request);

        var body = new ClaudeRequest
        {
            Model     = model,
            MaxTokens = maxTokens,
            System    = systemPrompt,
            Messages  = [new ClaudeMessage { Role = "user", Content = userPrompt }]
        };

        var client = _http.CreateClient(ClientName);
        var json   = JsonSerializer.Serialize(body, OutOpts);
        var resp   = await client.PostAsync("/v1/messages",
            new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json")), ct);

        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync(ct);
            _logger.LogError("Claude API error {Status}: {Body}", (int)resp.StatusCode, err);
            throw new InvalidOperationException($"Claude API returned {(int)resp.StatusCode}: {err}");
        }

        var raw = await resp.Content.ReadAsStringAsync(ct);
        var apiResp = JsonSerializer.Deserialize<ClaudeResponse>(raw, InOpts)
            ?? throw new InvalidOperationException("Empty Claude response.");

        var text = apiResp.Content?.FirstOrDefault(c => c.Type == "text")?.Text
            ?? throw new InvalidOperationException("No text in Claude response.");

        return ParseScript(text, jobId, request);
    }

    // ── Prompts ───────────────────────────────────────────────────────────────

    public static string BuildSystemPrompt(CreateJobRequest req)
    {
        var nicheContext = NicheConstants.NicheExpertContext.TryGetValue(req.Niche, out var ctx) ? ctx : req.Niche.ToString();
        var hashtags     = NicheConstants.NicheHashtags.TryGetValue(req.Niche, out var tags)
                           ? string.Join(", ", tags)
                           : string.Empty;
        var duration    = req.DurationMinutes > 0 ? req.DurationMinutes : 6;
        var durationText = duration == 1 ? "1 minute" : $"{duration} minutes";

        return $$"""
            You are a world-class YouTube content creator and scholar with deep expertise in:
            {{nicheContext}}

            Your audience is YouTube viewers across Bharat (India) and the world. Your scripts must be:
            • ACCURATE — rigorous, cite shlokas, sources, or facts where appropriate.
            • ENGAGING — powerful hook, storytelling, rhetorical questions, vivid examples.
            • RESPECTFUL — honour every tradition, community, and regional identity.
            • EDUCATIONAL — build genuine understanding, not surface-level content.
            • SEO-OPTIMISED — titles, descriptions, and tags that maximise YouTube discoverability.

            Suggested hashtags for this niche: {{hashtags}}

            ═══ MANDATORY RESPONSE FORMAT ═══

            OUTPUT EXACTLY TWO SECTIONS — do not add any text before or after.

            SECTION 1 — One line of valid JSON (no internal line breaks) with these exact keys:
            {"title":"...","description":"...","tags":["tag1","tag2"],"thumbnail_text":"...","seo_keywords":["kw1","kw2"],"duration_estimate":"{durationText}"}

            SECTION 2 — On the very next line, the separator exactly as:
            ---NARRATION---

            SECTION 3 — After the separator, the full narration as plain text using section markers:
            [HOOK] — Opening 15-20 seconds. Start with a provocative question or stunning fact.
            [INTRO] — Introduce the topic and what viewers will learn.
            [SECTION_1] — First major point with examples.
            [SECTION_2] — Second major point or story.
            [SECTION_3] — Third major point or deeper insight.
            [CONCLUSION] — Summarise the key lesson.
            [CTA] — Call to action: like, comment, subscribe, share.

            Target: {durationText} at a natural speaking pace.
            ════════════════════════════════
            """;
    }

    public static string BuildUserPrompt(CreateJobRequest req)
    {
        var langName = req.PrimaryLanguage switch
        {
            Language.Hindi     => "Hindi (हिन्दी, in Devanagari script)",
            Language.Telugu    => "Telugu (తెలుగు, in Telugu script)",
            Language.Tamil     => "Tamil (தமிழ், in Tamil script)",
            Language.Kannada   => "Kannada (ಕನ್ನಡ, in Kannada script)",
            Language.Malayalam => "Malayalam (മലയാളം, in Malayalam script)",
            Language.Bengali   => "Bengali (বাংলা, in Bengali script)",
            Language.Marathi   => "Marathi (मराठी, in Devanagari script)",
            Language.Gujarati  => "Gujarati (ગુજરાતી, in Gujarati script)",
            Language.Punjabi   => "Punjabi (ਪੰਜਾਬੀ, in Gurmukhi script)",
            Language.Odia      => "Odia (ଓଡ଼ିଆ, in Odia script)",
            _                  => "English"
        };

        // For non-English, metadata stays English for YouTube SEO but narration is native.
        var metaLine = req.PrimaryLanguage == Language.English
            ? "Write both the JSON metadata AND the full narration in English."
            : $"Write the JSON metadata (title, description, tags, thumbnail_text, seo_keywords) in English for YouTube SEO, but write the full NARRATION (every [HOOK]/[INTRO]/[SECTION_*]/[CONCLUSION]/[CTA] block) entirely in {langName}. Keep the section markers in English/brackets exactly as specified.";

        // Natural YouTube narration runs ~150 wpm in English. Indic-language narration often
        // reads slower (~130 wpm) because of conjunct clusters, so set a duration-proportional
        // target with a ±10% tolerance band.
        var duration    = req.DurationMinutes > 0 ? req.DurationMinutes : 6;
        var wordsPerMin = req.PrimaryLanguage == Language.English ? 150 : 130;
        var targetWords = duration * wordsPerMin;
        var minWords    = (int)Math.Round(targetWords * 0.9);
        var maxWords    = (int)Math.Round(targetWords * 1.15);

        // Per-section budgets — LLMs (especially gpt-4o/mini) tend to stop early on vague
        // "write ~N words" instructions. Decomposing the total into named sections forces
        // the model to keep writing substantive content for each block.
        int hookWords    = Math.Max(40,  (int)Math.Round(targetWords * 0.04));
        int introWords   = Math.Max(80,  (int)Math.Round(targetWords * 0.08));
        int sectionWords = Math.Max(150, (int)Math.Round(targetWords * 0.24));
        int concWords    = Math.Max(60,  (int)Math.Round(targetWords * 0.08));
        int ctaWords     = Math.Max(30,  (int)Math.Round(targetWords * 0.04));

        return $$"""
        Create a YouTube script for the following:

        Topic:      {{req.Topic}}
        Niche:      {{req.Niche}}
        Tone/style: {{req.ToneStyle}}
        Duration:   {{duration}} minutes
        Language:   {{langName}}

        {{metaLine}}

        ⚠ LENGTH REQUIREMENT — CRITICAL, NON-NEGOTIABLE
        Total NARRATION target ≈ {{targetWords}} words ({{duration}} minutes at ~{{wordsPerMin}} wpm).
        Acceptable range: {{minWords}}–{{maxWords}} words. Scripts shorter than {{minWords}} words
        will be REJECTED and regenerated — you will waste compute.

        Per-section word budgets (counted on the narration text only, excluding markers):
          • [HOOK]        ≈ {{hookWords}} words
          • [INTRO]       ≈ {{introWords}} words
          • [SECTION_1]   ≈ {{sectionWords}} words — must include a concrete story / example / citation
          • [SECTION_2]   ≈ {{sectionWords}} words — different angle or deeper insight, not a rehash
          • [SECTION_3]   ≈ {{sectionWords}} words — third distinct point with vivid detail
          • [CONCLUSION]  ≈ {{concWords}} words
          • [CTA]         ≈ {{ctaWords}} words

        STOPPING RULE: Do NOT emit [CTA] until you have written at least {{minWords}} words of
        narration across all prior sections. If a section is running short, extend it with a
        real anecdote, shloka/quote, historical example, or concrete scenario — do NOT pad
        with filler phrases or repetition.

        Follow the MANDATORY RESPONSE FORMAT exactly.
        """;
    }

    // ── Parser ────────────────────────────────────────────────────────────────

    public static Script ParseScript(string rawText, Guid jobId, CreateJobRequest req, ILogger logger = null)
    {
        var sepIdx = rawText.IndexOf(NarrationSep, StringComparison.Ordinal);

        string metaRaw, narration;
        if (sepIdx >= 0)
        {
            metaRaw   = rawText[..sepIdx].Trim();
            narration = rawText[(sepIdx + NarrationSep.Length)..].Trim();
        }
        else
        {
            logger?.LogWarning("Narration separator missing — treating full text as narration.");
            metaRaw   = string.Empty;
            narration = rawText.Trim();
        }

        var metaJson = StripFences(metaRaw).Trim();
        ScriptMeta meta = new();
        if (!string.IsNullOrWhiteSpace(metaJson))
        {
            try   { meta = JsonSerializer.Deserialize<ScriptMeta>(metaJson, InOpts) ?? new(); }
            catch (JsonException ex)
            {
                logger?.LogWarning(ex, "Could not parse script metadata JSON: {Raw}",
                    metaJson[..Math.Min(300, metaJson.Length)]);
            }
        }

        return new Script
        {
            JobId            = jobId,
            Title            = meta.Title,
            Description      = meta.Description,
            Tags             = meta.Tags ?? [],
            ThumbnailText    = meta.ThumbnailText,
            SEOKeywords      = meta.SeoKeywords ?? [],
            DurationEstimate = meta.DurationEstimate,
            NarrationText    = narration
        };
    }

    private static string StripFences(string text)
    {
        var m = Regex.Match(text, @"```(?:json)?\s*([\s\S]*?)```", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : text;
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

    private sealed class ScriptMeta
    {
        [JsonPropertyName("title")]             public string       Title            { get; set; } = "";
        [JsonPropertyName("description")]       public string       Description      { get; set; } = "";
        [JsonPropertyName("tags")]              public List<string>? Tags            { get; set; }
        [JsonPropertyName("thumbnail_text")]    public string       ThumbnailText    { get; set; } = "";
        [JsonPropertyName("seo_keywords")]      public List<string>? SeoKeywords     { get; set; }
        [JsonPropertyName("duration_estimate")] public string       DurationEstimate { get; set; } = "";
    }
}
