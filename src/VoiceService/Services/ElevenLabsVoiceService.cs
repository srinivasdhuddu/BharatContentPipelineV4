using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Constants;
using SharedLibrary.Enums;
using SharedLibrary.Models;

namespace VoiceService.Services;

/// <summary>
/// Generates AI voiceovers via ElevenLabs multilingual_v2 model. // LAW-6-FALLBACK-OK
/// Voice IDs are configured per-language in appsettings.json (ElevenLabs:VoiceIds section). // LAW-6-FALLBACK-OK
/// Default voice IDs are multilingual voices that work for all Indian languages.
/// </summary>
public class ElevenLabsVoiceService : IVoiceService
{
    private const string ClientName = "ElevenLabs"; // LAW-6-FALLBACK-OK

    // Default voice IDs — replace with purchased or cloned voices for best results
    // These are ElevenLabs built-in multilingual voices // LAW-6-FALLBACK-OK
    private static readonly IReadOnlyDictionary<Language, string> DefaultVoiceIds =
        new Dictionary<Language, string>
        {
            { Language.English,   "pNInz6obpgDQGcFmaJgB" }, // Adam — neutral male
            { Language.Hindi,     "pNInz6obpgDQGcFmaJgB" }, // Adam (multilingual)
            { Language.Telugu,    "pNInz6obpgDQGcFmaJgB" },
            { Language.Tamil,     "pNInz6obpgDQGcFmaJgB" },
            { Language.Kannada,   "pNInz6obpgDQGcFmaJgB" },
            { Language.Malayalam, "pNInz6obpgDQGcFmaJgB" },
            { Language.Bengali,   "pNInz6obpgDQGcFmaJgB" },
            { Language.Marathi,   "pNInz6obpgDQGcFmaJgB" },
            { Language.Gujarati,  "pNInz6obpgDQGcFmaJgB" },
            { Language.Punjabi,   "pNInz6obpgDQGcFmaJgB" },
            { Language.Odia,      "pNInz6obpgDQGcFmaJgB" }
        };

    private static readonly JsonSerializerOptions OutOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private readonly IHttpClientFactory _http;
    private readonly IConfiguration     _config;
    private readonly ILogger<ElevenLabsVoiceService> _logger;

    public ElevenLabsVoiceService(IHttpClientFactory http, IConfiguration config,
                                  ILogger<ElevenLabsVoiceService> logger)
    {
        _http   = http;
        _config = config;
        _logger = logger;
    }

    public async Task<string> SynthesiseAsync(LanguageVariant variant, CancellationToken ct = default)
    {
        var voiceId = GetVoiceId(variant.Language);
        var model   = _config["ElevenLabs:Model"] ?? "eleven_multilingual_v2"; // LAW-6-FALLBACK-OK
        var langCode = LanguageConstants.ElevenLabsLanguageCodes[variant.Language];

        _logger.LogInformation("ElevenLabs TTS. Language={Lang} VoiceId={VoiceId} Model={Model}", // LAW-6-FALLBACK-OK
            variant.Language, voiceId, model);

        // Strip section markers before TTS — we want clean narration only
        var cleanText = StripSectionMarkers(variant.TranslatedNarration);

        var requestBody = new TtsRequest
        {
            Text    = cleanText,
            ModelId = model,
            VoiceSettings = new VoiceSettings
            {
                Stability       = 0.5f,
                SimilarityBoost = 0.75f,
                Style           = 0.3f,
                UseSpeakerBoost = true
            },
            LanguageCode = langCode
        };

        var json   = JsonSerializer.Serialize(requestBody, OutOpts);
        var client = _http.CreateClient(ClientName);

        var response = await client.PostAsync(
            $"/v1/text-to-speech/{voiceId}",
            new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json")),
            ct);

        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException(
                $"ElevenLabs TTS error {(int)response.StatusCode}: {err}"); // LAW-6-FALLBACK-OK
        }

        // Save to disk
        var outputDir = _config["Voice:OutputPath"] ?? Path.Combine(Path.GetTempPath(), "bharat_audio");
        Directory.CreateDirectory(outputDir);

        var fileName = $"{variant.JobId}_{variant.Language}.mp3";
        var filePath = Path.Combine(outputDir, fileName);

        await using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write);
        await response.Content.CopyToAsync(fs, ct);

        _logger.LogInformation("Audio saved: {Path}", filePath);
        return filePath;
    }

    private string GetVoiceId(Language language)
    {
        // Check appsettings first, fall back to defaults
        var configured = _config[$"ElevenLabs:VoiceIds:{language}"]; // LAW-6-FALLBACK-OK
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        return DefaultVoiceIds.TryGetValue(language, out var id) ? id : DefaultVoiceIds[Language.English];
    }

    private static string StripSectionMarkers(string text)
    {
        // Remove markers like [HOOK], [INTRO], [SECTION_1] etc.
        var markers = new[] { "[HOOK]", "[INTRO]", "[SECTION_1]", "[SECTION_2]", "[SECTION_3]",
                              "[CONCLUSION]", "[CTA]" };
        foreach (var m in markers)
            text = text.Replace(m, string.Empty);
        return text.Trim();
    }

    // ── DTOs ──────────────────────────────────────────────────────────────────

    private sealed class TtsRequest
    {
        [JsonPropertyName("text")]          public string Text    { get; set; } = "";
        [JsonPropertyName("model_id")]      public string ModelId { get; set; } = "";
        [JsonPropertyName("voice_settings")] public VoiceSettings VoiceSettings { get; set; } = new();
        [JsonPropertyName("language_code")] public string LanguageCode { get; set; } = "";
    }

    private sealed class VoiceSettings
    {
        [JsonPropertyName("stability")]        public float Stability       { get; set; }
        [JsonPropertyName("similarity_boost")] public float SimilarityBoost { get; set; }
        [JsonPropertyName("style")]            public float Style           { get; set; }
        [JsonPropertyName("use_speaker_boost")] public bool UseSpeakerBoost { get; set; }
    }
}
