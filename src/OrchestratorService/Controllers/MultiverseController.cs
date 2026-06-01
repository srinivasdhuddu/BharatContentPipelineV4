// RCOS-L7.5 (KAN-365) — Cinematic multiverse controller.
//
//   POST /api/multiverse/explore
//     { jobId, beatIndex, parentSeedHashBlake2b, variantCount }
//     -> signed MultiverseSelectionBundle. variantCount MUST be 5..20.
//
// Ns: cinema.rcos.multiverse

using Microsoft.AspNetCore.Authorization;
using System;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Intelligence.Multiverse.V1;
using SharedLibrary.Security;

namespace OrchestratorService.Controllers;

[Authorize(Roles = BharatRoles.AdminOnly)]
[ApiController]
[Route("api/multiverse")]
public sealed class MultiverseController : ControllerBase
{
    private const string Ns = "cinema.rcos.multiverse";

    private readonly IKeyProvider _keyProvider;

    // P1.5 — receipt-signing keys via IKeyProvider.
    public MultiverseController(IKeyProvider keyProvider)
    {
        _keyProvider = keyProvider ?? throw new ArgumentNullException(nameof(keyProvider));
    }

    public sealed record ExploreRequest(
        string? JobId,
        int BeatIndex,
        string? ParentSeedHashBlake2b,
        int VariantCount);

    public sealed record ExploreResponse(
        string Ns,
        MultiverseSelectionBundle Bundle,
        bool VerifiedAfterSign);

    [HttpPost("explore")]
    public IActionResult Explore([FromBody] ExploreRequest req)
    {
        if (req is null) return BadRequest(new { ns = Ns, reason = $"{Ns}|body-empty" });
        if (string.IsNullOrWhiteSpace(req.JobId))
            return BadRequest(new { ns = Ns, reason = $"{Ns}|jobId-empty" });
        if (req.BeatIndex < 0)
            return BadRequest(new { ns = Ns, reason = $"{Ns}|beatIndex-negative" });
        if (string.IsNullOrWhiteSpace(req.ParentSeedHashBlake2b))
            return BadRequest(new { ns = Ns, reason = $"{Ns}|parentSeedHash-empty" });
        if (req.VariantCount < MultiverseSelectionBundle.MinVariantCount ||
            req.VariantCount > MultiverseSelectionBundle.MaxVariantCount)
        {
            return BadRequest(new
            {
                ns = Ns,
                reason = $"{Ns}|variant-count-out-of-charter-range:{req.VariantCount}",
                min = MultiverseSelectionBundle.MinVariantCount,
                max = MultiverseSelectionBundle.MaxVariantCount,
            });
        }

        var keys = _keyProvider.GetReceiptSigningKeys();
        MultiverseSelectionBundle bundle;
        try
        {
            bundle = CinematicMultiverseExplorer.Explore(
                jobId: req.JobId!,
                beatIndex: req.BeatIndex,
                parentSeedHashBlake2b: req.ParentSeedHashBlake2b!,
                variantCount: req.VariantCount,
                d: keys.D, eExp: keys.E, n: keys.N);
        }
        catch (Exception ex)
        {
            return BadRequest(new { ns = Ns, reason = ex.Message });
        }

        bool verified = MultiverseSelectionBundleSigner.Verify(bundle, keys.E, keys.N);
        return Ok(new ExploreResponse(Ns, bundle, verified));
    }
}
