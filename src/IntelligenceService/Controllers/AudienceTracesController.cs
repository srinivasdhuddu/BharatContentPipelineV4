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

/// <summary>
/// BNOS Commit 14 — HTTP surface over <c>intel.AudienceTraces</c>.
/// Single-writer per ADR-0010.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/intel/audience-traces")]
public sealed class AudienceTracesController : ControllerBase
{
    private readonly IAudienceTraceRepository _repo;

    public AudienceTracesController(IAudienceTraceRepository repo) => _repo = repo;

    public sealed record AppendRequest(
        Guid NarrativePlanId,
        Guid JobId,
        int StepIndex,
        int CurrentTimeSeconds,
        double Engagement,
        double EmotionalResonance,
        double CognitiveLoad,
        double Fatigue,
        string? SimulatorName);

    [HttpPost]
    public async Task<ActionResult<AudienceTraceEntity>> AppendAsync([FromBody] AppendRequest body, CancellationToken ct)
    {
        if (body is null) return BadRequest("Body is required.");
        try
        {
            var saved = await _repo.AppendAsync(Map(body), ct);
            return Ok(saved);
        }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(ex.Message); }
        catch (ArgumentException ex) { return BadRequest(ex.Message); }
    }

    [HttpPost("batch")]
    public async Task<ActionResult<object>> AppendBatchAsync([FromBody] IReadOnlyList<AppendRequest> body, CancellationToken ct)
    {
        if (body is null) return BadRequest("Body is required.");
        var entities = new List<AudienceTraceEntity>(body.Count);
        foreach (var b in body) entities.Add(Map(b));
        try
        {
            var written = await _repo.AppendBatchAsync(entities, ct);
            return Ok(new { written, items = entities });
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

    [HttpGet("by-job/{jobId:guid}")]
    public async Task<ActionResult<object>> GetByJobAsync(Guid jobId, CancellationToken ct)
    {
        var rows = await _repo.GetByJobAsync(jobId, ct);
        return Ok(new { jobId, count = rows.Count, items = rows });
    }

    private static AudienceTraceEntity Map(AppendRequest b) => new()
    {
        NarrativePlanId    = b.NarrativePlanId,
        JobId              = b.JobId,
        StepIndex          = b.StepIndex,
        CurrentTimeSeconds = b.CurrentTimeSeconds,
        Engagement         = b.Engagement,
        EmotionalResonance = b.EmotionalResonance,
        CognitiveLoad      = b.CognitiveLoad,
        Fatigue            = b.Fatigue,
        SimulatorName      = b.SimulatorName ?? string.Empty,
    };
}
