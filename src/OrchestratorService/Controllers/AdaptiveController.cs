using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Cognitive;

namespace OrchestratorService.Controllers;

/// <summary>
/// COGNITIVE-LOCK Phase 10 — Adaptive Policy surface.
///
/// POST /api/cil/adaptive/propose — frozen-model inference only.
/// There is intentionally NO /train endpoint: training is offline,
/// lands as the next pinned modelVersion via deployment.
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/cil/adaptive")]
public class AdaptiveController : ControllerBase
{
    // Process-singleton frozen model trained from a tiny seed trace set.
    // In production this seed trace set is replaced with the offline
    // trace log baked into the deployment image.
    private static readonly InMemoryCognitiveInferenceCache Cache = new();
    private static readonly AdaptivePolicyModel Model = OfflineTrainer.Train(SeedTraces(), seed: 42L);

    private static List<AdaptiveTrace> SeedTraces()
    {
        var s0 = new AdaptiveState("family", "balanced", "neutral");
        var s1 = new AdaptiveState("family", "fast",     "neutral");
        return new()
        {
            new(s0, AdaptiveAction.Hold,     1.0, s0, false),
            new(s0, AdaptiveAction.Hold,     1.0, s0, false),
            new(s0, AdaptiveAction.Shorten,  0.4, s1, false),
            new(s0, AdaptiveAction.Lengthen, 0.1, s0, false),
            new(s1, AdaptiveAction.Shorten,  0.7, s1, true),
            new(s1, AdaptiveAction.Hold,     0.2, s1, true),
        };
    }

    public sealed record ProposeBody(string Audience, string Pace, string Tone, long Seed);

    [HttpGet("model")]
    public ActionResult<object> ModelInfo() => Ok(new
    {
        Model.Version.Name,
        Model.Version.SemVer,
        Model.Version.WeightsHash,
        Model.Version.TrainedOnSeed,
        token = Model.Version.Token,
        states = 27,
        actions = new[] { "shorten", "lengthen", "hold" },
    });

    [HttpPost("propose")]
    public ActionResult<object> Propose([FromBody] ProposeBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        AdaptiveState s;
        try { s = new AdaptiveState(body.Audience, body.Pace, body.Tone).Validated(); }
        catch (System.ArgumentException ex) { return BadRequest(new { error = ex.Message }); }

        var p = CILBus.Predict(Model, s, body.Seed, Cache);

        return Ok(new
        {
            state = new { body.Audience, body.Pace, body.Tone },
            top = new
            {
                action = p.Top.Value.ToString().ToLowerInvariant(),
                qScore = p.Top.Score,
                p.Top.Reasons,
            },
            counterfactual = p.Counterfactual is null ? null : new
            {
                action = p.Counterfactual.Value.ToString().ToLowerInvariant(),
                qScore = p.Counterfactual.Score,
                p.Counterfactual.Reasons,
            },
            qScores = p.AllScores.Select(c => new
            {
                action = c.Value.ToString().ToLowerInvariant(),
                qScore = c.Score,
                c.Reasons,
            }),
            topGap = p.TopGap,
            cognitiveDigest = p.CognitiveDigest,
            model = new { Model.Version.Name, Model.Version.SemVer, Model.Version.WeightsHash, token = Model.Version.Token },
            note = "proposal-only; deterministic kernel may override and reason will say so.",
        });
    }
}
