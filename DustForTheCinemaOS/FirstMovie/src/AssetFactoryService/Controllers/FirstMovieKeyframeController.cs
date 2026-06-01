// Cinema OS Phase X · M.1b.1 (KAN-23) — FirstMovie keyframe HTTP surface.
//
// Routes:
//   POST /api/assetfactory/keyframe   - generate one identity-locked keyframe
//   GET  /api/assetfactory/keyframe/refs - list known reference faces
//
// Contract is locked by FirstMovieRenderer (KAN-17):
//
//   request:  { characterId, environmentId, promptDescription, emotion,
//               seed, width, height }
//   response: ApiResponse<FirstMovieKeyframeResponse>
//
// Status codes:
//   400 missing body / unknown characterId
//   500 unexpected exception
//   502 ComfyUI returned an error blob (workflow ran, surface failure)
//   503 ComfyUI sidecar unavailable / reference image missing on disk

using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using AssetFactoryService.Services.FirstMovie;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models;

namespace AssetFactoryService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/assetfactory")]
public sealed class FirstMovieKeyframeController : ControllerBase
{
    private readonly IFirstMovieKeyframeService _service;
    private readonly ILogger<FirstMovieKeyframeController> _log;

    public FirstMovieKeyframeController(
        IFirstMovieKeyframeService service,
        ILogger<FirstMovieKeyframeController> log)
    {
        _service = service;
        _log = log;
    }

    public sealed record FirstMovieKeyframeRequestDto(
        string? CharacterId,
        string? EnvironmentId,
        string? PromptDescription,
        string? Emotion,
        long Seed,
        int Width,
        int Height);

    public sealed record FirstMovieKeyframeResponseDto(
        string CharacterId,
        string PngBase64,
        string Sha256,
        int Width,
        int Height,
        string PromptId,
        string ReferenceFileUploaded);

    [HttpGet("keyframe/refs")]
    public ActionResult<ApiResponse<IEnumerable<FirstMovieReferenceFace>>> ListRefs()
        => Ok(ApiResponse<IEnumerable<FirstMovieReferenceFace>>.Ok(FirstMovieReferenceFaces.All));

    [HttpPost("keyframe")]
    public async Task<IActionResult> Generate(
        [FromBody] FirstMovieKeyframeRequestDto? body,
        CancellationToken ct)
    {
        if (body is null)
            return BadRequest(ApiResponse<FirstMovieKeyframeResponseDto>
                .Fail("Request body is required."));

        if (!FirstMovieReferenceFaces.TryGet(body.CharacterId, out var face))
            return BadRequest(ApiResponse<FirstMovieKeyframeResponseDto>.Fail(
                $"Unknown characterId '{body.CharacterId}'. Valid ids: " +
                $"{string.Join(", ", FirstMovieReferenceFaces.Ids)}."));

        var w = body.Width <= 0 ? 1920 : body.Width;
        var h = body.Height <= 0 ? 1080 : body.Height;

        try
        {
            var result = await _service.GenerateAsync(new FirstMovieKeyframeRequest(
                CharacterId: face.CharacterId,
                EnvironmentId: body.EnvironmentId,
                PromptDescription: body.PromptDescription,
                Emotion: body.Emotion,
                Seed: body.Seed,
                Width: w,
                Height: h), ct).ConfigureAwait(false);

            return Ok(ApiResponse<FirstMovieKeyframeResponseDto>.Ok(
                new FirstMovieKeyframeResponseDto(
                    CharacterId: face.CharacterId,
                    PngBase64: Convert.ToBase64String(result.PngBytes),
                    Sha256: result.Sha256,
                    Width: w,
                    Height: h,
                    PromptId: result.PromptId,
                    ReferenceFileUploaded: result.ReferenceFileUploaded)));
        }
        catch (InvalidOperationException ex) when (
            ex.Message.Contains("ComfyUI not reachable", StringComparison.OrdinalIgnoreCase) ||
            ex.Message.Contains("Reference face", StringComparison.OrdinalIgnoreCase))
        {
            _log.LogWarning(ex, "KAN-23 keyframe blocked: {Msg}", ex.Message);
            return StatusCode(503, ApiResponse<FirstMovieKeyframeResponseDto>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            _log.LogWarning(ex, "KAN-23 keyframe failed at workflow stage: {Msg}", ex.Message);
            return StatusCode(502, ApiResponse<FirstMovieKeyframeResponseDto>.Fail(ex.Message));
        }
        catch (HttpRequestException ex)
        {
            _log.LogWarning(ex, "KAN-23 keyframe transport failure: {Msg}", ex.Message);
            return StatusCode(503, ApiResponse<FirstMovieKeyframeResponseDto>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "KAN-23 keyframe unhandled error");
            return StatusCode(500, ApiResponse<FirstMovieKeyframeResponseDto>.Fail(ex.Message));
        }
    }
}
