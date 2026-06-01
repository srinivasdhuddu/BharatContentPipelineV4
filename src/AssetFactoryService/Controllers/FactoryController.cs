using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using AssetFactoryService.Services;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models.World;

namespace AssetFactoryService.Controllers;

// ─── DTOs ────────────────────────────────────────────────────────────────────
public sealed record ProduceAssetRequest(
    string PlanItemId,
    string Category,
    string Name,
    string? Behavior,
    string? Nativity,
    IReadOnlyList<string> Tags,
    StyleProfile? Style,
    long? Seed);

public sealed record ProduceAssetResponse(
    string Outcome,
    Guid? AssetId,
    string? Path,
    double? StyleMatch,
    double? NativityMatch,
    int Attempts,
    decimal CostUsd,
    IReadOnlyList<string> Trace);

public sealed record RankRequest(
    double StyleMatch,
    double NativityMatch,
    bool Verified,
    DateTime LastUsedAtUtc,
    double PerformanceScore);

public sealed record RankResponse(double Score, RankWeights Weights);

public sealed record FeedbackRequest(
    Guid AssetId,
    string? Niche,
    string? Language,
    string? Mood,
    double Reward);

public sealed record ContextualRankRequest(
    string? Niche,
    string? Language,
    string? Mood,
    double StyleMatch,
    double NativityMatch,
    bool Verified,
    DateTime LastUsedAtUtc,
    double PerformanceScore);

public sealed record ContextualRankResponse(
    double Score,
    IReadOnlyList<double> Theta,
    int ArmCount,
    double Alpha);

public sealed record BanditUpdateRequest(
    string? Niche,
    string? Language,
    string? Mood,
    double StyleMatch,
    double NativityMatch,
    bool Verified,
    DateTime LastUsedAtUtc,
    double PerformanceScore,
    double Reward);

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/factory")]
public sealed class FactoryController : ControllerBase
{
    private readonly IAssetFactory _factory;
    private readonly IAssetRanker _ranker;
    private readonly IBanditFeedbackSink _feedback;
    private readonly ILinUCBBandit _bandit;
    private readonly IAssetRegistry _registry;
    private readonly IAssetMeshStore _mesh;

    public FactoryController(
        IAssetFactory factory,
        IAssetRanker ranker,
        IBanditFeedbackSink feedback,
        ILinUCBBandit bandit,
        IAssetRegistry registry,
        IAssetMeshStore mesh)
    {
        _factory = factory;
        _ranker = ranker;
        _feedback = feedback;
        _bandit = bandit;
        _registry = registry;
        _mesh = mesh;
    }

    [HttpPost("produce")]
    public async Task<ActionResult<ProduceAssetResponse>> Produce([FromBody] ProduceAssetRequest req, CancellationToken ct)
    {
        if (req is null || string.IsNullOrWhiteSpace(req.Category) || string.IsNullOrWhiteSpace(req.Name))
            return BadRequest("Category and Name required.");

        var factoryReq = new FactoryRequest(
            req.PlanItemId, req.Category, req.Name, req.Behavior, req.Nativity,
            req.Tags ?? Array.Empty<string>(), req.Style, req.Seed);

        var result = await _factory.ProduceAsync(factoryReq, ct);

        return Ok(new ProduceAssetResponse(
            Outcome: result.Outcome.ToString(),
            AssetId: result.Asset?.AssetId,
            Path: result.Asset?.Path,
            StyleMatch: result.Asset?.StyleMatch,
            NativityMatch: result.Asset?.NativityMatch,
            Attempts: result.Attempts,
            CostUsd: result.CostUsd,
            Trace: result.Trace));
    }

    [HttpPost("rank")]
    public ActionResult<RankResponse> Rank([FromBody] RankRequest req)
    {
        if (req is null) return BadRequest();
        var score = _ranker.Score(
            new RankInputs(req.StyleMatch, req.NativityMatch, req.Verified, req.LastUsedAtUtc, req.PerformanceScore),
            DateTime.UtcNow);
        return Ok(new RankResponse(score, _ranker.Weights));
    }

    [HttpPost("feedback")]
    public IActionResult Feedback([FromBody] FeedbackRequest req)
    {
        if (req is null) return BadRequest();
        _feedback.Record(new BanditEvent(req.AssetId, req.Niche, req.Language, req.Mood, req.Reward, DateTime.UtcNow));
        return Ok(new { recorded = true, count = _feedback.Count });
    }

    [HttpGet("registry")]
    public ActionResult<object> Registry()
        => Ok(new { count = _registry.Count, items = _registry.All() });

    [HttpGet("mesh/stats")]
    public ActionResult<object> MeshStats()
        => Ok(new { bases = _mesh.BaseCount, deltas = _mesh.DeltaCount });

    [HttpPost("rank/contextual")]
    public ActionResult<ContextualRankResponse> ContextualRank([FromBody] ContextualRankRequest req)
    {
        if (req is null) return BadRequest();
        var inputs = new RankInputs(req.StyleMatch, req.NativityMatch, req.Verified, req.LastUsedAtUtc, req.PerformanceScore);
        var score = _bandit.Score(req.Niche, req.Language, req.Mood, inputs, DateTime.UtcNow);
        var theta = _bandit.Theta(req.Niche, req.Language, req.Mood);
        return Ok(new ContextualRankResponse(score, theta, _bandit.ArmCount, _bandit.Alpha));
    }

    [HttpPost("bandit/update")]
    public IActionResult BanditUpdate([FromBody] BanditUpdateRequest req)
    {
        if (req is null) return BadRequest();
        var inputs = new RankInputs(req.StyleMatch, req.NativityMatch, req.Verified, req.LastUsedAtUtc, req.PerformanceScore);
        _bandit.Update(req.Niche, req.Language, req.Mood, inputs, req.Reward, DateTime.UtcNow);
        return Ok(new { arms = _bandit.ArmCount });
    }
}
