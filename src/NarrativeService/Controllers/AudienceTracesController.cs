using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using NarrativeService.Services.Audience;
using SharedLibrary.Models;
using SharedLibrary.Narrative.Script;

namespace NarrativeService.Controllers;

/// <summary>
/// BNOS Phase I §H-4 follow-up — HTTP shim over
/// <see cref="IAudienceTracePublisher"/> so external callers
/// (today: OrchestratorService) can ask NarrativeService to emit audience
/// traces for a locked plan + job. The publisher in turn POSTs the batch
/// into IntelligenceService's single-writer surface (ADR-0010).
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/audience-traces")]
public sealed class AudienceTracesController : ControllerBase
{
    private readonly IAudienceTracePublisher _publisher;
    private readonly ILogger<AudienceTracesController> _logger;

    public AudienceTracesController(
        IAudienceTracePublisher publisher,
        ILogger<AudienceTracesController> logger)
    {
        _publisher = publisher;
        _logger    = logger;
    }

    /// <summary>
    /// Body of a publish call: locked plan + the Guid identifiers of the
    /// plan + job that produced it. <see cref="NarrativePlan.Id"/> is a
    /// stable string handle; <see cref="NarrativePlanId"/> is the Guid
    /// surrogate IntelligenceService keys traces against (per AudienceTrace
    /// schema in ADR-0010).
    /// </summary>
    public sealed record PublishRequest(
        NarrativePlan Plan,
        Guid NarrativePlanId,
        Guid JobId);

    /// <summary>Response: number of trace rows written into IntelligenceService.</summary>
    public sealed record PublishResponse(int Written);

    [HttpPost("publish")]
    [ProducesResponseType(typeof(ApiResponse<PublishResponse>), 200)]
    [ProducesResponseType(typeof(ApiResponse<PublishResponse>), 400)]
    public async Task<IActionResult> Publish([FromBody] PublishRequest request, CancellationToken ct)
    {
        if (request is null)
            return BadRequest(ApiResponse<PublishResponse>.Fail("Request body is required."));
        if (request.Plan is null)
            return BadRequest(ApiResponse<PublishResponse>.Fail("Plan is required."));
        if (request.NarrativePlanId == Guid.Empty)
            return BadRequest(ApiResponse<PublishResponse>.Fail("NarrativePlanId is required."));

        try
        {
            var written = await _publisher.PublishAsync(
                request.Plan.Graph, request.NarrativePlanId, request.JobId, ct);
            _logger.LogInformation(
                "Published audience traces for plan {PlanId} ({PlanHandle}) job {JobId}: {Written} rows.",
                request.NarrativePlanId, request.Plan.Id, request.JobId, written);
            return Ok(ApiResponse<PublishResponse>.Ok(new PublishResponse(written)));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid audience-trace publish request.");
            return BadRequest(ApiResponse<PublishResponse>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Audience-trace publish failed for plan {PlanId} job {JobId}.",
                request.NarrativePlanId, request.JobId);
            return StatusCode(500, ApiResponse<PublishResponse>.Fail(ex.Message));
        }
    }
}
