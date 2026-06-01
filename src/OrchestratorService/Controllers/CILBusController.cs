using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Cognitive;

namespace OrchestratorService.Controllers;

/// <summary>
/// COGNITIVE-LOCK Phase 7 — CIL Bus surface.
///
/// Endpoints (proposal-only, never authoritative):
///   POST /api/cil/bus/predict          -> echo-ranker prediction
///   GET  /api/cil/bus/cache-stats      -> hit / miss counters
/// </summary>
[Authorize(Roles = BharatRoles.AdminOnly)]
[ApiController]
[Route("api/cil/bus")]
public class CILBusController : ControllerBase
{
    // Process-singleton cache so two posts with identical bodies see
    // a hit on the second call. Phase 12 swaps in a real budget gate.
    private static readonly InMemoryCognitiveInferenceCache Cache = new();
    private static readonly EchoCandidateRankerModel Model = new();

    public sealed record PredictBody(string Topic, List<string> Candidates, long Seed);

    [HttpPost("predict")]
    public ActionResult<object> Predict([FromBody] PredictBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        if (body.Candidates is null || body.Candidates.Count == 0)
            return BadRequest(new { error = "at least one candidate required" });

        var input = new EchoCandidateRankerModel.Input(body.Topic ?? "", body.Candidates);
        var p = CILBus.Predict(Model, input, body.Seed, Cache);
        return Ok(new
        {
            top = new { p.Top.Value, p.Top.Score, p.Top.Reasons },
            allScores = p.AllScores,
            topGap = p.TopGap,
            counterfactual = p.Counterfactual is null ? null
                : new { p.Counterfactual.Value, p.Counterfactual.Score, p.Counterfactual.Reasons },
            cognitiveDigest = p.CognitiveDigest,
            model = new { p.Model.Name, p.Model.SemVer, p.Model.WeightsHash, p.Model.TrainedOnSeed, token = p.Model.Token },
            reason = p.Reason,
        });
    }

    [HttpGet("cache-stats")]
    public ActionResult<object> CacheStats() =>
        Ok(new { hitCount = Cache.HitCount, missCount = Cache.MissCount });
}
