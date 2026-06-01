using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Constants;
using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;

namespace VoiceService.Services;

/// <summary>
/// Generates AI voiceovers via Sarvam AI TTS API.
/// Supports all 10 Indian languages with native voices.
/// API docs: https://docs.sarvam.ai/api-reference-docs/text-to-speech
/// </summary>
public class SarvamVoiceService : IVoiceService
{
    private const string ClientName = "SarvamAI";

    // Sarvam AI speaker IDs for Indian languages
    // bulbul:v2 speakers: anushka, abhilash, manisha, vidya, arya, karun, hitesh
    // bulbul:v3 speakers: more options available
    private static readonly IReadOnlyDictionary<Language, string> DefaultSpeakers =
        new Dictionary<Language, string>
        {
            { Language.English,   "arya" },      // Female narrator
            { Language.Hindi,     "anushka" },   // Hindi female
            { Language.Telugu,    "vidya" },     // Telugu female
            { Language.Tamil,     "manisha" },   // Tamil female
            { Language.Kannada,   "arya" },      // Kannada female
            { Language.Malayalam, "vidya" },     // Malayalam female
            { Language.Bengali,   "anushka" },   // Bengali female
            { Language.Marathi,   "manisha" },   // Marathi female
            { Language.Gujarati,  "arya" },      // Gujarati female
            { Language.Punjabi,   "anushka" },   // Punjabi female
            { Language.Odia,      "manisha" }    // Odia female
        };

    // Sarvam language codes
    // Sarvam TTS language codes - uses "od-IN" for Odia (not "or-IN")
    private static readonly IReadOnlyDictionary<Language, string> LanguageCodes =
        new Dictionary<Language, string>
        {
            { Language.English,   "en-IN" },
            { Language.Hindi,     "hi-IN" },
            { Language.Telugu,    "te-IN" },
            { Language.Tamil,     "ta-IN" },
            { Language.Kannada,   "kn-IN" },
            { Language.Malayalam, "ml-IN" },
            { Language.Bengali,   "bn-IN" },
            { Language.Marathi,   "mr-IN" },
            { Language.Gujarati,  "gu-IN" },
            { Language.Punjabi,   "pa-IN" },
            { Language.Odia,      "od-IN" }  // Sarvam uses "od" not "or" for Odia
        };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IHttpClientFactory _http;
    private readonly IConfiguration _config;
    private readonly ILogger<SarvamVoiceService> _logger;
    private readonly ICostMeter? _meter;

    public SarvamVoiceService(IHttpClientFactory http, IConfiguration config,
                              ILogger<SarvamVoiceService> logger,
                              ICostMeter? meter = null)
    {
        _http = http;
        _config = config;
        _logger = logger;
        _meter = meter;
    }

    /// <summary>
    /// A.1 (KAN-15) — Raw-bytes synth used by <c>SarvamVoiceProvider</c> from the
    /// multi-speaker pipeline. Strips section markers, chunks (Sarvam 500-char limit),
    /// synthesizes each chunk, combines the WAVs, and returns bytes. Does NOT write
    /// to disk and does NOT record cost (caller is responsible — the multi-speaker
    /// orchestrator records cost once across all speakers).
    /// </summary>
    /// <param name="text">Plain narration. Section markers (e.g. [HOOK]) are stripped.</param>
    /// <param name="language">Target language; resolves Sarvam language code.</param>
    /// <param name="speakerOverride">Optional Sarvam speaker id (e.g. "arya", "abhilash").
    /// Null = use language default from config.</param>
    public async Task<byte[]> SynthesizeBytesAsync(
        string text,
        Language language,
        string? speakerOverride,
        CancellationToken ct = default)
        => await SynthesizeBytesAsync(text, language, speakerOverride, pace: 1.0f, pitch: 0f, loudness: 1.5f, ct).ConfigureAwait(false);

    /// <summary>
    /// Tier-aware overload: lets callers (e.g. the pilot product /api/voice/synth) tune
    /// pace/pitch/loudness per category — e.g. devotional reads slow &amp; warm,
    /// news reads brisk &amp; even, motivational sits in between with grit.
    /// </summary>
    public async Task<byte[]> SynthesizeBytesAsync(
        string text,
        Language language,
        string? speakerOverride,
        float pace,
        float pitch,
        float loudness,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Text is required.", nameof(text));

        var speaker = !string.IsNullOrWhiteSpace(speakerOverride)
            ? speakerOverride!
            : GetSpeaker(language);
        var langCode = GetLanguageCode(language);
        var model = _config["Sarvam:Model"] ?? "bulbul:v2";

        var cleanText = StripSectionMarkers(text);
        var chunks = ChunkText(cleanText, 450);
        var audioChunks = new List<byte[]>(chunks.Count);
        foreach (var chunk in chunks)
        {
            audioChunks.Add(await SynthesizeChunkAsync(chunk, langCode, speaker, model, pace, pitch, loudness, ct)
                .ConfigureAwait(false));
        }
        return CombineAudioChunks(audioChunks);
    }

