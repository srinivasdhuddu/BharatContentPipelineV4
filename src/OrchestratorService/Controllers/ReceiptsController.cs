using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Receipts;

namespace OrchestratorService.Controllers;

/// <summary>
/// RCOS-L1 — Receipt Bus surface (Ns <c>cinema.rcos.receipts.api</c>).
/// GET /api/receipts/{jobId} returns the canonical-ordered list of every
/// signed receipt persisted by the bus for that job. Order: Schema asc,
/// then Hash asc (deterministic, replay-safe).
/// </summary>
[Authorize(Roles = BharatRoles.ViewerOrAbove)]
[ApiController]
[Route("api/receipts")]
public sealed class ReceiptsController : ControllerBase
{
    private readonly IReceiptBus _bus;

    public ReceiptsController(IReceiptBus bus)
    {
        _bus = bus;
    }

    /// <summary>List all signed receipts for a job in canonical (Schema, Hash) order.</summary>
    [HttpGet("{jobId}")]
    [ProducesResponseType(typeof(IReadOnlyList<ReceiptEnvelope>), 200)]
    public async Task<IActionResult> List(string jobId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(jobId))
            return BadRequest(new { error = "cinema.rcos.receipts.api:job-id-empty" });

        var items = await _bus.ListAsync(jobId, ct);
        return Ok(items);
    }
}
