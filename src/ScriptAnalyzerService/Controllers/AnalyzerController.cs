using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using ScriptAnalyzerService.Services;
using SharedLibrary.Director;

namespace ScriptAnalyzerService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class AnalyzerController : ControllerBase
{
    private readonly IScriptAnalyzer _analyzer;
    private readonly ILogger<AnalyzerController> _logger;

    public AnalyzerController(IScriptAnalyzer analyzer, ILogger<AnalyzerController> logger)
    {
        _analyzer = analyzer;
        _logger = logger;
    }

    [HttpGet("health")]
    public IActionResult Health() => Ok(new { ok = true, service = "ScriptAnalyzerService" });

    [HttpPost("analyze")]
    [ProducesResponseType(typeof(AnalysisResponse), 200)]
    [ProducesResponseType(400)]
    public ActionResult<AnalysisResponse> Analyze([FromBody] AnalysisRequest req)
    {
        if (req is null || string.IsNullOrWhiteSpace(req.ScriptId) || req.Beats is null)
            return BadRequest(new { error = "scriptId + beats required" });

        try
        {
            var analysis = _analyzer.Analyze(req.ScriptId, req.Beats);
            return Ok(new AnalysisResponse(analysis));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Analyzer failed for {ScriptId}", req.ScriptId);
            return StatusCode(500, new { error = ex.Message });
        }
    }
}
