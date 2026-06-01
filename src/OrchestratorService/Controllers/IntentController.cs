using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Cognitive;

namespace OrchestratorService.Controllers;

/// <summary>
/// COGNITIVE-LOCK Phase 9 — Intent Bus surface.
///
/// GET  /api/cil/intent/options — enumerates valid pace/tone/audience tags.
/// POST /api/cil/intent/apply   — derives a sub-seed and bounded deltas
///                                from (baseSeed, intent).
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/cil/intent")]
public class IntentController : ControllerBase
{
    public sealed record ApplyBody(long BaseSeed, string Pace, string Tone, string Audience);

    [HttpGet("options")]
    public ActionResult<object> Options() => Ok(new
    {
        paces = IntentVector.Paces,
        tones = IntentVector.Tones,
        audiences = IntentVector.Audiences,
        @default = new
        {
            pace = IntentVector.Default.Pace,
            tone = IntentVector.Default.Tone,
            audience = IntentVector.Default.Audience,
        },
    });

    [HttpPost("apply")]
    public ActionResult<object> Apply([FromBody] ApplyBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        IntentVector intent;
        try
        {
            intent = new IntentVector(body.Pace, body.Tone, body.Audience).Validated();
        }
        catch (System.ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }

        var derived = IntentSeedDerivation.WithIntent(body.BaseSeed, intent);
        var deltas  = IntentTranslator.Translate(intent);

        return Ok(new
        {
            intent = new { intent.Pace, intent.Tone, intent.Audience },
            canonicalJson = intent.CanonicalJson(),
            intentDigest = derived.IntentDigest,
            baseSeed = body.BaseSeed,
            derivedSeed = derived.Value,
            deltas = new
            {
                deltas.ParallaxPaceBias,
                deltas.ShotLanguageWarmthBias,
                deltas.DwellTimeMultiplier,
                deltas.AudienceTag,
            },
            reasons = new[] { derived.Reason }.Concat(deltas.Reasons),
        });
    }
}
