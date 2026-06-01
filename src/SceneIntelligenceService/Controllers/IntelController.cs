using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SceneIntelligenceService.Models;
using SceneIntelligenceService.Services;
using SharedLibrary.Models.World;

namespace SceneIntelligenceService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/intel")]
public sealed class IntelController : ControllerBase
{
    private readonly IReasoningEngine _reason;
    private readonly IContinuityEngine _continuity;
    private readonly IPlanBuilder _plan;
    private readonly INeuralStoryboardCache _nsc;

    public IntelController(
        IReasoningEngine reason,
        IContinuityEngine continuity,
        IPlanBuilder plan,
        INeuralStoryboardCache nsc)
    {
        _reason = reason;
        _continuity = continuity;
        _plan = plan;
        _nsc = nsc;
    }

    [HttpPost("reason")]
    public ActionResult<ReasonResponse> Reason([FromBody] ReasonRequest req)
    {
        if (req?.Script is null) return BadRequest("Script required.");
        return Ok(new ReasonResponse(_reason.Reason(req.Script)));
    }

    [HttpPost("continuity")]
    public ActionResult<ContinuityResponse> Continuity([FromBody] ContinuityRequest req)
    {
        if (req?.Script is null || req.Reasoning is null) return BadRequest("Script and Reasoning required.");
        return Ok(new ContinuityResponse(_continuity.BuildEdges(req.Script, req.Reasoning)));
    }

    [HttpPost("plan")]
    public ActionResult<PlanResponse> Plan([FromBody] PlanRequest req)
    {
        if (req?.Script is null || req.Reasoning is null || req.Continuity is null)
            return BadRequest("Script, Reasoning and Continuity required.");

        var result = _plan.Build(req.Script, req.Reasoning, req.Continuity, req.Style, req.ExistingAssets);
        return Ok(new PlanResponse(
            result.Plan,
            result.ReuseCount,
            result.RegenerateCount,
            result.MissingCount,
            result.ReusePercent));
    }

    /// <summary>
    /// Composes the full WorldState up to (and including) the Plan layer.
    /// Looks up the Neural Storyboard Cache and returns the match even when no fork
    /// is executed — caller (Orchestrator) decides whether to fork.
    /// </summary>
    [HttpPost("worldstate/build")]
    public ActionResult<BuildWorldStateResponse> BuildWorldState([FromBody] BuildWorldStateRequest req)
    {
        if (req?.Script is null) return BadRequest("Script required.");

        var reasoning = _reason.Reason(req.Script);
        var continuity = _continuity.BuildEdges(req.Script, reasoning);
        var planResult = _plan.Build(req.Script, reasoning, continuity, req.Style, req.ExistingAssets);

        var ws = new WorldState(
            JobId: req.JobId,
            Version: req.Version,
            ParentVersion: req.ParentVersion,
            ContentHash: "",                       // caller (or store) computes canonical hash
            CreatedAt: DateTime.UtcNow,
            RenderModes: req.RenderModes,
            Script: req.Script,
            Reasoning: reasoning,
            Continuity: continuity,
            Style: req.Style,
            Plan: planResult.Plan);

        var nsc = _nsc.Lookup(ws);

        return Ok(new BuildWorldStateResponse(
            WorldState: ws,
            ReuseCount: planResult.ReuseCount,
            RegenerateCount: planResult.RegenerateCount,
            MissingCount: planResult.MissingCount,
            EstimatedCostUsd: planResult.Plan.EstimatedCostUsd,
            NscLookup: nsc));
    }

    [HttpPost("nsc/register")]
    public IActionResult NscRegister([FromBody] NscRegisterRequest req)
    {
        if (req?.WorldState is null) return BadRequest("WorldState required.");
        _nsc.Register(req.WorldState);
        return Ok(new { registered = true, count = _nsc.Count });
    }

    [HttpPost("nsc/lookup")]
    public ActionResult<NscLookupResult> NscLookup([FromBody] NscLookupRequest req)
    {
        if (req?.WorldState is null) return BadRequest("WorldState required.");
        return Ok(_nsc.Lookup(req.WorldState));
    }
}
