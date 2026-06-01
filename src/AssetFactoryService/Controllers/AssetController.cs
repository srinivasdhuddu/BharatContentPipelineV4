using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using AssetFactoryService.Services;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models.World;

namespace AssetFactoryService.Controllers;

// ─── DTOs ────────────────────────────────────────────────────────────────────
// High-level "smart" asset request shapes consumed by AssetIntelligenceService
// (AI.0+). These are intentionally decoupled from the low-level GPT-Image DTOs
// in CharacterImageController / SceneImageController — those stay for direct
// ContentService → AssetFactoryService one-shot renders. The endpoints in
// AssetController go through IAssetFactory.ProduceAsync which runs the full
// Reuse → Mesh-Delta → Generate → Validate → StyleMatch → NativityGuard pipeline.

public sealed record AssetCharacterRequest(
    string Name,
    string? Behavior,
    string? Nativity,
    IReadOnlyList<string>? Tags,
    StyleProfile? Style,
    long? Seed,
    string? PlanItemId);

public sealed record AssetSceneRequest(
    string Name,
    string? Behavior,
    string? Nativity,
    IReadOnlyList<string>? Tags,
    StyleProfile? Style,
    long? Seed,
    string? PlanItemId);

public sealed record AssetRefineRequest(
    Guid BaseAssetId,
    string? Behavior,
    string? Nativity,
    IReadOnlyList<string>? Tags,
    StyleProfile? Style,
    string? PlanItemId);

public sealed record AssetEnvelope(
    string Outcome,                 // Generated | Reused | MeshDelta | Failed
    Guid? AssetId,
    string? Path,
    string Category,
    string Name,
    string? Nativity,
    IReadOnlyList<string> Tags,
    double? StyleMatch,
    double? NativityMatch,
    bool Verified,
    Guid? BaseAssetId,
    int Attempts,
    decimal CostUsd,
    IReadOnlyList<string> Trace);

/// <summary>
/// CL.6 — AssetIntelligenceService-facing façade for AssetFactoryService.
///
/// Three high-level endpoints that AI.0+ calls during the asset sub-pipeline:
///   • POST /api/assets/character — request a character asset (portrait / sprite / pose).
///   • POST /api/assets/scene     — request a scene-image asset.
///   • POST /api/assets/refine    — register a mesh delta over an existing asset.
///
/// Delegates to <see cref="IAssetFactory"/> (which already short-circuits on reuse +
/// mesh-delta before spending compute) and <see cref="IAssetMeshStore"/> for the
/// refine path. Per §2.6 Microservice Independence Rule, AssetIntelligenceService
/// will reach this controller via HTTP only — no compile-time coupling.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/assets")]
public sealed class AssetController : ControllerBase
{
    private readonly IAssetFactory _factory;
    private readonly IAssetRegistry _registry;
    private readonly IAssetMeshStore _mesh;
    private readonly ILogger<AssetController> _log;

    public AssetController(
        IAssetFactory factory,
        IAssetRegistry registry,
        IAssetMeshStore mesh,
        ILogger<AssetController> log)
    {
        _factory = factory;
        _registry = registry;
        _mesh = mesh;
        _log = log;
    }

    [HttpPost("character")]
    public Task<ActionResult<AssetEnvelope>> Character([FromBody] AssetCharacterRequest req, CancellationToken ct)
        => ProduceAsync("character", req?.Name, req?.Behavior, req?.Nativity,
            req?.Tags, req?.Style, req?.Seed, req?.PlanItemId, ct);

    [HttpPost("scene")]
    public Task<ActionResult<AssetEnvelope>> Scene([FromBody] AssetSceneRequest req, CancellationToken ct)
        => ProduceAsync("scene", req?.Name, req?.Behavior, req?.Nativity,
            req?.Tags, req?.Style, req?.Seed, req?.PlanItemId, ct);

    /// <summary>
    /// Refine an existing asset: register a mesh delta carrying the new
    /// behavior / tags / nativity over the same visual base. No generation —
    /// the delta is a deterministic parameter overlay (cost = $0).
    /// </summary>
    [HttpPost("refine")]
    public ActionResult<AssetEnvelope> Refine([FromBody] AssetRefineRequest req)
    {
        if (req is null || req.BaseAssetId == Guid.Empty)
            return BadRequest("BaseAssetId is required.");

        var baseAsset = _registry.Get(req.BaseAssetId);
        if (baseAsset is null)
            return NotFound($"Asset {req.BaseAssetId} not found in registry.");

        var parameters = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["behavior"] = req.Behavior ?? "default",
            ["style"]    = req.Style?.Id ?? "default",
            ["nativity"] = req.Nativity ?? baseAsset.Nativity ?? "-",
            ["tags"]     = string.Join(',', req.Tags ?? Array.Empty<string>()),
        };

