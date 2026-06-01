using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data.Entities;
using IntelligenceService.Services;
using Microsoft.AspNetCore.Mvc;

namespace IntelligenceService.Controllers;

/// <summary>BNOS Commit 16b — HTTP surface over <c>intel.CausalEdges</c>. Single-writer per ADR-0010.</summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/intel/causal-edges")]
public sealed class CausalEdgesController : ControllerBase
{
    private readonly ICausalEdgeRepository _repo;
    public CausalEdgesController(ICausalEdgeRepository repo) => _repo = repo;

    public sealed record AppendRequest(
        Guid    NarrativePlanId,
        Guid    JobId,
        string? NodeId,
        string  SourceEntityId,
        string  RuleName,
        string  TargetEntityId,
        double  EnergyDelta,
        double  StabilityDelta,
        double  AggressionDelta,
        double  ReactivityDelta,
        int     Depth);

    [HttpPost]
    public async Task<ActionResult<CausalEdgeEntity>> AppendAsync([FromBody] AppendRequest body, CancellationToken ct)
    {
        if (body is null) return BadRequest("Body is required.");
        try { return Ok(await _repo.AppendAsync(Map(body), ct)); }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(ex.Message); }
        catch (ArgumentException ex)            { return BadRequest(ex.Message); }
    }

    [HttpPost("batch")]
    public async Task<ActionResult<object>> AppendBatchAsync([FromBody] IReadOnlyList<AppendRequest> body, CancellationToken ct)
    {
        if (body is null) return BadRequest("Body is required.");
        var entities = new List<CausalEdgeEntity>(body.Count);
        foreach (var b in body) entities.Add(Map(b));
        try { var written = await _repo.AppendBatchAsync(entities, ct); return Ok(new { written, items = entities }); }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(ex.Message); }
        catch (ArgumentException ex)            { return BadRequest(ex.Message); }
    }

    [HttpGet("by-plan/{planId:guid}")]
    public async Task<ActionResult<object>> GetByPlanAsync(Guid planId, CancellationToken ct)
    {
        var rows = await _repo.GetByPlanAsync(planId, ct);
        return Ok(new { planId, count = rows.Count, items = rows });
    }

    [HttpGet("by-job/{jobId:guid}")]
    public async Task<ActionResult<object>> GetByJobAsync(Guid jobId, CancellationToken ct)
    {
        var rows = await _repo.GetByJobAsync(jobId, ct);
        return Ok(new { jobId, count = rows.Count, items = rows });
    }

    private static CausalEdgeEntity Map(AppendRequest b) => new()
    {
        NarrativePlanId = b.NarrativePlanId,
        JobId           = b.JobId,
        NodeId          = b.NodeId,
        SourceEntityId  = b.SourceEntityId ?? string.Empty,
        RuleName        = b.RuleName       ?? string.Empty,
        TargetEntityId  = b.TargetEntityId ?? string.Empty,
        EnergyDelta     = b.EnergyDelta,
        StabilityDelta  = b.StabilityDelta,
        AggressionDelta = b.AggressionDelta,
        ReactivityDelta = b.ReactivityDelta,
        Depth           = b.Depth,
    };
}
