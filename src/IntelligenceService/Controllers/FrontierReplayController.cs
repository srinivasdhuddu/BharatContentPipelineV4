using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Services;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Narrative.Multiverse;

namespace IntelligenceService.Controllers;

/// <summary>
/// BNOS Post-G5 — read-only replay surface over <c>intel.NarrativeMutations</c>.
/// Parses each row's <c>frontier:v1</c> payload (when present) and returns a
/// chronological timeline of Pareto decisions for a plan. Powers the IDE's
/// FrontierTimeline lens and post-hoc ablation analysis.
///
/// <para>Honours §I-3 — pure read; never derives content.</para>
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/intel/frontier-replay")]
public sealed class FrontierReplayController : ControllerBase
{
    private readonly INarrativeMutationRepository _repo;

    public FrontierReplayController(INarrativeMutationRepository repo) => _repo = repo;

    [HttpGet("by-plan/{narrativePlanId:guid}")]
    public async Task<ActionResult<FrontierReplay.Summary>> GetByPlanAsync(
        Guid narrativePlanId, CancellationToken ct)
    {
        var rows = await _repo.GetByPlanAsync(narrativePlanId, ct);
        var projected = rows
            .Select(r => (r.IterationNumber, r.DiagnosticMessage))
            .ToList();
        return Ok(FrontierReplay.Replay(projected));
    }
}
