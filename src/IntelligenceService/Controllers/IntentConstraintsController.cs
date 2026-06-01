using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data.Entities;
using IntelligenceService.Services;
using Microsoft.AspNetCore.Mvc;

namespace IntelligenceService.Controllers;

/// <summary>
/// BNOS Commit 13 — HTTP surface over <c>intel.IntentConstraints</c>.
/// Single-writer per ADR-0010: upstream services post intent here; the VM reads it back.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/intel/intent-constraints")]
public sealed class IntentConstraintsController : ControllerBase
{
    private readonly IIntentConstraintsRepository _repo;

    public IntentConstraintsController(IIntentConstraintsRepository repo) => _repo = repo;

    public sealed record AppendRequest(
        Guid NarrativePlanId,
        string Theme,
        string CoreConflict,
        double StakesLevel,
        double Urgency,
        double EmotionalWeight);

    [HttpPost]
    public async Task<ActionResult<IntentConstraintsEntity>> AppendAsync([FromBody] AppendRequest body, CancellationToken ct)
    {
        if (body is null) return BadRequest("Body is required.");
        try
        {
            var entity = new IntentConstraintsEntity
            {
                NarrativePlanId = body.NarrativePlanId,
                Theme = body.Theme,
                CoreConflict = body.CoreConflict,
                StakesLevel = body.StakesLevel,
                Urgency = body.Urgency,
                EmotionalWeight = body.EmotionalWeight,
            };
            var saved = await _repo.AppendAsync(entity, ct);
            return Ok(saved);
        }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(ex.Message); }
        catch (ArgumentException ex) { return BadRequest(ex.Message); }
    }

    [HttpGet("by-plan/{planId:guid}")]
    public async Task<ActionResult<object>> GetByPlanAsync(Guid planId, CancellationToken ct)
    {
        var rows = await _repo.GetByPlanAsync(planId, ct);
        return Ok(new { planId, count = rows.Count, items = rows });
    }

    [HttpGet("by-plan/{planId:guid}/latest")]
    public async Task<ActionResult<IntentConstraintsEntity>> GetLatestAsync(Guid planId, CancellationToken ct)
    {
        var latest = await _repo.GetLatestByPlanAsync(planId, ct);
        if (latest is null) return NotFound();
        return Ok(latest);
    }
}
