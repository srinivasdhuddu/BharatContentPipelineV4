// RCOS-L8.5 (KAN-355) — Render-path controller.
//
//   POST /api/render-path/plan
//     { jobId, worldId, shotId, scaleTier, heroCollectionTag, [backend, viewTransform, displayDevice, lookdev] }
//     -> signed RealtimeRenderPathBundle
//
// Ns: cinema.rcos.renderpath

using Microsoft.AspNetCore.Authorization;
using System;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Intelligence.RenderPath.V1;
using SharedLibrary.Intelligence.WorldSynthesis.V1;
using SharedLibrary.Security;

namespace OrchestratorService.Controllers;

[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/render-path")]
public sealed class RenderPathController : ControllerBase
{
    private const string Ns = "cinema.rcos.renderpath";

    private readonly IKeyProvider _keyProvider;

    // P1.5 — receipt-signing keys via IKeyProvider.
    public RenderPathController(IKeyProvider keyProvider)
    {
        _keyProvider = keyProvider ?? throw new ArgumentNullException(nameof(keyProvider));
    }

    public sealed record PlanRequest(
        string? JobId,
        string? WorldId,
        string? ShotId,
        WorldScaleTier ScaleTier,
        string? HeroCollectionTag,
        RenderEngineBackend Backend = RenderEngineBackend.EeveeNextVulkan,
        ViewTransform ViewTransform = ViewTransform.AgX,
        DisplayDevice DisplayDevice = DisplayDevice.Rec709,
        string? Lookdev = null);

    public sealed record PlanResponse(string Ns, RealtimeRenderPathBundle Bundle, bool VerifiedAfterSign);

    [HttpPost("plan")]
    public IActionResult Plan([FromBody] PlanRequest req)
    {
        if (req is null) return BadRequest(new { ns = Ns, reason = $"{Ns}|body-empty" });
        if (string.IsNullOrWhiteSpace(req.JobId)) return BadRequest(new { ns = Ns, reason = $"{Ns}|jobId-empty" });
        if (string.IsNullOrWhiteSpace(req.WorldId)) return BadRequest(new { ns = Ns, reason = $"{Ns}|worldId-empty" });
        if (string.IsNullOrWhiteSpace(req.ShotId)) return BadRequest(new { ns = Ns, reason = $"{Ns}|shotId-empty" });
        if (string.IsNullOrWhiteSpace(req.HeroCollectionTag)) return BadRequest(new { ns = Ns, reason = $"{Ns}|heroCollection-empty" });

        var keys = _keyProvider.GetReceiptSigningKeys();
        RealtimeRenderPathBundle bundle;
        try
        {
            bundle = RealtimeRenderPathPlanner.Plan(
                jobId: req.JobId!,
                worldId: req.WorldId!,
                shotId: req.ShotId!,
                scaleTier: req.ScaleTier,
                heroCollectionTag: req.HeroCollectionTag!,
                d: keys.D, eExp: keys.E, n: keys.N,
                backend: req.Backend,
                viewTransform: req.ViewTransform,
                displayDevice: req.DisplayDevice,
                lookdev: string.IsNullOrWhiteSpace(req.Lookdev) ? "npr-mythology" : req.Lookdev!);
        }
        catch (Exception ex)
        {
            return BadRequest(new { ns = Ns, reason = ex.Message });
        }
        bool verified = RenderPathBundleSigner.Verify(bundle, keys.E, keys.N);
        return Ok(new PlanResponse(Ns, bundle, verified));
    }
}