        // Treat the existing asset's id as the mesh-base id for the delta.
        var delta = _mesh.RegisterDelta(req.BaseAssetId, parameters);
        var trace = new List<string> { $"refine: delta {delta.DeltaId} over base {req.BaseAssetId}" };

        var newId = Guid.NewGuid();
        var refined = new AssetRecord(
            AssetId:         newId,
            Category:        baseAsset.Category,
            Name:            baseAsset.Name,
            Nativity:        req.Nativity ?? baseAsset.Nativity,
            Tags:            req.Tags ?? baseAsset.Tags,
            Path:            $"{baseAsset.Path}#delta/{delta.DeltaId:N}",
            ContentHash:     $"delta:{delta.DeltaId:N}",
            StyleMatch:      baseAsset.StyleMatch,
            NativityMatch:   baseAsset.NativityMatch,
            Verified:        false,
            UseCount:        1,
            LastUsedAtUtc:   DateTime.UtcNow,
            PerformanceScore: baseAsset.PerformanceScore,
            BaseAssetId:     baseAsset.AssetId,
            AppliedDeltas:   new[] { delta.DeltaId.ToString("N") },
            Seed:            baseAsset.Seed);
        _registry.Add(refined);

        _log.LogInformation("Refine: base={BaseId} delta={DeltaId} -> new={NewId}",
            req.BaseAssetId, delta.DeltaId, newId);

        return Ok(ToEnvelope(FactoryOutcome.MeshDelta, refined, trace, attempts: 0, costUsd: 0m));
    }

    // ─── helpers ───────────────────────────────────────────────────────────
    private async Task<ActionResult<AssetEnvelope>> ProduceAsync(
        string category, string? name, string? behavior, string? nativity,
        IReadOnlyList<string>? tags, StyleProfile? style, long? seed, string? planItemId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name))
            return BadRequest("Name is required.");

        var factoryReq = new FactoryRequest(
            PlanItemId: string.IsNullOrWhiteSpace(planItemId) ? Guid.NewGuid().ToString("N") : planItemId!,
            Category:   category,
            Name:       name,
            Behavior:   behavior,
            Nativity:   nativity,
            Tags:       tags ?? Array.Empty<string>(),
            Style:      style,
            Seed:       seed);

        var result = await _factory.ProduceAsync(factoryReq, ct);

        _log.LogInformation(
            "Asset produce: category={Category} name={Name} outcome={Outcome} attempts={Attempts} cost={Cost:0.0000}",
            category, name, result.Outcome, result.Attempts, result.CostUsd);

        if (result.Outcome == FactoryOutcome.Failed || result.Asset is null)
            return StatusCode(StatusCodes.Status502BadGateway,
                ToEnvelope(result.Outcome, asset: null,
                    trace: result.Trace, attempts: result.Attempts, costUsd: result.CostUsd,
                    fallbackCategory: category, fallbackName: name));

        return Ok(ToEnvelope(result.Outcome, result.Asset, result.Trace, result.Attempts, result.CostUsd));
    }

    private static AssetEnvelope ToEnvelope(
        FactoryOutcome outcome,
        AssetRecord? asset,
        IReadOnlyList<string> trace,
        int attempts,
        decimal costUsd,
        string? fallbackCategory = null,
        string? fallbackName = null)
        => new(
            Outcome:       outcome.ToString(),
            AssetId:       asset?.AssetId,
            Path:          asset?.Path,
            Category:      asset?.Category ?? fallbackCategory ?? "",
            Name:          asset?.Name     ?? fallbackName     ?? "",
            Nativity:      asset?.Nativity,
            Tags:          asset?.Tags ?? Array.Empty<string>(),
            StyleMatch:    asset?.StyleMatch,
            NativityMatch: asset?.NativityMatch,
            Verified:      asset?.Verified ?? false,
            BaseAssetId:   asset?.BaseAssetId,
            Attempts:      attempts,
            CostUsd:       costUsd,
            Trace:         trace ?? Array.Empty<string>());
}
