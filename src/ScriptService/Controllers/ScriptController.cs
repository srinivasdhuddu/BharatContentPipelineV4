using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using ScriptService.Services;
using SharedLibrary.DTOs;
using SharedLibrary.Models;

namespace ScriptService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class ScriptController : ControllerBase
{
    private readonly IScriptGenerationService _service;
    private readonly ILogger<ScriptController> _logger;

    public ScriptController(IScriptGenerationService service, ILogger<ScriptController> logger)
    {
        _service = service;
        _logger  = logger;
    }

    /// <summary>Generate a YouTube script from a topic and niche.</summary>
    [HttpPost("generate")]
    [ProducesResponseType(typeof(ApiResponse<Script>), 200)]
    [ProducesResponseType(typeof(ApiResponse<Script>), 400)]
    public async Task<IActionResult> Generate([FromBody] GenerateScriptRequest request,
        CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<Script>.Fail("Invalid request."));

        try
        {
            var jobReq = new CreateJobRequest
            {
                Topic     = request.Topic,
                Niche     = request.Niche,
                ToneStyle = request.ToneStyle,
                DurationMinutes = request.DurationMinutes,
                PrimaryLanguage = request.Language
            };
            var script = await _service.GenerateAsync(jobReq, request.JobId, ct);
            return Ok(ApiResponse<Script>.Ok(script));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Script generation failed");
            return StatusCode(500, ApiResponse<Script>.Fail(ex.Message));
        }
    }
}
