using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using ValidationService.Scoring;

namespace ValidationService.Controllers;

/// <summary>
/// BNOS — ValidationService HTTP surface (master-spec §C, Commit 8b).
///
/// <para>
/// One endpoint: <c>POST /api/validation/score</c> runs the locked 6-scorer
/// suite against a single artifact and returns a <see cref="ValidationReport"/>.
/// Persistence to <c>intel.MeasuredArtifactScores</c> is the caller's
/// responsibility (Commit 8c wires the orchestrator to push the report through
/// IntelligenceService's HTTP surface so single-writer per ADR-0010 is preserved).
/// </para>
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public sealed class ValidationController : ControllerBase
{
    private readonly IValidationOrchestrator _orchestrator;
    private readonly ILogger<ValidationController> _logger;

    public ValidationController(IValidationOrchestrator orchestrator, ILogger<ValidationController> logger)
    {
        _orchestrator = orchestrator;
        _logger = logger;
    }

    public sealed record ScoreRequest(
        Guid JobId,
        Guid? NarrativePlanId,
        string ArtifactKey,
        string ArtifactPath,
        string? ReferencePath,
        string? PromptText,
        string? MetadataJson);

    /// <summary>Run all 6 locked scorers over a single artifact.</summary>
    [HttpPost("score")]
    [ProducesResponseType(typeof(ValidationReport), 200)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<ValidationReport>> ScoreAsync([FromBody] ScoreRequest body, CancellationToken ct)
    {
        if (body is null) return BadRequest("Body is required.");
        if (string.IsNullOrWhiteSpace(body.ArtifactKey)) return BadRequest("ArtifactKey is required.");
        if (string.IsNullOrWhiteSpace(body.ArtifactPath)) return BadRequest("ArtifactPath is required.");

        var req = new ArtifactScoringRequest(
            JobId: body.JobId,
            NarrativePlanId: body.NarrativePlanId,
            ArtifactKey: body.ArtifactKey,
            ArtifactPath: body.ArtifactPath,
            ReferencePath: body.ReferencePath,
            PromptText: body.PromptText,
            MetadataJson: body.MetadataJson);

        var report = await _orchestrator.ScoreAsync(req, ct);
        _logger.LogInformation(
            "Validation report: job={JobId} artifact={ArtifactKey} scorers={Count} allMet={AllMet}",
            report.JobId, report.ArtifactKey, report.Scores.Count, report.AllThresholdsMet);
        return Ok(report);
    }

    /// <summary>Names of the locked scorer suite (for clients that want to pre-allocate UI).</summary>
    [HttpGet("scorers")]
    public ActionResult<object> Scorers()
        => Ok(new { count = _orchestrator.ScorerNames.Count, items = _orchestrator.ScorerNames });
}