    public async Task<string> SynthesiseAsync(LanguageVariant variant, CancellationToken ct = default)
    {
        var speaker = GetSpeaker(variant.Language);
        var langCode = GetLanguageCode(variant.Language);
        var model = _config["Sarvam:Model"] ?? "bulbul:v2";

        _logger.LogInformation("Sarvam TTS. Language={Lang} Speaker={Speaker} Model={Model}",
            variant.Language, speaker, model);

        // Strip section markers before TTS — we want clean narration only
        var cleanText = StripSectionMarkers(variant.TranslatedNarration);

        // Sarvam has a 500 character limit per request, so we need to chunk
        var chunks = ChunkText(cleanText, 450);
        var audioChunks = new List<byte[]>();
        var totalBilledChars = 0;

        foreach (var chunk in chunks)
        {
            var audioData = await SynthesizeChunkAsync(chunk, langCode, speaker, model, ct);
            audioChunks.Add(audioData);
            totalBilledChars += chunk.Length;
        }

        // Combine audio chunks and save to disk
        var combinedAudio = CombineAudioChunks(audioChunks);
        
        var outputDir = _config["Voice:OutputPath"] ?? Path.Combine(Path.GetTempPath(), "bharat_audio");
        Directory.CreateDirectory(outputDir);

        var fileName = $"{variant.JobId}_{variant.Language}.wav";
        var filePath = Path.Combine(outputDir, fileName);

        await File.WriteAllBytesAsync(filePath, combinedAudio, ct);

        _logger.LogInformation("Audio saved: {Path} ({Size} bytes)", filePath, combinedAudio.Length);

        // ── COST.Bridge — record Sarvam TTS billing event ────────────────
        // Sarvam bills per character; we sum chunks (post-section-marker-strip)
        // for a faithful billed-character count. Best-effort: meter failure
        // never breaks audio synthesis.
        if (_meter is not null && totalBilledChars > 0)
        {
            try
            {
                await _meter.RecordAsync(
                    eventId: Guid.NewGuid(),
                    jobId: variant.JobId,
                    language: variant.Language,
                    stage: PipelineStage.Voice,
                    category: CostCategory.Voice,
                    serviceName: "VoiceService",
                    operation: "sarvam.tts",
                    units: totalBilledChars,
                    unitType: CostUnits.Characters,
                    ct: ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "COST.Bridge: meter.RecordAsync failed for Job {JobId}; voice flow continues.", variant.JobId);
            }
        }

        return filePath;
    }

    private async Task<byte[]> SynthesizeChunkAsync(string text, string langCode, string speaker, 
        string model, CancellationToken ct)
        => await SynthesizeChunkAsync(text, langCode, speaker, model, 1.0f, 0f, 1.5f, ct).ConfigureAwait(false);

    private async Task<byte[]> SynthesizeChunkAsync(string text, string langCode, string speaker, 
        string model, float pace, float pitch, float loudness, CancellationToken ct)
    {
        var requestBody = new SarvamTtsRequest
        {
            Inputs = [text],
            TargetLanguageCode = langCode,
            Speaker = speaker,
            Model = model,
            Pitch = pitch,
            Pace = pace,
            Loudness = loudness,
            SpeechSampleRate = 22050,
            EnablePreprocessing = true
        };

        var json = JsonSerializer.Serialize(requestBody, JsonOptions);
        _logger.LogDebug("Sarvam request: {Json}", json);

        var client = _http.CreateClient(ClientName);

        var response = await client.PostAsync(
            "/text-to-speech",
            new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json")),
            ct);

        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(ct);
            _logger.LogError("Sarvam TTS error {Status}: {Error}", (int)response.StatusCode, err);
            throw new InvalidOperationException(
                $"Sarvam TTS error {(int)response.StatusCode}: {err}");
        }

        // Sarvam returns JSON with base64-encoded audio
        var responseJson = await response.Content.ReadAsStringAsync(ct);
        var result = JsonSerializer.Deserialize<SarvamTtsResponse>(responseJson, 
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (result?.Audios == null || result.Audios.Count == 0)
        {
            throw new InvalidOperationException("Sarvam TTS returned no audio data");
        }

        // Decode base64 audio
        return Convert.FromBase64String(result.Audios[0]);
    }

    private string GetSpeaker(Language language)
    {
        var configured = _config[$"Sarvam:Speakers:{language}"];
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        return DefaultSpeakers.TryGetValue(language, out var speaker) 
            ? speaker 
            : DefaultSpeakers[Language.Hindi];
    }

