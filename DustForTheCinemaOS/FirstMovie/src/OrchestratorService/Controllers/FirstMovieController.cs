// Cinema OS Phase X · M.1 (KAN-9) — First Real Movie controller.
// Endpoints:
//   GET  /api/firstmovie/script           -> canonical 5-min Krishna/Arjuna script. // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)
//   POST /api/firstmovie/produce          -> Analyzer + Director -> manifest.json.
//   POST /api/firstmovie/verify           -> 12-point Definition of Done report.
//   POST /api/firstmovie/manual-accept    -> flips DoD #9 (user watches and confirms).

using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.FirstMovie;

namespace OrchestratorService.Controllers;

[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/firstmovie")]
public sealed class FirstMovieController : ControllerBase
{
    private readonly IFirstMovieProducer _producer;
    private readonly IFirstMovieAcceptanceVerifier _verifier;
    private readonly IFirstMovieRenderer _renderer;
    private readonly IPhaseYTierGuard _phaseYGuard;
    private readonly IPhaseYPendingLedger _phaseYLedger;
    private readonly FirstMovieOptions _opts;
    private readonly ILogger<FirstMovieController> _log;

    public FirstMovieController(
        IFirstMovieProducer producer,
        IFirstMovieAcceptanceVerifier verifier,
        IFirstMovieRenderer renderer,
        IPhaseYTierGuard phaseYGuard,
        IPhaseYPendingLedger phaseYLedger,
        IOptions<FirstMovieOptions> opts,
        ILogger<FirstMovieController> log)
    {
        _producer = producer;
        _verifier = verifier;
        _renderer = renderer;
        _phaseYGuard = phaseYGuard;
        _phaseYLedger = phaseYLedger;
        _opts = opts.Value;
        _log = log;
    }

    [HttpGet("health")]
    public IActionResult Health() => Ok(new
    {
        service  = "OrchestratorService:FirstMovie",
        scriptId = CanonicalScript.ScriptId,
        beats    = CanonicalScript.Beats.Count,
        outputRoot = _opts.OutputRoot
    });

    [HttpGet("script")]
    public IActionResult GetScript() => Ok(_producer.GetCanonicalScript());

    [HttpPost("produce")]
    public async Task<IActionResult> Produce([FromBody] FirstMovieRequest? request, CancellationToken ct)
    {
        request ??= new FirstMovieRequest(
            FirstMovieGenre.LongFormMythologyDialogue,
            CanonicalScript.TotalDurationSec,
            "CinemaX",
            Seed: 1741);

        try
        {
            var resp = await _producer.ProduceAsync(request, ct);
            return Ok(resp);
        }
        catch (HttpRequestException ex)
        {
            _log.LogError(ex, "M.1 produce failed talking to analyzer/director");
            return StatusCode(502, new { error = "upstream-unreachable", detail = ex.Message });
        }
    }

    [HttpPost("verify")]
    public async Task<IActionResult> Verify([FromBody] VerifyRequest req, CancellationToken ct)
    {
        var manifestPath = Path.Combine(_opts.OutputRoot, "manifest.json");
        if (!System.IO.File.Exists(manifestPath))
            return NotFound(new { error = "manifest-missing", path = manifestPath, hint = "Run /api/firstmovie/produce first." });

        var manifestJson = await System.IO.File.ReadAllTextAsync(manifestPath, ct);
        var manifest = JsonSerializer.Deserialize<FirstMovieManifest>(manifestJson, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }) ?? throw new InvalidOperationException("manifest.json is unreadable.");

        var report = await _verifier.VerifyAsync(req, manifest, ct);
        return Ok(report);
    }

    [HttpPost("render")]
    public async Task<IActionResult> Render([FromBody] FirstMovieRenderRequest? request, CancellationToken ct)
    {
        request ??= new FirstMovieRenderRequest();

        // KAN-25 (Story 6) — Phase Y honest-fallback gate. Runs before the
        // renderer so a PremiumCloud request whose hardware is offline never
        // touches the per-shot dispatcher matrix; it queues honestly via the
        // pending-render ledger and returns 202 Accepted with the operator
        // action. Standard / PremiumLocal pass through unchanged.
        var phaseY = _phaseYGuard.Evaluate(request);
        if (phaseY.ShouldQueue)
        {
            var entry = await _phaseYLedger.AppendAsync(request, phaseY, ct);
            _log.LogWarning(
                "KAN-25 PremiumCloud render queued: reason={Reason} hash={Hash}",
                phaseY.Reason, entry.RequestHash);
            return Accepted(new
            {
                queued         = true,
                reason         = phaseY.Reason,
                operatorAction = phaseY.OperatorAction,
                requestHash    = entry.RequestHash,
                queuedAtUtc    = entry.QueuedAtUtc,
                ledgerPath     = Path.Combine(_opts.OutputRoot, "pending-render.json")
            });
        }

        var result = await _renderer.RenderAsync(request, ct);
        if (!result.Success)
        {
            _log.LogError("M.1 render failed: stage={Stage} detail={Detail}", result.FailureStage, result.FailureDetail);
            return StatusCode(502, result);
        }
        return Ok(result);
    }

    [HttpGet("phase-y/pending")]
    public async Task<IActionResult> PhaseYPending(CancellationToken ct)
    {
        var entries = await _phaseYLedger.ListAsync(ct);
        return Ok(new { count = entries.Count, entries });
    }

    [HttpPost("manual-accept")]
    public async Task<IActionResult> ManualAccept([FromBody] ManualAcceptRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Operator))
            return BadRequest(new { error = "operator-required" });

        var path = Path.Combine(_opts.OutputRoot, "acceptance.json");
        if (!System.IO.File.Exists(path))
            return NotFound(new { error = "acceptance-missing", hint = "Run /verify first." });

        var json = await System.IO.File.ReadAllTextAsync(path, ct);
        var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        var report = JsonSerializer.Deserialize<AcceptanceReport>(json, opts)
                     ?? throw new InvalidOperationException("acceptance.json is unreadable.");

        var updatedChecks = report.Checks.Select(c =>
            c.Id == "#9"
                ? c with { Passed = req.Confirmed, Note = $"operator={req.Operator}; verdict={(req.Confirmed ? "approved" : "rejected")}; comment={req.Comment}" }
                : c).ToArray();

        var pending = updatedChecks.Count(c => c.Passed is null);
        var allOk   = updatedChecks.All(c => c.Passed == true);
        var updated = report with
        {
            Checks        = updatedChecks,
            ManualPending = pending,
            AllPassed     = allOk,
            VerifiedAtUtc = DateTime.UtcNow.ToString("O")
        };
        await System.IO.File.WriteAllTextAsync(path, JsonSerializer.Serialize(updated, opts), ct);
        return Ok(updated);
    }

    public sealed record ManualAcceptRequest(string Operator, bool Confirmed, string? Comment);
}
