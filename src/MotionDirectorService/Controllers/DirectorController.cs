using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using MotionDirectorService.Services;
using SharedLibrary.Director;

namespace MotionDirectorService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class DirectorController : ControllerBase
{
    private readonly IMotionDirector _director;
    private readonly ILogger<DirectorController> _logger;

    public DirectorController(IMotionDirector director, ILogger<DirectorController> logger)
    {
        _director = director;
        _logger = logger;
    }

    [HttpGet("health")]
    public IActionResult Health() => Ok(new { ok = true, service = "MotionDirectorService" });

    [HttpPost("plan")]
    [ProducesResponseType(typeof(ShotPlanResponse), 200)]
    [ProducesResponseType(400)]
    public ActionResult<ShotPlanResponse> Plan([FromBody] ShotPlanRequest req)
    {
        if (req is null || string.IsNullOrWhiteSpace(req.ScriptId) || req.Beats is null)
            return BadRequest(new { error = "scriptId + beats required" });

        try
        {
            var plan = _director.Plan(req);
            return Ok(new ShotPlanResponse(plan));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Director failed for {ScriptId}", req.ScriptId);
            return StatusCode(500, new { error = ex.Message });
        }
    }
}
