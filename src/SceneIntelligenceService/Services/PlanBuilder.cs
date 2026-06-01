using SharedLibrary.Models.World;

namespace SceneIntelligenceService.Services;

/// <summary>
/// Represents an asset already present in the library (e.g. returned by
/// AssetFactory/MediaService) that the planner can consider for reuse.
/// Slice 4 accepts this as a caller-provided list; Slice 5 will wire a real search.
/// </summary>
public sealed record ExistingAssetCandidate(
    Guid AssetId,
    string Category,
    string Name,
    string? Nativity,
    IReadOnlyList<string> Tags,
    double StyleMatch);      // pre-computed vs current StyleProfile (0..1)

public interface IPlanBuilder
{
    PlanBuildResult Build(
        ScriptLayer script,
        ReasoningLayer reasoning,
        ContinuityLayer continuity,
        StyleProfile? style,
        IReadOnlyList<ExistingAssetCandidate>? existingAssets);
}

public sealed record PlanBuildResult(
    PlanLayer Plan,
    int ReuseCount,
    int RegenerateCount,
    int MissingCount,
    double ReusePercent);

/// <summary>
/// Deterministic plan builder: walks reasoning per scene, emits one environment
/// item + one per character entity + optional weather FX + one voice item per scene;
/// runs PlanDiff against the caller-provided existing-asset candidates using a
/// name+category+nativity match plus a styleMatch >= 0.75 reuse threshold.
/// </summary>
public sealed class DefaultPlanBuilder : IPlanBuilder
{
    private const double ReuseStyleMatchThreshold = 0.75;
    private readonly ICostEstimator _cost;

    public DefaultPlanBuilder(ICostEstimator cost) => _cost = cost;

    public PlanBuildResult Build(
        ScriptLayer script,
        ReasoningLayer reasoning,
        ContinuityLayer continuity,
        StyleProfile? style,
        IReadOnlyList<ExistingAssetCandidate>? existingAssets)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(reasoning);
        ArgumentNullException.ThrowIfNull(continuity);

        var existing = existingAssets ?? Array.Empty<ExistingAssetCandidate>();
        var items = new List<AssetPlanItem>();
        var edges = new List<DependencyEdge>();

        int reuse = 0, regenerate = 0, missing = 0;
        decimal total = 0m;

        foreach (var scene in script.Scenes.OrderBy(s => s.Index))
        {
            if (!reasoning.PerScene.TryGetValue(scene.Id, out var r)) continue;

            // Environment item
            var envId = $"{scene.Id}:env";
            items.Add(Classify(envId, "environment", r.Environment, nativity: null,
                new[] { "environment", r.Terrain, r.Weather.ToString(), r.TimeOfDay.ToString() },
                existing, ref reuse, ref regenerate, ref missing, ref total, scene.DurationSec));

            // Character items
            foreach (var e in r.Entities.Where(e => e.Category == "character"))
            {
                var itemId = $"{scene.Id}:char:{e.Name.ToLowerInvariant()}";
                items.Add(Classify(itemId, "character", e.Name, e.Nativity,
                    new[] { "character", e.Name.ToLowerInvariant() },
                    existing, ref reuse, ref regenerate, ref missing, ref total, scene.DurationSec));
                edges.Add(new DependencyEdge(envId, itemId, "composed_on"));
            }

            // Weather FX
            if (r.Weather is not SharedLibrary.Enums.WeatherState.Clear)
            {
                var wxId = $"{scene.Id}:wx:{r.Weather}";
                items.Add(Classify(wxId, "sprite", r.Weather.ToString(), nativity: null,
                    new[] { "weather", r.Weather.ToString() },
                    existing, ref reuse, ref regenerate, ref missing, ref total, scene.DurationSec));
                edges.Add(new DependencyEdge(envId, wxId, "overlays"));
            }

            // Voice track
            var voiceId = $"{scene.Id}:voice";
            items.Add(Classify(voiceId, "voice", "narration", nativity: null,
                new[] { "voice", "narration" },
                existing, ref reuse, ref regenerate, ref missing, ref total, scene.DurationSec));
        }

        // Continuity-driven dependency edges (carried residue binds scene envs).
        foreach (var edge in continuity.Edges.Where(e => e.CarriedState.Count > 0))
        {
            edges.Add(new DependencyEdge(
                $"{edge.FromSceneId}:env", $"{edge.ToSceneId}:env",
                $"residue:{string.Join(',', edge.CarriedState.Select(kv => $"{kv.Key}={kv.Value}"))}"));
        }

        // Ranking — fixed-weights v1 (Slice 5 will plug bandit feedback in).
        var ranking = items.ToDictionary(
            i => i.Id,
            i => i.State == PlanItemState.Reuse ? 1.0
                 : i.State == PlanItemState.Regenerate ? 0.6 : 0.4);

        var plan = new PlanLayer(
            Items: items,
            DependencyGraph: edges,
            Ranking: ranking,
            EstimatedCostUsd: total,
            Status: PlanStatus.Draft,
            LockedAt: null);

        var reusePct = items.Count == 0 ? 0.0 : (double)reuse / items.Count;
        return new PlanBuildResult(plan, reuse, regenerate, missing, reusePct);
    }

    private AssetPlanItem Classify(
        string id, string category, string name, string? nativity,
        string[] tags,
        IReadOnlyList<ExistingAssetCandidate> existing,
        ref int reuse, ref int regenerate, ref int missing, ref decimal totalCost,
        double? durationSec)
    {
        var match = existing.FirstOrDefault(e =>
            string.Equals(e.Category, category, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase) &&
            (nativity is null || string.Equals(e.Nativity, nativity, StringComparison.OrdinalIgnoreCase)));

        PlanItemState state;
        Guid? resolved = null;
        double? styleMatch = null;

        if (match is null)
        {
            state = PlanItemState.Missing;
            missing++;
            totalCost += _cost.EstimateItem(category, durationSec);
        }
        else if (match.StyleMatch >= ReuseStyleMatchThreshold)
        {
            state = PlanItemState.Reuse;
            resolved = match.AssetId;
            styleMatch = match.StyleMatch;
            reuse++;
            // no generation cost for reuse
        }
        else
        {
            state = PlanItemState.Regenerate;
            resolved = match.AssetId;  // keep reference to the off-style asset
            styleMatch = match.StyleMatch;
            regenerate++;
            totalCost += _cost.EstimateItem(category, durationSec);
        }

        return new AssetPlanItem(
            Id: id,
            Category: category,
            Name: name,
            Behavior: null,
            Nativity: nativity,
            Tags: tags,
            State: state,
            ResolvedAssetId: resolved,
            StyleMatch: styleMatch);
    }
}
