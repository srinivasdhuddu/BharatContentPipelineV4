// Cinema OS Phase X · M.1b.2 (KAN-21) — FirstMovie /api/voice/synth route.
//
// Single-utterance synthesis bound to one of the three locked FirstMovie
// speaker presets (krishna / arjuna / narrator). Resolves the preset →
// (provider, voiceId, language) and routes through the existing
// IVoiceProviderRegistry. Returns the WAV bytes inline base64-encoded so
// the orchestrator can persist or stream them as needed.
//
// This intentionally lives separate from the multi-speaker controller:
//   • multi-speaker is for free-form scripts with caller-supplied speaker maps;
//   • this endpoint is for the producer pipeline which works one beat at a time
//     and needs deterministic per-speaker voice ids.

using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Enums;
using SharedLibrary.Models;
using SharedLibrary.Voice;
using VoiceService.Services;
using VoiceService.Services.Providers;

namespace VoiceService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/voice")]
public sealed class FirstMovieVoiceController : ControllerBase
{
    private readonly IVoiceProviderRegistry _providers;
    private readonly SarvamVoiceService _sarvam;
    private readonly ILogger<FirstMovieVoiceController> _log;

    // KAN-34 Sarvam fallback voice map. Used when the locked indic-tts provider
    // is unavailable (e.g. gated HuggingFace repo on first bring-up). Honest
    // distinct voices per FirstMovie speaker preset using bulbul:v2 catalogue.
    private static readonly Dictionary<string, string> SarvamSpeakerMap =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["krishna"]  = "abhilash",   // male, warm/wise
            ["arjuna"]   = "hitesh",     // male, younger
            ["narrator"] = "arya",       // female narrator
        };

    public FirstMovieVoiceController(
        IVoiceProviderRegistry providers,
        SarvamVoiceService sarvam,
        ILogger<FirstMovieVoiceController> log)
    {
        _providers = providers;
        _sarvam = sarvam;
        _log = log;
    }

    /// <summary>List the three FirstMovie speaker presets in a stable order.</summary>
    [HttpGet("presets")]
    public IActionResult Presets()
        => Ok(ApiResponse<IEnumerable<FirstMovieSpeakerPreset>>.Ok(FirstMovieSpeakerPresets.All));

    /// <summary>
    /// Synthesise a single utterance with one of the locked FirstMovie speaker presets.
    ///
    /// Body: { "voiceSpeaker": "krishna" | "arjuna" | "narrator",
    ///         "text": "...", "language"?: "en-IN",
    ///         "speakingRate"?: 1.0, "pitch"?: 0.0 }
    /// </summary>
    [HttpPost("synth")]
    public async Task<IActionResult> Synth([FromBody] FirstMovieSynthDto body, CancellationToken ct)
    {
        if (body is null) return BadRequest(ApiResponse<object>.Fail("Body required."));
        if (string.IsNullOrWhiteSpace(body.VoiceSpeaker))
            return BadRequest(ApiResponse<object>.Fail("voiceSpeaker required."));
        if (string.IsNullOrWhiteSpace(body.Text))
            return BadRequest(ApiResponse<object>.Fail("text required."));

        if (!FirstMovieSpeakerPresets.TryGet(body.VoiceSpeaker, out var preset))
        {
            return BadRequest(ApiResponse<object>.Fail(
                $"Unknown voiceSpeaker '{body.VoiceSpeaker}'. " +
                $"Expected one of: {string.Join(", ", FirstMovieSpeakerPresets.Keys)}."));
        }

        // ── Honest fallback (KAN-34) ───────────────────────────────────────
        // The locked provider is indic-tts. If it's not registered or its
        // sidecar is unreachable, fall back to Sarvam with a per-speaker voice
        // map so the operator still hears three distinct voices instead of
        // silently failing. Logged at WARN so the gap is visible.
        if (!_providers.TryGet(preset.ProviderId, out var provider) || !provider.IsAvailable)
        {
            _log.LogWarning("FirstMovie /synth: provider '{ProviderId}' unavailable; falling back to Sarvam for speaker {Speaker}.",
                preset.ProviderId, preset.SpeakerKey);
            return await SynthesizeWithSarvamFallback(body, preset, ct).ConfigureAwait(false);
        }

        var rq = new VoiceSynthesisRequest(
            VoiceId:      preset.VoiceId,
            Text:         body.Text,
            Language:     string.IsNullOrWhiteSpace(body.Language) ? preset.Language : body.Language!,
            SpeakingRate: body.SpeakingRate ?? 1.0,
            Pitch:        body.Pitch ?? 0.0);

        try
        {
            var result = await provider.SynthesizeAsync(rq, ct).ConfigureAwait(false);
            var dto = new FirstMovieSynthResultDto(
                VoiceSpeaker:    preset.SpeakerKey,
                ProviderId:      result.ProviderId,
                VoiceId:         result.VoiceId,
                Language:        rq.Language,
                DurationSeconds: result.DurationSeconds,
                WavBase64:       Convert.ToBase64String(result.WavBytes));
            return Ok(ApiResponse<FirstMovieSynthResultDto>.Ok(dto));
        }
        catch (InvalidOperationException ex)
        {
            _log.LogWarning(ex, "FirstMovie /synth: provider error for {Speaker}; falling back to Sarvam.", body.VoiceSpeaker);
            return await SynthesizeWithSarvamFallback(body, preset, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "FirstMovie /synth: unexpected error for {Speaker}", body.VoiceSpeaker);
            return StatusCode(500, ApiResponse<object>.Fail(ex.Message));
        }
    }

    private async Task<IActionResult> SynthesizeWithSarvamFallback(
        FirstMovieSynthDto body, FirstMovieSpeakerPreset preset, CancellationToken ct)
    {
        var sarvamSpeaker = SarvamSpeakerMap.TryGetValue(preset.SpeakerKey, out var s) ? s : "arya";
        // Forward caller-supplied prosody so tier-aware pacing (devotional slow,
        // news brisk, etc.) actually reaches Sarvam in the fallback path.
        var pace     = (float)Math.Clamp(body.SpeakingRate ?? 1.0, 0.5, 2.0);
        var pitch    = (float)Math.Clamp(body.Pitch        ?? 0.0, -1.0, 1.0);
        var loudness = 1.5f;
        try
        {
            var bytes = await _sarvam.SynthesizeBytesAsync(
                body.Text, Language.English, sarvamSpeaker, pace, pitch, loudness, ct).ConfigureAwait(false);
            if (bytes is null || bytes.Length == 0)
                return StatusCode(503, ApiResponse<object>.Fail(
                    $"Sarvam fallback produced no audio for speaker '{preset.SpeakerKey}'."));

            var dto = new FirstMovieSynthResultDto(
                VoiceSpeaker:    preset.SpeakerKey,
                ProviderId:      "sarvam-fallback",
                VoiceId:         sarvamSpeaker,
                Language:        "en-IN",
                DurationSeconds: 0.0,
                WavBase64:       Convert.ToBase64String(bytes));
            return Ok(ApiResponse<FirstMovieSynthResultDto>.Ok(dto));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "FirstMovie /synth: Sarvam fallback failed for {Speaker}", preset.SpeakerKey);
            return StatusCode(503, ApiResponse<object>.Fail($"Sarvam fallback error: {ex.Message}"));
        }
    }

    public sealed record FirstMovieSynthDto(
        string VoiceSpeaker,
        string Text,
        string? Language = null,
        double? SpeakingRate = null,
        double? Pitch = null);

    public sealed record FirstMovieSynthResultDto(
        string VoiceSpeaker,
        string ProviderId,
        string VoiceId,
        string Language,
        double DurationSeconds,
        string WavBase64);
}
