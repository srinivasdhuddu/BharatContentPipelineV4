// Cinema OS A.7 (KAN-13) — LipSync controller (CinematicRenderService facade).
//
// REST surface:
//   POST /api/lipsync/visemes      -> Rhubarb mouth cues for an audio file
//   POST /api/lipsync/2d           -> talking-portrait MP4 (LivePortrait/SadTalker)
//   POST /api/lipsync/3d           -> animated.blend (+ optional MP4) for a rigged char
//   POST /api/lipsync/drift-check  -> A/V drift in ms (+/− 100 ms gate)
//
// All bodies + responses use SharedLibrary.LipSync records.

using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using CinematicRenderService.Services.LipSync;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.LipSync;

namespace CinematicRenderService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/lipsync")]
public sealed class LipSyncController : ControllerBase
{
    private readonly ILipSyncClient _client;
    private readonly ILogger<LipSyncController> _log;

    public LipSyncController(ILipSyncClient client, ILogger<LipSyncController> log)
    {
        _client = client;
        _log    = log;
    }

    [HttpGet("health")]
    public async Task<IActionResult> Health(CancellationToken ct)
        => Ok(new { ok = await _client.IsHealthyAsync(ct).ConfigureAwait(false) });

    [HttpPost("visemes")]
    public async Task<IActionResult> Visemes([FromBody] VisemesRequest body, CancellationToken ct)
    {
        if (body is null || string.IsNullOrWhiteSpace(body.AudioPath))
            return BadRequest(new { error = "audioPath required." });
        try { return Ok(await _client.GetVisemesAsync(body, ct).ConfigureAwait(false)); }
        catch (InvalidOperationException ex) { return StatusCode(502, new { error = ex.Message }); }
        catch (TaskCanceledException ex)     { return StatusCode(504, new { error = ex.Message }); }
    }

    [HttpPost("2d")]
    public async Task<IActionResult> TwoD([FromBody] LipSync2DRequest body, CancellationToken ct)
    {
        if (body is null || string.IsNullOrWhiteSpace(body.CharacterId)
            || string.IsNullOrWhiteSpace(body.PortraitPath)
            || string.IsNullOrWhiteSpace(body.AudioPath))
            return BadRequest(new { error = "characterId, portraitPath, audioPath required." });
        try { return Ok(await _client.Generate2DAsync(body, ct).ConfigureAwait(false)); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("drift gate", StringComparison.OrdinalIgnoreCase))
        {
            // Acceptance criterion: any clip with >100 ms drift fails the render.
            _log.LogWarning(ex, "Drift gate failed for {Char} 2D.", body.CharacterId);
            return StatusCode(422, new { error = ex.Message });
        }
        catch (InvalidOperationException ex) { return StatusCode(502, new { error = ex.Message }); }
        catch (TaskCanceledException ex)     { return StatusCode(504, new { error = ex.Message }); }
    }

    [HttpPost("3d")]
    public async Task<IActionResult> ThreeD([FromBody] LipSync3DRequest body, CancellationToken ct)
    {
        if (body is null || string.IsNullOrWhiteSpace(body.CharacterId)
            || string.IsNullOrWhiteSpace(body.RigBlendPath)
            || string.IsNullOrWhiteSpace(body.AudioPath))
            return BadRequest(new { error = "characterId, rigBlendPath, audioPath required." });
        try { return Ok(await _client.Generate3DAsync(body, ct).ConfigureAwait(false)); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("drift gate", StringComparison.OrdinalIgnoreCase))
        {
            _log.LogWarning(ex, "Drift gate failed for {Char} 3D.", body.CharacterId);
            return StatusCode(422, new { error = ex.Message });
        }
        catch (InvalidOperationException ex) { return StatusCode(502, new { error = ex.Message }); }
        catch (TaskCanceledException ex)     { return StatusCode(504, new { error = ex.Message }); }
    }

    [HttpPost("drift-check")]
    public async Task<IActionResult> DriftCheck([FromBody] DriftCheckRequest body, CancellationToken ct)
    {
        if (body is null || string.IsNullOrWhiteSpace(body.VideoPath) || string.IsNullOrWhiteSpace(body.AudioPath))
            return BadRequest(new { error = "videoPath, audioPath required." });
        try { return Ok(await _client.CheckDriftAsync(body, ct).ConfigureAwait(false)); }
        catch (InvalidOperationException ex) { return StatusCode(502, new { error = ex.Message }); }
    }
}
