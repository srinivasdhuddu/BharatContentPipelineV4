// AI.0 / AI.4 — minimal HTTP surface.
//
// POST /api/intelligence/manifests/plan         { jobId, scriptText, primaryLanguage, languages[] }
// GET  /api/intelligence/manifests/{id}/eta     — re-computes ETA against current queue depth
//
// The /api/assets/* prefix is owned by AssetFactoryService (Ocelot route since CL.3);
// AssetIntelligenceService gets /api/intelligence/* per the CL.11 reservation comment.

using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Contracts.Asset.V1;
using SharedLibrary.Intelligence.Assets;

namespace AssetIntelligenceService.Controllers;

[Authorize(Roles = BharatRoles.ViewerOrAbove)]
[ApiController]
[Route("api/intelligence/manifests")]
public sealed class AssetManifestsController(
    IAssetPlanner planner,
    IAvailabilityProbe probe,
    IEtaCalculator eta,
    IReadinessGate gate,
    IAssetWorkerPool pool) : ControllerBase
{
    public sealed record PlanRequest(Guid JobId, string ScriptText, string PrimaryLanguage, IReadOnlyList<string>? Languages);
    public sealed record PlanResponse(AssetManifestV1 Manifest, IReadOnlyList<AssetResolution> Resolutions, EtaRange Eta);

    [HttpPost("plan")]
    public async Task<ActionResult<PlanResponse>> Plan([FromBody] PlanRequest req, CancellationToken ct)
    {
        var manifest = await planner.PlanAsync(
            req.JobId, req.ScriptText ?? "", req.PrimaryLanguage ?? "en",
            req.Languages ?? new[] { req.PrimaryLanguage ?? "en" }, ct);

        await gate.RegisterManifestAsync(manifest, ct);

        var resolutions = new List<AssetResolution>(manifest.Items.Count);
        foreach (var item in manifest.Items)
            resolutions.Add(await probe.ProbeAsync(req.JobId, manifest.Id, item, ct));

        var etaRange = await eta.EstimateAsync(manifest, resolutions, pool.CurrentQueueDepth, ct);
        return Ok(new PlanResponse(manifest, resolutions, etaRange));
    }

    [HttpGet("{manifestId:guid}/eta")]
    public ActionResult<object> Eta(Guid manifestId)
    {
        // Stub today — real impl reads ai.AssetResolutions for the manifest and re-runs the calculator.
        return Ok(new { manifestId, queueDepth = pool.CurrentQueueDepth });
    }
}
