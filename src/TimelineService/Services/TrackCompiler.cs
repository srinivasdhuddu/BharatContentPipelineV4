using SharedLibrary.Enums;
using SharedLibrary.Models.World;
using SharedLibrary.RenderIR;

namespace TimelineService.Services;

public interface ITrackCompiler
{
    /// <summary>
    /// Build AnimationTracks and per-lane FX triggers from the world's plan/assets/reasoning.
    /// Assets without a matching plan item are placed on the default midground lane.
    /// </summary>
    (IReadOnlyList<AnimationTrack> Tracks, IReadOnlyList<FxLane> Fx, double TotalDurationMs)
        Compile(WorldState world);
}

public sealed class DefaultTrackCompiler : ITrackCompiler
{
    private readonly ILaneAssigner _lanes;
    private readonly IBeatSync _beats;
    private readonly IVisemeMapper _visemes;

    public DefaultTrackCompiler(ILaneAssigner lanes, IBeatSync beats, IVisemeMapper visemes)
    {
        _lanes = lanes;
        _beats = beats;
        _visemes = visemes;
    }

    public (IReadOnlyList<AnimationTrack> Tracks, IReadOnlyList<FxLane> Fx, double TotalDurationMs)
        Compile(WorldState world)
    {
        var script     = world.Script     ?? throw new InvalidOperationException("Script layer missing");
        var assets     = world.Assets     ?? throw new InvalidOperationException("Assets layer missing");
        var reasoning  = world.Reasoning;
        var continuity = world.Continuity;
        var plan       = world.Plan;

        // Plan-item lookup (category + tags + behavior + resolved AssetId).
        var planById = plan?.Items.ToDictionary(p => p.Id, StringComparer.Ordinal)
                       ?? new Dictionary<string, AssetPlanItem>(StringComparer.Ordinal);

        // Index scenes for O(1) scene lookups during track emit.
        var scenes = script.Scenes.OrderBy(s => s.Index).ToList();
        var sceneById = scenes.ToDictionary(s => s.Id, StringComparer.Ordinal);

        // First verb per (sceneId, entityId) gives the canonical track action; remaining
        // verbs become Triggers so the renderer can dispatch sub-animations.
        var verbsByScene = reasoning is null
            ? new Dictionary<string, List<VerbEvent>>()
            : reasoning.PerScene.ToDictionary(
                kv => kv.Key,
                kv => kv.Value.Verbs.OrderBy(v => v.StartSec).ToList(),
                StringComparer.Ordinal);

        var tracks = new List<AnimationTrack>();
        var fx     = new List<FxLane>();

        foreach (var scene in scenes)
        {
            var sceneStartMs = scene.StartSec * 1000.0;
            var sceneDurMs   = scene.DurationSec * 1000.0;

            // Every resolved asset gets a track on this scene's slice of the timeline.
            // Slice 6 uses scene-wide extents; Slice 7 will trim by verb duration.
            foreach (var res in assets.Resolved.OrderBy(r => r.PlanItemId, StringComparer.Ordinal))
            {
                planById.TryGetValue(res.PlanItemId, out var item);
                var category = item?.Category ?? "image";
                var tags     = item?.Tags ?? Array.Empty<string>();
                var lane     = _lanes.Assign(category, tags);

                // Pick an action: first verb for any entity id matching this plan item's name,
                // else "idle".
                var (action, easing) = PickAction(verbsByScene, scene.Id, item);

                // Triggers list carries the secondary verbs + continuity state keys, so the
                // renderer can light up wet-ground residue, fatigue posture, etc.
                var triggers = BuildTriggers(verbsByScene, scene.Id, item, continuity);

                var parallax = ParallaxFor(lane);
                var anchor   = AnchorFor(lane);

                // Seed keyframes: start + end. Later slices can densify via phoneme timings.
                var candidates = new List<Keyframe>
                {
                    new(sceneStartMs,                new Dictionary<string, double> { ["opacity"] = 1.0 }),
                    new(sceneStartMs + sceneDurMs,   new Dictionary<string, double> { ["opacity"] = 1.0 }),
                };
                var snapped = _beats.Snap(candidates, script.Beats, scene.Id);

                // Slice 8 — viseme lip-sync lane: if this track is a character and we have
                // phoneme timings, merge 6-viseme keyframes into the character's track.
                if (lane == Lanes.Characters &&
                    script.Phonemes is { Count: > 0 } phonemes &&
                    item is not null)
                {
                    var visemeKfs = _visemes.BuildKeyframes(phonemes, scene.Id, item.Id);
                    if (visemeKfs.Count == 0 && !string.IsNullOrEmpty(item.Name))
                        visemeKfs = _visemes.BuildKeyframes(phonemes, scene.Id, item.Name);

                    if (visemeKfs.Count > 0)
                    {
                        var merged = snapped.Concat(visemeKfs)
                            .OrderBy(k => k.AtMs)
                            .ToList();
                        snapped = merged;
                    }
                }

                tracks.Add(new AnimationTrack(
                    Lane: lane,
                    AssetId: res.AssetId,
                    Action: action,
                    StartMs: sceneStartMs,
                    DurationMs: sceneDurMs,
                    Easing: easing,
                    ParallaxFactor: parallax,
                    Anchor: anchor,
                    Keyframes: snapped,
                    Triggers: triggers));
            }

            // Weather residue FX (lane L2) whenever the scene's weather is wet/rain/snow or
            // the incoming continuity edge carries `ground=wet`.
            var weather = reasoning?.PerScene.TryGetValue(scene.Id, out var sr) == true
                ? sr.Weather
                : WeatherState.Clear;
            var residueKind = WeatherResidueKind(weather);

            var carriedWet = continuity?.Edges
                .Any(e => e.ToSceneId == scene.Id &&
                          e.CarriedState.TryGetValue("ground", out var g) &&
                          g.Equals("wet", StringComparison.OrdinalIgnoreCase)) == true;

            if (residueKind != null || carriedWet)
            {
                fx.Add(new FxLane(
                    Lane: Lanes.WeatherResidue,
                    Kind: residueKind ?? "wet-ground",
                    StartMs: sceneStartMs,
                    DurationMs: sceneDurMs,
                    Intensity: IntensityFor(weather, carriedWet)));
            }
        }

        var totalMs = scenes.Count == 0
            ? 0.0
            : scenes.Max(s => (s.StartSec + s.DurationSec) * 1000.0);

        return (tracks, fx, totalMs);
    }