    private static string GetLanguageCode(Language language)
    {
        return LanguageCodes.TryGetValue(language, out var code) 
            ? code 
            : "hi-IN";
    }

    private static string StripSectionMarkers(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        
        var markers = new[] { "[HOOK]", "[INTRO]", "[SECTION_1]", "[SECTION_2]", "[SECTION_3]",
                              "[CONCLUSION]", "[CTA]", "—" };
        foreach (var m in markers)
            text = text.Replace(m, " ");
        
        // Clean up multiple spaces
        while (text.Contains("  "))
            text = text.Replace("  ", " ");
            
        return text.Trim();
    }

    private static List<string> ChunkText(string text, int maxChars)
    {
        var chunks = new List<string>();
        
        if (text.Length <= maxChars)
        {
            chunks.Add(text);
            return chunks;
        }

        // Split by sentences to avoid breaking words
        var sentences = text.Split(new[] { ". ", "। ", "? ", "! " }, StringSplitOptions.RemoveEmptyEntries);
        var currentChunk = new StringBuilder();

        foreach (var sentence in sentences)
        {
            if (currentChunk.Length + sentence.Length + 2 > maxChars)
            {
                if (currentChunk.Length > 0)
                {
                    chunks.Add(currentChunk.ToString().Trim());
                    currentChunk.Clear();
                }
            }
            currentChunk.Append(sentence);
            currentChunk.Append(". ");
        }

        if (currentChunk.Length > 0)
        {
            chunks.Add(currentChunk.ToString().Trim());
        }

        return chunks;
    }

    /// <summary>
    /// Properly combines multiple WAV audio chunks into a single WAV file.
    /// WAV files have a 44-byte header that must be handled correctly.
    /// </summary>
    private static byte[] CombineAudioChunks(List<byte[]> chunks)
    {
        if (chunks.Count == 0)
            return Array.Empty<byte>();
            
        if (chunks.Count == 1)
            return chunks[0];

        // WAV header is 44 bytes
        const int WavHeaderSize = 44;
        
        // Calculate total data size (excluding headers from all but first chunk)
        var totalDataSize = chunks[0].Length - WavHeaderSize;
        for (int i = 1; i < chunks.Count; i++)
        {
            if (chunks[i].Length > WavHeaderSize)
                totalDataSize += chunks[i].Length - WavHeaderSize;
        }

        // Create result buffer: header from first chunk + all audio data
        using var ms = new MemoryStream();
        
        // Write first chunk entirely (with header)
        ms.Write(chunks[0], 0, chunks[0].Length);
        
        // Write remaining chunks without their headers
        for (int i = 1; i < chunks.Count; i++)
        {
            if (chunks[i].Length > WavHeaderSize)
            {
                ms.Write(chunks[i], WavHeaderSize, chunks[i].Length - WavHeaderSize);
            }
        }

        var result = ms.ToArray();
        
        // Update the WAV header with correct sizes
        // Bytes 4-7: File size - 8 (ChunkSize)
        var fileSize = result.Length - 8;
        result[4] = (byte)(fileSize & 0xFF);
        result[5] = (byte)((fileSize >> 8) & 0xFF);
        result[6] = (byte)((fileSize >> 16) & 0xFF);
        result[7] = (byte)((fileSize >> 24) & 0xFF);
        
        // Bytes 40-43: Data size (Subchunk2Size)
        var dataSize = result.Length - WavHeaderSize;
        result[40] = (byte)(dataSize & 0xFF);
        result[41] = (byte)((dataSize >> 8) & 0xFF);
        result[42] = (byte)((dataSize >> 16) & 0xFF);
        result[43] = (byte)((dataSize >> 24) & 0xFF);

        return result;
    }

    // ── DTOs ──────────────────────────────────────────────────────────────────

    private sealed class SarvamTtsRequest
    {
        [JsonPropertyName("inputs")]
        public List<string> Inputs { get; set; } = [];

        [JsonPropertyName("target_language_code")]
        public string TargetLanguageCode { get; set; } = "";

        [JsonPropertyName("speaker")]
        public string Speaker { get; set; } = "";

        [JsonPropertyName("model")]
        public string Model { get; set; } = "";

        [JsonPropertyName("pitch")]
        public float Pitch { get; set; }

        [JsonPropertyName("pace")]
        public float Pace { get; set; }

        [JsonPropertyName("loudness")]
        public float Loudness { get; set; }

        [JsonPropertyName("speech_sample_rate")]
        public int SpeechSampleRate { get; set; }

        [JsonPropertyName("enable_preprocessing")]
        public bool EnablePreprocessing { get; set; }
    }

    private sealed class SarvamTtsResponse
    {
        [JsonPropertyName("audios")]
        public List<string> Audios { get; set; } = [];
    }
}
