using SharedLibrary.Enums;
using SharedLibrary.Models.World;

namespace SceneIntelligenceService.Services;

public interface IContinuityEngine
{
    ContinuityLayer BuildEdges(ScriptLayer script, ReasoningLayer reasoning);
}

/// <summary>
/// Builds the directed continuity graph. One edge per adjacent scene pair.
/// Carries weather residue (rain → wet ground), lighting hint, character fatigue
/// on extreme movement, emotional delta, and a transition hint chosen from
/// simple rules. Deterministic; no state outside inputs.
/// </summary>
public sealed class DefaultContinuityEngine : IContinuityEngine
{
    public ContinuityLayer BuildEdges(ScriptLayer script, ReasoningLayer reasoning)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(reasoning);

        var edges = new List<SceneContinuityEdge>();
        var ordered = script.Scenes.OrderBy(s => s.Index).ToList();

        for (int i = 0; i < ordered.Count - 1; i++)
        {
            var from = ordered[i];
            var to   = ordered[i + 1];
            if (!reasoning.PerScene.TryGetValue(from.Id, out var rFrom)) continue;
            reasoning.PerScene.TryGetValue(to.Id, out var rTo);

            // ── Residue carry ────────────────────────────────────────────────
            var carried = new Dictionary<string, string>(StringComparer.Ordinal);

            // Rain/storm leave wet ground for the next scene.
            if (rFrom.Weather is WeatherState.LightRain or WeatherState.HeavyRain or WeatherState.Storm)
                carried["ground"] = "wet";
            if (rFrom.Weather is WeatherState.Snow)
                carried["ground"] = "snow";
            if (rFrom.Weather is WeatherState.Fog)
                carried["visibility"] = "low";

            // Lighting carry.
            if (rFrom.TimeOfDay is TimeOfDay.GoldenHour or TimeOfDay.Dusk)
                carried["lighting"] = "warm_lowangle";
            else if (rFrom.TimeOfDay is TimeOfDay.Night or TimeOfDay.Midnight)
                carried["lighting"] = "low_key";

            // Cloud cover persists if next scene has no explicit weather keyword.
            if (rFrom.Weather == WeatherState.Cloudy && rTo is { Weather: WeatherState.Clear })
                carried["sky"] = "cloudy";

            // ── Character residue ────────────────────────────────────────────
            var charState = new Dictionary<string, string>(StringComparer.Ordinal);
            if (rFrom.Movement >= MovementIntensity.Vigorous)
            {
                foreach (var e in rFrom.Entities.Where(e => e.Category == "character"))
                    charState[e.Id] = "fatigued";
            }

            // ── Emotional delta ──────────────────────────────────────────────
            double delta = rTo is null
                ? 0.0
                : EmotionScore(rTo.DominantEmotion) - EmotionScore(rFrom.DominantEmotion);

            // ── Transition hint ──────────────────────────────────────────────
            TransitionHint hint;
            if (carried.ContainsKey("ground") || carried.ContainsKey("visibility"))
                hint = TransitionHint.WeatherBridge;
            else if (Math.Abs(delta) >= 0.6)
                hint = TransitionHint.WhipPan;
            else if (Math.Abs(delta) >= 0.3)
                hint = TransitionHint.Dissolve;
            else
                hint = TransitionHint.Cut;

            edges.Add(new SceneContinuityEdge(
                FromSceneId: from.Id,
                ToSceneId: to.Id,
                CarriedState: carried,
                CharacterState: charState,
                EmotionalDelta: delta,
                Transition: hint));
        }

        return new ContinuityLayer(edges);
    }

    private static double EmotionScore(EmotionTag t) => t switch
    {
        EmotionTag.Grief   => -1.0,
        EmotionTag.Fear    => -0.8,
        EmotionTag.Anger   => -0.6,
        EmotionTag.Tension => -0.3,
        EmotionTag.Neutral =>  0.0,
        EmotionTag.Calm    =>  0.2,
        EmotionTag.Hope    =>  0.5,
        EmotionTag.Devotion=>  0.6,
        EmotionTag.Wonder  =>  0.7,
        EmotionTag.Joy     =>  0.9,
        EmotionTag.Triumph =>  1.0,
        _ => 0.0
    };
}