    private static (string action, string easing) PickAction(
        Dictionary<string, List<VerbEvent>> verbsByScene,
        string sceneId,
        AssetPlanItem? item)
    {
        if (item is null || !verbsByScene.TryGetValue(sceneId, out var verbs))
            return ("idle", "linear");

        var match = verbs.FirstOrDefault(v =>
            string.Equals(v.EntityId, item.Id, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(v.EntityId, item.Name, StringComparison.OrdinalIgnoreCase));

        return match is null
            ? (item.Behavior ?? "idle", "linear")
            : (match.Verb,               match.EasingHint ?? "easeInOut");
    }

    private static IReadOnlyList<string> BuildTriggers(
        Dictionary<string, List<VerbEvent>> verbsByScene,
        string sceneId,
        AssetPlanItem? item,
        ContinuityLayer? continuity)
    {
        var list = new List<string>();

        if (item is not null && verbsByScene.TryGetValue(sceneId, out var verbs))
        {
            foreach (var v in verbs.Skip(1))
            {
                if (string.Equals(v.EntityId, item.Id, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(v.EntityId, item.Name, StringComparison.OrdinalIgnoreCase))
                    list.Add($"verb:{v.Verb}@{v.StartSec:F2}");
            }
        }

        if (continuity is not null && item is not null)
        {
            foreach (var edge in continuity.Edges.Where(e => e.ToSceneId == sceneId))
            {
                if (edge.CharacterState.TryGetValue(item.Id, out var state))
                    list.Add($"state:{state}");
            }
        }

        return list;
    }

    private static double ParallaxFor(int lane) => lane switch
    {
        Lanes.SkyBg          => 0.2,
        Lanes.Midground      => 0.6,
        Lanes.WeatherResidue => 0.8,
        Lanes.Characters     => 1.0,
        Lanes.Props          => 1.0,
        Lanes.Fx             => 1.0,
        _                    => 1.0
    };

    private static string AnchorFor(int lane) => lane switch
    {
        Lanes.SkyBg     => "center-top",
        Lanes.Midground => "center",
        Lanes.Characters=> "bottom-center",
        Lanes.Props     => "bottom-center",
        Lanes.Captions  => "bottom-center",
        _               => "center"
    };

    private static string? WeatherResidueKind(WeatherState w) => w switch
    {
        WeatherState.LightRain  => "rain-light",
        WeatherState.HeavyRain  => "rain-heavy",
        WeatherState.Storm      => "rain-heavy",
        WeatherState.Snow       => "snow",
        WeatherState.Fog        => "fog",
        WeatherState.Sandstorm  => "sandstorm",
        WeatherState.Wet        => "wet-ground",
        _                       => null
    };

    private static double IntensityFor(WeatherState w, bool carriedWet) => w switch
    {
        WeatherState.HeavyRain or WeatherState.Storm or WeatherState.Sandstorm => 1.0,
        WeatherState.LightRain or WeatherState.Snow or WeatherState.Fog        => 0.6,
        WeatherState.Wet                                                        => 0.4,
        _ => carriedWet ? 0.4 : 0.0
    };
}
