// RCOS-L8 (KAN-351) — World synthesis controller.
//
//   POST /api/world-synthesis/kurukshetra
//     { jobId, seedHashBlake2b, scaleTier }
//     -> signed WorldSynthesisBundle (look-dev MUST clear floor).
//
// Ns: cinema.rcos.world

using Microsoft.AspNetCore.Authorization;
using System;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Intelligence.WorldSynthesis.V1;
using SharedLibrary.Security;

namespace OrchestratorService.Controllers;

[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/world-synthesis")]
public sealed class WorldSynthesisController : ControllerBase
{
    private const string Ns = "cinema.rcos.world";

    private readonly IKeyProvider _keyProvider;

    // P1.5 — receipt-signing keys arrive through IKeyProvider (charter triple
    // in Development; env-bound triple in non-Development).
    public WorldSynthesisController(IKeyProvider keyProvider)
    {
        _keyProvider = keyProvider ?? throw new ArgumentNullException(nameof(keyProvider));
    }

    public sealed record KurukshetraRequest(
        string? JobId,
        string? SeedHashBlake2b,
        WorldScaleTier ScaleTier);

    public sealed record KurukshetraResponse(
        string Ns,
        WorldSynthesisBundle Bundle,
        bool VerifiedAfterSign);

    [HttpPost("kurukshetra")]
    public IActionResult Kurukshetra([FromBody] KurukshetraRequest req)
    {
        if (req is null) return BadRequest(new { ns = Ns, reason = $"{Ns}|body-empty" });
        if (string.IsNullOrWhiteSpace(req.JobId))
            return BadRequest(new { ns = Ns, reason = $"{Ns}|jobId-empty" });
        if (string.IsNullOrWhiteSpace(req.SeedHashBlake2b))
            return BadRequest(new { ns = Ns, reason = $"{Ns}|seedHash-empty" });

        var keys = _keyProvider.GetReceiptSigningKeys();
        WorldSynthesisBundle bundle;
        try
        {
            bundle = KurukshetraWorldSynthesizer.Synthesise(
                jobId: req.JobId!,
                seedHashBlake2b: req.SeedHashBlake2b!,
                scaleTier: req.ScaleTier,
                d: keys.D, eExp: keys.E, n: keys.N);
        }
        catch (Exception ex)
        {
            return BadRequest(new { ns = Ns, reason = ex.Message });
        }
        bool verified = WorldSynthesisBundleSigner.Verify(bundle, keys.E, keys.N);
        return Ok(new KurukshetraResponse(Ns, bundle, verified));
    }
}
