// Cinema OS A.1 (KAN-15) — Multi-speaker controller endpoint.

using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models;
using VoiceService.Services;
using VoiceService.Services.Providers;

namespace VoiceService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/voice")]
public class MultiSpeakerVoiceController : ControllerBase
{
    private readonly MultiSpeakerSynthesizer _synth;
    private readonly IVoiceProviderRegistry _providers;
    private readonly ILogger<MultiSpeakerVoiceController> _log;

    public MultiSpeakerVoiceController(
        MultiSpeakerSynthesizer synth,
        IVoiceProviderRegistry providers,
        ILogger<MultiSpeakerVoiceController> log)
    {
        _synth = synth;
        _providers = providers;
        _log = log;
    }

    /// <summary>List registered voice providers (for UX dropdown population).</summary>
    [HttpGet("providers")]
    public IActionResult ListProviders()
    {
        var payload = _providers.All.Select(p => new
        {
            id = p.Id,
            displayName = p.DisplayName,
            isAvailable = p.IsAvailable,
            voices = p.ListVoices()
        });
        return Ok(ApiResponse<object>.Ok(payload));
    }

    /// <summary>
    /// Render a multi-speaker dialogue script. Body shape:
    /// {
    ///   "jobId": "guid",
    ///   "script": "Lead: ...\nCompanion: ...\n",
    ///   "speakerMap": { "Lead": { "providerId":"sarvam","voiceId":"abhilash","language":"en-IN" }, ... },
    ///   "default": { "providerId":"sarvam","voiceId":"arya","language":"en-IN" },
    ///   "crossfadeMs": 80
    /// }
    /// </summary>
    [HttpPost("multi-speaker")]
    public async Task<IActionResult> Synthesize(
        [FromBody] MultiSpeakerRequestDto body, CancellationToken ct)
    {
        if (body is null) return BadRequest(ApiResponse<object>.Fail("Body required."));
        if (string.IsNullOrWhiteSpace(body.Script))
            return BadRequest(ApiResponse<object>.Fail("Script required."));
        if (body.Default is null)
            return BadRequest(ApiResponse<object>.Fail("Default mapping required."));

        try
        {
            var rq = new MultiSpeakerSynthesisRequest(
                JobId: body.JobId == Guid.Empty ? Guid.NewGuid() : body.JobId,
                Script: body.Script,
                SpeakerMap: (body.SpeakerMap ?? new())
                    .ToDictionary(
                        kv => kv.Key,
                        kv => new SpeakerVoiceMapping(kv.Value.ProviderId, kv.Value.VoiceId, kv.Value.Language),
                        StringComparer.OrdinalIgnoreCase),
                DefaultMapping: new SpeakerVoiceMapping(
                    body.Default.ProviderId, body.Default.VoiceId, body.Default.Language),
                CrossfadeMs: body.CrossfadeMs ?? 80,
                DefaultSpeaker: body.DefaultSpeaker ?? "Narrator");

            var result = await _synth.SynthesizeAsync(rq, ct).ConfigureAwait(false);
            return Ok(ApiResponse<MultiSpeakerSynthesisResult>.Ok(result));
        }
        catch (KeyNotFoundException knf)
        {
            _log.LogWarning(knf, "Multi-speaker synth: provider not found.");
            return BadRequest(ApiResponse<object>.Fail(knf.Message));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Multi-speaker synth failed.");
            return StatusCode(500, ApiResponse<object>.Fail(ex.Message));
        }
    }

    public sealed record MultiSpeakerRequestDto(
        Guid JobId,
        string Script,
        Dictionary<string, SpeakerMappingDto>? SpeakerMap,
        SpeakerMappingDto Default,
        int? CrossfadeMs,
        string? DefaultSpeaker);

    public sealed record SpeakerMappingDto(
        string ProviderId,
        string VoiceId,
        string Language);
}
