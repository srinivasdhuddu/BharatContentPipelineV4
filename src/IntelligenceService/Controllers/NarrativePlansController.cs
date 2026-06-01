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
/// BNOS — HTTP surface over <c>intel.NarrativePlans</c>.
/// In Commit 2 only: GET-by-id and a tiny PUT for the upsert path so other
/// services can validate the contract during integration. Commit 7 expands
/// this to the full conductor surface.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/intel/narrative-plans")]
public sealed class NarrativePlansController : ControllerBase
{
    private readonly INarrativePlanRepository _repo;

    public NarrativePlansController(INarrativePlanRepository repo) => _repo = repo;

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<NarrativePlanEntity>> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdAsync(id, ct);
        return entity is null ? NotFound() : Ok(entity);
    }

    [HttpGet("{id:guid}/scenes")]
    public async Task<ActionResult<object>> GetScenesAsync(Guid id, CancellationToken ct)
    {
        var scenes = await _repo.GetScenesAsync(id, ct);
        return Ok(new { planId = id, count = scenes.Count, items = scenes });
    }

    [HttpGet("{id:guid}/beats")]
    public async Task<ActionResult<object>> GetBeatsAsync(Guid id, CancellationToken ct)
    {
        var beats = await _repo.GetBeatsAsync(id, ct);
        return Ok(new { planId = id, count = beats.Count, items = beats });
    }
}
