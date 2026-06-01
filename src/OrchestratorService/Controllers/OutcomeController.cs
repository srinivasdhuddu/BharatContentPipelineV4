using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Cognitive;

namespace OrchestratorService.Controllers;

/// <summary>
/// COGNITIVE-LOCK Phase 8 — Outcome Prediction surface.
///
/// POST /api/cil/outcome/predict — engagement triple for the supplied
/// audience plus counterfactuals for the other audiences.
/// GET  /api/cil/outcome/audiences — list of supported audience tags.
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/cil/outcome")]
public class OutcomeController : ControllerBase
{
    private static readonly InMemoryCognitiveInferenceCache Cache = new();
    private static readonly OutcomePredictorModel Model = new();

    public sealed record PredictBody(
        string RecipeHash,
        string MultilingualHash,
        string ParallaxHash,
        string CinematicHash,
        string Audience,
        long Seed);

    [HttpGet("audiences")]
    public ActionResult<object> Audiences() => Ok(new { audiences = OutcomeAudiences.All });

    [HttpPost("predict")]
    public ActionResult<object> Predict([FromBody] PredictBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        if (string.IsNullOrEmpty(body.RecipeHash)) return BadRequest(new { error = "recipeHash required" });
        if (string.IsNullOrEmpty(body.CinematicHash)) return BadRequest(new { error = "cinematicHash required" });
        var audience = string.IsNullOrEmpty(body.Audience) ? "family" : body.Audience;

        var input = new OutcomeInput(
            body.RecipeHash, body.MultilingualHash ?? "", body.ParallaxHash ?? "",
            body.CinematicHash, audience);
        var p = CILBus.Predict(Model, input, body.Seed, Cache);

        return Ok(new
        {
            top = new
            {
                audience = audience,
                engagement = p.Top.Value,
                p.Top.Score,
                p.Top.Reasons,
            },
            counterfactual = p.Counterfactual is null ? null : new
            {
                engagement = p.Counterfactual.Value,
                p.Counterfactual.Score,
                p.Counterfactual.Reasons,
            },
            allScores = p.AllScores.Select(c => new { engagement = c.Value, c.Score, c.Reasons }),
            topGap = p.TopGap,
            cognitiveDigest = p.CognitiveDigest,
            model = new { p.Model.Name, p.Model.SemVer, p.Model.WeightsHash, token = p.Model.Token },
            reason = p.Reason,
        });
    }
}
