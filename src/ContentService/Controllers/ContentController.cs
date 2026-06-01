using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using SharedLibrary.Models;
using ContentService.Services;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models;

namespace ContentService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class ContentController : ControllerBase
{
    private readonly IContentGenerationService _service;
    private readonly ILogger<ContentController> _logger;

    public ContentController(IContentGenerationService service, ILogger<ContentController> logger)
    {
        _service = service;
        _logger  = logger;
    }

    /// <summary>
    /// Generate a complete YouTube production package: script, character bible, and
    /// scene-by-scene breakdown ready for image generation and video assembly.
    /// </summary>
    [HttpPost("generate")]
    [ProducesResponseType(typeof(ApiResponse<SharedLibrary.Models.GeneratedScript>), 200)]
    [ProducesResponseType(typeof(ApiResponse<SharedLibrary.Models.GeneratedScript>), 400)]
    [ProducesResponseType(typeof(ApiResponse<SharedLibrary.Models.GeneratedScript>), 500)]
    public async Task<IActionResult> Generate([FromBody] SharedLibrary.Models.ScriptRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<SharedLibrary.Models.GeneratedScript>.Fail("Invalid request."));

        if (string.IsNullOrWhiteSpace(request.Topic))
            return BadRequest(ApiResponse<SharedLibrary.Models.GeneratedScript>.Fail("Topic is required."));

        if (request.TargetDurationMinutes is < 1 or > 60)
            return BadRequest(ApiResponse<SharedLibrary.Models.GeneratedScript>.Fail("TargetDurationMinutes must be between 1 and 60."));

        try
        {
            var result = await _service.GenerateAsync(request, ct);
            return Ok(ApiResponse<SharedLibrary.Models.GeneratedScript>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content generation failed for topic: {Topic}", request.Topic);
            return StatusCode(500, ApiResponse<SharedLibrary.Models.GeneratedScript>.Fail(ex.Message));
        }
    }
}
