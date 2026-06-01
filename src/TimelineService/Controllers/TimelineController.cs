using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Events;
using TimelineService.Models;
using TimelineService.Services;

namespace TimelineService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/timeline")]
public sealed class TimelineController : ControllerBase
{
    private readonly ITimelineService _timeline;
    private readonly IDirectorAgent _director;

    public TimelineController(ITimelineService timeline, IDirectorAgent director)
    {
        _timeline = timeline;
        _director = director;
    }

    [HttpPost("compile")]
    public ActionResult<CompileTimelineResponse> Compile([FromBody] CompileTimelineRequest req)
    {
        if (req is null || req.World is null) return BadRequest("World is required");
        if (req.World.Script is null || req.World.Assets is null)
            return BadRequest("WorldState requires Script and Assets layers");

        var result = _timeline.Compile(req.World);
        return Ok(new CompileTimelineResponse(
            Timeline: result.Timeline,
            Render: result.Render,
            TrackCount: result.Timeline.Tracks.Count,
            CameraKeyframeCount: result.Timeline.Cameras.Count,
            FxLaneCount: result.Timeline.FxLanes.Count,
            TotalDurationMs: result.Timeline.TotalDurationMs));
    }

    [HttpPost("director/suggest")]
    public ActionResult<DirectorSuggestResponse> Suggest([FromBody] DirectorSuggestRequest req)
    {
        if (req is null || req.World is null || req.Timeline is null)
            return BadRequest("World and Timeline are required");

        var suggestions = _director.Suggest(req.World, req.Timeline);
        return Ok(new DirectorSuggestResponse(suggestions));
    }

    [HttpPost("director/accept")]
    public ActionResult<DirectorAcceptResponse> Accept([FromBody] DirectorAcceptRequest req)
    {
        if (req is null || string.IsNullOrWhiteSpace(req.SuggestionId))
            return BadRequest("JobId and SuggestionId are required");

        var payload = JsonSerializer.Serialize(new
        {
            jobId        = req.JobId,
            suggestionId = req.SuggestionId,
            acceptedAt   = DateTime.UtcNow,
        });
        // Slice 6 emits the event payload; the Orchestrator (Slice 2) is the author of
        // the JobEvent append on its append-only log. Returning the payload here lets
        // the caller wire up the append in a separate transaction.
        return Ok(new DirectorAcceptResponse(true, JobEventTypes.DirectorEdit, payload));
    }
}
