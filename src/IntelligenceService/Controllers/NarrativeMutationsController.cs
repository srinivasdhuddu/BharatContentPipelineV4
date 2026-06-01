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
/// BNOS Commit 8c — HTTP surface over <c>intel.NarrativeMutations</c>.
/// NarrativeService POSTs every applied mutation here so persistence stays
/// single-writer per ADR-0010.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/intel/narrative-mutations")]
public sealed class NarrativeMutationsController : ControllerBase
{
    private readonly INarrativeMutationRepository _repo;

    public NarrativeMutationsController(INarrativeMutationRepository repo) => _repo = repo;

    public sealed record AppendRequest(
        Guid NarrativePlanId,
        string TriggeringValidatorLabel,
        string Strategy,
        int IterationNumber,
        string? DiagnosticMessage);

    [HttpPost]
    public async Task<ActionResult<NarrativeMutationEntity>> AppendAsync([FromBody] AppendRequest body, CancellationToken ct)
    {
        if (body is null) return BadRequest("Body is required.");
        try
        {
            var entity = new NarrativeMutationEntity
            {
                NarrativePlanId = body.NarrativePlanId,
                TriggeringValidatorLabel = body.TriggeringValidatorLabel,
                Strategy = body.Strategy,
                IterationNumber = body.IterationNumber,
                DiagnosticMessage = body.DiagnosticMessage,
            };
            var saved = await _repo.AppendAsync(entity, ct);
            return Ok(saved);
        }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(ex.Message); }
        catch (ArgumentException ex) { return BadRequest(ex.Message); }
    }

    [HttpGet("by-plan/{narrativePlanId:guid}")]
    public async Task<ActionResult<object>> GetByPlanAsync(Guid narrativePlanId, CancellationToken ct)
    {
        var rows = await _repo.GetByPlanAsync(narrativePlanId, ct);
        return Ok(new { narrativePlanId, count = rows.Count, items = rows });
    }
}
