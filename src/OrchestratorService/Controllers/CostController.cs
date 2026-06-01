using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Controllers;

/// <summary>
/// COST.Bridge — receives producer-side cost events from any service (ScriptService AOAI,
/// VoiceService TTS, CinematicRenderService FFmpeg, AssetIntelligenceService image gen)
/// and folds them into the existing <see cref="ICostTrackingService"/> rollup.
///
/// Bridge contract:
///   • Producers don't have <c>LanguageJobId</c> — they push (JobId + Language + units).
///   • This controller resolves <c>LanguageJobId</c> by joining LanguageJobs on (JobId, Language)
///     before delegating to <see cref="ICostTrackingService.RecordCostAsync"/>.
///   • If the LanguageJob row doesn't exist yet (race: producer fires before Orchestrator
///     materializes the language entry), the request is logged + 202-Accepted with no DB write.
///     This avoids forcing producers to retry — cost data is best-effort, not pipeline-blocking.
///
/// Sister endpoint (read-side aggregate) is intentionally NOT here — the existing
/// <see cref="PipelineController"/> already exposes job cost summaries via its
/// CostTrackingService dependency.
/// </summary>
[Authorize(Roles = BharatRoles.AdminOnly)]
[ApiController]
[Route("api/[controller]")]
public class CostController : ControllerBase
{
    private readonly PipelineDbContext _db;
    private readonly ICostTrackingService _costService;
    private readonly ILogger<CostController> _logger;

    public CostController(
        PipelineDbContext db,
        ICostTrackingService costService,
        ILogger<CostController> logger)
    {
        _db = db;
        _costService = costService;
        _logger = logger;
    }

    /// <summary>
    /// Producer push endpoint — accepts a <see cref="CostMeterRecordedEvent"/> from
    /// <c>SharedLibrary.HttpClients.CostMeterHttpForwarder</c>. Idempotent at the producer
    /// side (event-id keyed); this controller does not deduplicate (CostTrackingService
    /// already aggregates additively, so duplicate posts only inflate the rollup — producer
    /// idempotency is the right boundary).
    /// </summary>
    [HttpPost("events")]
    [ProducesResponseType(202)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> RecordEvent([FromBody] CostMeterRecordedEvent evt, CancellationToken ct)
    {
        if (evt is null) return BadRequest(new { error = "body required" });

        var languageJob = await _db.LanguageJobs
            .Where(lj => lj.JobId == evt.JobId && lj.Language == evt.Language)
            .Select(lj => new { lj.Id })
            .FirstOrDefaultAsync(ct);

        if (languageJob is null)
        {
            _logger.LogInformation(
                "COST.Bridge: dropping cost event {EventId} — no LanguageJob for (Job {JobId}, {Language}). " +
                "Likely fired before Orchestrator materialised the secondary language. Cost lost (best-effort).",
                evt.EventId, evt.JobId, evt.Language);
            return Accepted(new { dropped = true, reason = "language_job_not_found" });
        }

        try
        {
            var entry = new CostEntry
            {
                JobId         = evt.JobId,
                LanguageJobId = languageJob.Id,
                Language      = evt.Language,
                Stage         = evt.Stage,
                Category      = evt.Category,
                ServiceName   = evt.ServiceName,
                AmountUsd     = evt.AmountUsd,
                UnitsConsumed = (int)Math.Min(int.MaxValue, evt.Units),
                UnitType      = evt.UnitType,
                IsRetry       = evt.IsRetry,
                CreatedAt     = evt.EmittedAtUtc,
                Metadata      = new Dictionary<string, object>
                {
                    ["event_id"]  = evt.EventId,
                    ["operation"] = evt.Operation,
                }
            };
            await _costService.RecordCostAsync(entry, ct);

            _logger.LogDebug(
                "COST.Bridge: folded event {EventId} ({Service}/{Operation}) into LanguageJob {LanguageJobId} (${Usd:F4})",
                evt.EventId, evt.ServiceName, evt.Operation, languageJob.Id, evt.AmountUsd);

            return Accepted(new { recorded = true, languageJobId = languageJob.Id });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "COST.Bridge: failed to record event {EventId} for Job {JobId}. Returning 202 (best-effort).",
                evt.EventId, evt.JobId);
            return Accepted(new { dropped = true, reason = "internal_error" });
        }
    }
}
