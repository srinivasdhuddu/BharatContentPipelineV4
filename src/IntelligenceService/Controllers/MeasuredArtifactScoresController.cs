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
/// BNOS — HTTP surface over <c>intel.MeasuredArtifactScores</c> (Commit 8b).
/// ValidationService POSTs scores here so persistence stays single-writer per ADR-0010.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/intel/measured-artifact-scores")]
public sealed class MeasuredArtifactScoresController : ControllerBase
{
    private readonly IMeasuredArtifactScoreRepository _repo;

    public MeasuredArtifactScoresController(IMeasuredArtifactScoreRepository repo) => _repo = repo;

    public sealed record AppendRequest(
        Guid JobId,
        Guid? NarrativePlanId,
        string ArtifactKey,
        string ScorerName,
        double Score,
        bool ThresholdMet,
        string? DiagnosticsJson);

    [HttpPost]
    public async Task<ActionResult<MeasuredArtifactScoreEntity>> AppendAsync([FromBody] AppendRequest body, CancellationToken ct)
    {
        if (body is null) return BadRequest("Body is required.");
        try
        {
            var entity = new MeasuredArtifactScoreEntity
            {
                JobId = body.JobId,
                NarrativePlanId = body.NarrativePlanId,
                ArtifactKey = body.ArtifactKey,
                ScorerName = body.ScorerName,
                Score = body.Score,
                ThresholdMet = body.ThresholdMet,
                DiagnosticsJson = body.DiagnosticsJson ?? "{}",
            };
            var saved = await _repo.AppendAsync(entity, ct);
            return Ok(saved);
        }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(ex.Message); }
        catch (ArgumentException ex) { return BadRequest(ex.Message); }
    }

    [HttpPost("batch")]
    public async Task<ActionResult<object>> AppendBatchAsync([FromBody] IReadOnlyList<AppendRequest> body, CancellationToken ct)
    {
        if (body is null) return BadRequest("Body is required.");

        var entities = new List<MeasuredArtifactScoreEntity>(body.Count);
        foreach (var b in body)
        {
            entities.Add(new MeasuredArtifactScoreEntity
            {
                JobId = b.JobId,
                NarrativePlanId = b.NarrativePlanId,
                ArtifactKey = b.ArtifactKey,
                ScorerName = b.ScorerName,
                Score = b.Score,
                ThresholdMet = b.ThresholdMet,
                DiagnosticsJson = b.DiagnosticsJson ?? "{}",
            });
        }

        try
        {
            var written = await _repo.AppendBatchAsync(entities, ct);
            return Ok(new { written, items = entities });
        }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(ex.Message); }
        catch (ArgumentException ex) { return BadRequest(ex.Message); }
    }

    [HttpGet("by-job/{jobId:guid}")]
    public async Task<ActionResult<object>> GetByJobAsync(Guid jobId, CancellationToken ct)
    {
        var rows = await _repo.GetByJobAsync(jobId, ct);
        return Ok(new { jobId, count = rows.Count, items = rows });
    }

    [HttpGet("by-job/{jobId:guid}/artifact/{artifactKey}")]
    public async Task<ActionResult<object>> GetLatestAsync(Guid jobId, string artifactKey, CancellationToken ct)
    {
        var rows = await _repo.GetLatestByArtifactAsync(jobId, artifactKey, ct);
        return Ok(new { jobId, artifactKey, count = rows.Count, items = rows });
    }
}
