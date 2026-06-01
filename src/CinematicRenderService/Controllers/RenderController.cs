using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using CinematicRenderService.Services;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models.World;

namespace CinematicRenderService.Controllers;

public sealed record RenderRequestDto(Guid JobId, RenderIR Ir, IReadOnlyList<Guid>? AssetIds);
public sealed record RenderResponseDto(Guid RenderId, string Status, string? OutputPath);
public sealed record PreviewFrameRequestDto(Guid JobId, RenderIR Ir, double AtMs);
public sealed record PreviewFrameResponseDto(string OutputPath, IReadOnlyList<string> Arguments);
public sealed record FeedbackRequestDto(Guid AssetId, string? Niche, string? Language, string? Mood, double Reward);

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/render")]
public sealed class RenderController : ControllerBase
{
    private readonly ICinematicRenderer _renderer;
    private readonly IPreviewFrameRenderer _preview;
    private readonly IRenderJobStore _store;
    private readonly IPerformanceScoreClient _feedback;

    public RenderController(
        ICinematicRenderer renderer,
        IPreviewFrameRenderer preview,
        IRenderJobStore store,
        IPerformanceScoreClient feedback)
    {
        _renderer = renderer;
        _preview  = preview;
        _store    = store;
        _feedback = feedback;
    }

    [HttpPost("render")]
    public ActionResult<RenderResponseDto> Render([FromBody] RenderRequestDto req)
    {
        if (req is null || req.Ir is null) return BadRequest("Ir required");
        var dispatch = _renderer.Enqueue(new RenderRequest(req.JobId, req.Ir, req.AssetIds));
        return Accepted(
            $"/api/render/status/{dispatch.RenderId}",
            new RenderResponseDto(dispatch.RenderId, dispatch.Status.ToString(), null));
    }

    [HttpPost("plan")]
    public ActionResult<FfmpegPlan> Plan([FromBody] RenderRequestDto req)
    {
        if (req is null || req.Ir is null) return BadRequest("Ir required");
        var plan = _renderer.Plan(new RenderRequest(req.JobId, req.Ir, req.AssetIds));
        return Ok(plan);
    }

    [HttpGet("status/{id:guid}")]
    public ActionResult<RenderJob> Status(Guid id)
    {
        var job = _store.Get(id);
        return job is null ? NotFound() : Ok(job);
    }

    [HttpGet("jobs")]
    public ActionResult<IReadOnlyList<RenderJob>> Jobs() => Ok(_store.All());

    [HttpPost("preview-frame")]
    public ActionResult<PreviewFrameResponseDto> PreviewFrame([FromBody] PreviewFrameRequestDto req)
    {
        if (req is null || req.Ir is null) return BadRequest("Ir required");
        var result = _preview.Build(req.Ir, req.JobId, req.AtMs);
        return Ok(new PreviewFrameResponseDto(result.OutputPath, result.Arguments));
    }

    [HttpPost("feedback")]
    public async Task<IActionResult> Feedback([FromBody] FeedbackRequestDto req, CancellationToken ct)
    {
        if (req is null) return BadRequest();
        await _feedback.SendAsync(
            new PerformanceSignal(req.AssetId, req.Niche, req.Language, req.Mood, req.Reward), ct);
        return Accepted();
    }
}
