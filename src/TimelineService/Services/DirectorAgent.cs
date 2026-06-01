using SharedLibrary.Enums;
using SharedLibrary.Models.World;

namespace TimelineService.Services;

public sealed record DirectorSuggestion(
    string Id,
    string Kind,
    string SceneId,
    string Rationale,
    IReadOnlyDictionary<string, string> Parameters);

public interface IDirectorAgent
{
    /// <summary>
    /// Innovation #3 — rule-based Director Agent proposing creative edits over a
    /// compiled timeline. Suggestions are deterministic (same world → same list)
    /// and idempotent: accepting the same suggestion twice is a no-op.
    /// </summary>
    IReadOnlyList<DirectorSuggestion> Suggest(WorldState world, TimelineLayer timeline);
}

public sealed class RuleBasedDirectorAgent : IDirectorAgent
{
    // Threshold for "high emotional delta" scene transitions (spec §10 innovation #3).
    private const double EmotionalDeltaCutThreshold = 0.6;

    public IReadOnlyList<DirectorSuggestion> Suggest(WorldState world, TimelineLayer timeline)
    {
        var suggestions = new List<DirectorSuggestion>();
        var scenes     = world.Script?.Scenes ?? Array.Empty<Scene>();
        var reasoning  = world.Reasoning;
        var continuity = world.Continuity;

        // Rule 1 — cut-in on any inbound edge with |emotionalDelta| ≥ threshold.
        if (continuity is not null)
        {
            foreach (var e in continuity.Edges.OrderBy(x => x.ToSceneId, StringComparer.Ordinal))
            {
                if (Math.Abs(e.EmotionalDelta) >= EmotionalDeltaCutThreshold)
                {
                    suggestions.Add(new DirectorSuggestion(
                        Id: $"cut-in:{e.FromSceneId}->{e.ToSceneId}",
                        Kind: "cut-in",
                        SceneId: e.ToSceneId,
                        Rationale: $"|emotionalDelta|={Math.Abs(e.EmotionalDelta):F2} ≥ {EmotionalDeltaCutThreshold:F2}",
                        Parameters: new Dictionary<string, string>
                        {
                            ["from"]  = e.FromSceneId,
                            ["to"]    = e.ToSceneId,
                            ["delta"] = e.EmotionalDelta.ToString("F3", System.Globalization.CultureInfo.InvariantCulture),
                        }));
                }

                // Rule 2 — whip-pan bridge on weather-bridge transitions.
                if (e.Transition == TransitionHint.WeatherBridge)
                {
                    suggestions.Add(new DirectorSuggestion(
                        Id: $"whip-pan:{e.FromSceneId}->{e.ToSceneId}",
                        Kind: "whip-pan-bridge",
                        SceneId: e.ToSceneId,
                        Rationale: "continuity edge tagged WeatherBridge",
                        Parameters: new Dictionary<string, string>
                        {
                            ["from"] = e.FromSceneId,
                            ["to"]   = e.ToSceneId,
                        }));
                }
            }
        }

        // Rule 3 — slow push-in on every Grief-dominant scene.
        if (reasoning is not null)
        {
            foreach (var scene in scenes.OrderBy(s => s.Index))
            {
                if (reasoning.PerScene.TryGetValue(scene.Id, out var sr) &&
                    sr.DominantEmotion == EmotionTag.Grief)
                {
                    suggestions.Add(new DirectorSuggestion(
                        Id: $"slow-push:{scene.Id}",
                        Kind: "slow-push-in",
                        SceneId: scene.Id,
                        Rationale: "dominant emotion = Grief",
                        Parameters: new Dictionary<string, string>
                        {
                            ["zoomStart"] = "1.00",
                            ["zoomEnd"]   = "1.06",
                        }));
                }
            }
        }

        return suggestions;
    }
}
