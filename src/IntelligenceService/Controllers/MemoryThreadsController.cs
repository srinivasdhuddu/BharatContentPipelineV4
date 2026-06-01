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

/// <summary>BNOS Commit 15 — HTTP surface over <c>intel.MemoryThreads</c>. Single-writer per ADR-0010.</summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/intel/memory-threads")]
public sealed class MemoryThreadsController : ControllerBase
{
    private readonly IMemoryThreadRepository _repo;
    public MemoryThreadsController(IMemoryThreadRepository repo) => _repo = repo;

    public sealed record AppendRequest(
        Guid NarrativePlanId,
        Guid JobId,
        string Name,
        string SetupNodeId,
        string? PayoffNodeId,
        int SetupTimeSeconds,
        int? ExpectedPayoffWindowSeconds,
        int Status);

    [HttpPost]
    public async Task<ActionResult<MemoryThreadEntity>> AppendAsync([FromBody] AppendRequest body, CancellationToken ct)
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
        var entities = new List<MemoryThreadEntity>(body.Count);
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

    private static MemoryThreadEntity Map(AppendRequest b) => new()
    {
        NarrativePlanId             = b.NarrativePlanId,
        JobId                       = b.JobId,
        Name                        = b.Name ?? string.Empty,
        SetupNodeId                 = b.SetupNodeId ?? string.Empty,
        PayoffNodeId                = b.PayoffNodeId,
        SetupTimeSeconds            = b.SetupTimeSeconds,
        ExpectedPayoffWindowSeconds = b.ExpectedPayoffWindowSeconds,
        Status                      = b.Status,
    };
}
