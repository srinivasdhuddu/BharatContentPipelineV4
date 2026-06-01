using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models;
using SharedLibrary.Narrative.Conducting;

namespace NarrativeService.Controllers;

/// <summary>
/// BNOS — ADR-0012 chokepoint endpoint.
///
/// <para>
/// All callers (today: <c>OrchestratorService</c>) compile a locked
/// <see cref="SharedLibrary.Narrative.Script.NarrativePlan"/> + supplemental IR
/// into a renderable <see cref="ExperiencePlan"/> by hitting this single
/// endpoint. There is exactly one <see cref="ICinematicConductor"/> in the
/// system; this controller is its only HTTP surface.
/// </para>
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public sealed class ConductorController : ControllerBase
{
    private readonly ICinematicConductor _conductor;
    private readonly ILogger<ConductorController> _logger;

    public ConductorController(ICinematicConductor conductor, ILogger<ConductorController> logger)
    {
        _conductor = conductor;
        _logger = logger;
    }

    /// <summary>Run the Cinematic Conductor over the supplied plan.</summary>
    [HttpPost("conduct")]
    [ProducesResponseType(typeof(ApiResponse<ExperiencePlan>), 200)]
    [ProducesResponseType(typeof(ApiResponse<ExperiencePlan>), 400)]
    public async Task<IActionResult> Conduct([FromBody] ConductionRequest request, CancellationToken ct)
    {
        if (request is null)
        {
            return BadRequest(ApiResponse<ExperiencePlan>.Fail("Request body is required."));
        }
        if (request.Plan is null)
        {
            return BadRequest(ApiResponse<ExperiencePlan>.Fail("Plan is required."));
        }
        if (request.Beats is null)
        {
            return BadRequest(ApiResponse<ExperiencePlan>.Fail("Beats list is required."));
        }
        if (string.IsNullOrWhiteSpace(request.StyleProfileName))
        {
            return BadRequest(ApiResponse<ExperiencePlan>.Fail("StyleProfileName is required."));
        }

        try
        {
            var experience = await _conductor.ConductAsync(request, ct);
            _logger.LogInformation(
                "Conducted plan {PlanId}: {Slots} slots, {Shots} shots, {Turns} turns, {Total}s.",
                experience.PlanId,
                experience.ExecutionSlots.Count,
                experience.Shots.Count,
                experience.ConversationSchedule?.Turns.Count ?? 0,
                experience.TotalDurationSeconds);
            return Ok(ApiResponse<ExperiencePlan>.Ok(experience));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid conduction request.");
            return BadRequest(ApiResponse<ExperiencePlan>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Conduction failed for plan {PlanId}.", request.Plan?.Id);
            return StatusCode(500, ApiResponse<ExperiencePlan>.Fail(ex.Message));
        }
    }
}
