// Cinema OS A.1 (KAN-15) — IndicTtsVoiceProvider.
// HTTP client to the IndicTtsService Python sidecar (AI4Bharat Indic-Parler-TTS).
// Sidecar contract:
//   GET  /voices                   -> [{ id, displayName, language, gender, characterHint? }, ...]
//   POST /synthesize               -> { wav_base64, sample_rate, duration_sec }
//                                     body: { voice_id, text, language, speaking_rate, pitch }
// Availability is probed at startup via /healthz; if the sidecar is down the provider
// returns IsAvailable=false and SynthesizeAsync throws — this is the honest behaviour.

using System.Net.Http.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Voice;

namespace VoiceService.Services.Providers;

public sealed class IndicTtsVoiceProvider : IVoiceProvider, IDisposable
{
    public const string ClientName = "IndicTts";

    private readonly IHttpClientFactory _http;
    private readonly ILogger<IndicTtsVoiceProvider> _log;
    private readonly Lazy<Task<IReadOnlyList<VoiceDescriptor>>> _voicesCache;
    private readonly SemaphoreSlim _availabilityGate = new(1, 1);
    private bool? _availabilityProbed;
    private bool _isAvailable;

    public IndicTtsVoiceProvider(IHttpClientFactory http, ILogger<IndicTtsVoiceProvider> log)
    {
        _http = http;
        _log = log;
        _voicesCache = new Lazy<Task<IReadOnlyList<VoiceDescriptor>>>(LoadVoicesAsync);
    }

    public string Id => "indic-tts";
    public string DisplayName => "AI4Bharat Indic-TTS (local GPU)";

    public bool IsAvailable
    {
        get
        {
            // Synchronous accessor — probe lazily; first call may block briefly.
            if (_availabilityProbed == true) return _isAvailable;
            _availabilityGate.Wait();
            try
            {
                if (_availabilityProbed == true) return _isAvailable;
                _isAvailable = ProbeAsync(CancellationToken.None).GetAwaiter().GetResult();
                _availabilityProbed = true;
                return _isAvailable;
            }
            finally { _availabilityGate.Release(); }
        }
    }

    public IReadOnlyList<VoiceDescriptor> ListVoices()
    {
        try { return _voicesCache.Value.GetAwaiter().GetResult(); }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "IndicTts: ListVoices failed; returning empty.");
            return Array.Empty<VoiceDescriptor>();
        }
    }

    public async Task<VoiceSynthesisResult> SynthesizeAsync(
        VoiceSynthesisRequest request, CancellationToken ct)
    {
        var client = _http.CreateClient(ClientName);
        var body = new SynthesizeBody(
            request.VoiceId,
            request.Text,
            request.Language,
            request.SpeakingRate,
            request.Pitch);

        _log.LogInformation("IndicTts: synth voice={Voice} lang={Lang} chars={Chars}",
            request.VoiceId, request.Language, request.Text.Length);

        using var resp = await client.PostAsJsonAsync("/synthesize", body, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new InvalidOperationException(
                $"IndicTts sidecar error {(int)resp.StatusCode}: {err}");
        }
        var dto = await resp.Content.ReadFromJsonAsync<SynthesizeResponse>(cancellationToken: ct)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("IndicTts sidecar returned empty body.");

        var wav = Convert.FromBase64String(dto.WavBase64);
        var duration = dto.DurationSec > 0 ? dto.DurationSec : WavInspector.GetDurationSeconds(wav);
        return new VoiceSynthesisResult(wav, duration, Id, request.VoiceId);
    }

    private async Task<bool> ProbeAsync(CancellationToken ct)
    {
        try
        {
            var client = _http.CreateClient(ClientName);
            using var resp = await client.GetAsync("/healthz", ct).ConfigureAwait(false);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _log.LogInformation("IndicTts: sidecar not reachable ({Msg}). Provider disabled.", ex.Message);
            return false;
        }
    }

    private async Task<IReadOnlyList<VoiceDescriptor>> LoadVoicesAsync()
    {
        var client = _http.CreateClient(ClientName);
        try
        {
            using var resp = await client.GetAsync("/voices", CancellationToken.None).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return Array.Empty<VoiceDescriptor>();
            var raw = await resp.Content.ReadFromJsonAsync<List<VoiceDto>>().ConfigureAwait(false);
            return raw?.Select(v => new VoiceDescriptor(
                    v.Id, v.DisplayName, v.Language, v.Gender, v.CharacterHint)).ToList()
                ?? (IReadOnlyList<VoiceDescriptor>)Array.Empty<VoiceDescriptor>();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "IndicTts: voice list fetch failed.");
            return Array.Empty<VoiceDescriptor>();
        }
    }

    public void Dispose() => _availabilityGate.Dispose();

    private sealed record SynthesizeBody(
        [property: JsonPropertyName("voice_id")] string VoiceId,
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("language")] string Language,
        [property: JsonPropertyName("speaking_rate")] double SpeakingRate,
        [property: JsonPropertyName("pitch")] double Pitch);

    private sealed record SynthesizeResponse(
        [property: JsonPropertyName("wav_base64")] string WavBase64,
        [property: JsonPropertyName("sample_rate")] int SampleRate,
        [property: JsonPropertyName("duration_sec")] double DurationSec);

    private sealed record VoiceDto(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("displayName")] string DisplayName,
        [property: JsonPropertyName("language")] string Language,
        [property: JsonPropertyName("gender")] string Gender,
        [property: JsonPropertyName("characterHint")] string? CharacterHint);
}
