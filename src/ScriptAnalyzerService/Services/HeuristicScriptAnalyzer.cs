using SharedLibrary.Director;

namespace ScriptAnalyzerService.Services;

public interface IScriptAnalyzer
{
    ScriptAnalysis Analyze(string scriptId, IReadOnlyList<DirectorBeat> beats);
}

/// <summary>
/// Pure heuristic analyzer — no LLM, fully deterministic. Computes:
///   * BeatDensity:   beats-per-minute over 30-second sliding windows.
///   * EmotionArc:    one point per beat (mid-beat time, beat emotion, intensity from kind).
///   * SpeakerShare:  total dialogue seconds per speaker, normalised.
///   * Pacing:        per-scene beat count, total seconds, average beat duration.
/// </summary>
public sealed class HeuristicScriptAnalyzer : IScriptAnalyzer
{
    private const double DensityWindowSec = 30.0;

    private static readonly Dictionary<string, double> EmotionIntensity = new(StringComparer.OrdinalIgnoreCase)
    {
        ["calm"] = 0.20, ["serene"] = 0.20, ["devotional"] = 0.35, ["reflective"] = 0.30,
        ["sad"] = 0.55, ["mournful"] = 0.65, ["fear"] = 0.70, ["doubt"] = 0.50,
        ["anger"] = 0.85, ["rage"] = 0.95, ["tense"] = 0.75, ["urgent"] = 0.80,
        ["joy"] = 0.65, ["triumphant"] = 0.85, ["heroic"] = 0.85, ["awe"] = 0.75,
        ["mystical"] = 0.55, ["revelation"] = 0.80, ["epic"] = 0.90,
        ["neutral"] = 0.40
    };

    private static readonly Dictionary<string, double> KindBoost = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dialogue"] = 0.00,
        ["action"] = 0.10,
        ["establishing"] = -0.05,
        ["visual"] = 0.00,
        ["transition"] = -0.10,
        ["revelation"] = 0.10
    };

    public ScriptAnalysis Analyze(string scriptId, IReadOnlyList<DirectorBeat> beats)
    {
        if (beats is null || beats.Count == 0)
        {
            return new ScriptAnalysis(
                ScriptId: scriptId,
                TotalBeats: 0,
                TotalScenes: 0,
                TotalDurationSec: 0,
                DialogueRatio: 0,
                Density: Array.Empty<BeatDensityPoint>(),
                EmotionArc: Array.Empty<EmotionArcPoint>(),
                SpeakerBalance: Array.Empty<SpeakerShare>(),
                Pacing: Array.Empty<ScenePacing>());
        }

        // Cumulative timeline.
        var starts = new double[beats.Count];
        double cum = 0;
        for (int i = 0; i < beats.Count; i++)
        {
            starts[i] = cum;
            cum += Math.Max(0.1, beats[i].DurationSec);
        }
        double total = cum;

        // Density — beats whose mid-point falls inside [t-W/2, t+W/2].
        var density = new List<BeatDensityPoint>();
        if (total > 0)
        {
            int steps = Math.Max(2, (int)Math.Ceiling(total / 2.0)); // sample every 2s
            for (int s = 0; s <= steps; s++)
            {
                double t = total * s / steps;
                double lo = t - DensityWindowSec / 2;
                double hi = t + DensityWindowSec / 2;
                int n = 0;
                for (int i = 0; i < beats.Count; i++)
                {
                    double mid = starts[i] + Math.Max(0.1, beats[i].DurationSec) / 2.0;
                    if (mid >= lo && mid <= hi) n++;
                }
                density.Add(new BeatDensityPoint(Math.Round(t, 3), Math.Round(n * 60.0 / DensityWindowSec, 3)));
            }
        }

        // Emotion arc.
        var arc = new List<EmotionArcPoint>(beats.Count);
        for (int i = 0; i < beats.Count; i++)
        {
            var b = beats[i];
            double mid = starts[i] + Math.Max(0.1, b.DurationSec) / 2.0;
            double baseI = EmotionIntensity.GetValueOrDefault(b.Emotion ?? "neutral", 0.40);
            double boost = KindBoost.GetValueOrDefault(b.Kind ?? "visual", 0.0);
            double inten = Math.Clamp(baseI + boost, 0.0, 1.0);
            arc.Add(new EmotionArcPoint(Math.Round(mid, 3), (b.Emotion ?? "neutral").ToLowerInvariant(), Math.Round(inten, 3)));
        }

        // Speaker balance — only dialogue beats with a speaker.
        var bySpeaker = new Dictionary<string, double>(StringComparer.Ordinal);
        double dialogueSecs = 0;
        foreach (var b in beats)
        {
            if (string.Equals(b.Kind, "dialogue", StringComparison.OrdinalIgnoreCase))
            {
                var sp = string.IsNullOrWhiteSpace(b.Speaker) ? "narrator" : b.Speaker!;
                bySpeaker.TryGetValue(sp, out var cur);
                bySpeaker[sp] = cur + Math.Max(0.1, b.DurationSec);
                dialogueSecs += Math.Max(0.1, b.DurationSec);
            }
        }
        double dialogueRatio = total > 0 ? dialogueSecs / total : 0;
        var speakers = bySpeaker
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => new SpeakerShare(kv.Key, Math.Round(kv.Value, 3),
                Math.Round(dialogueSecs > 0 ? kv.Value / dialogueSecs : 0, 4)))
            .ToList();

        // Pacing per scene — beats grouped, in original order.
        var pacing = new List<ScenePacing>();
        string? curScene = null;
        int sceneStart = 0;
        for (int i = 0; i <= beats.Count; i++)
        {
            string? sid = i < beats.Count ? beats[i].SceneId : null;
            if (sid != curScene)
            {
                if (curScene is not null)
                {
                    int n = i - sceneStart;
                    double sec = 0;
                    for (int j = sceneStart; j < i; j++) sec += Math.Max(0.1, beats[j].DurationSec);
                    pacing.Add(new ScenePacing(curScene, n, Math.Round(sec, 3),
                        n > 0 ? Math.Round(sec / n, 3) : 0));
                }
                curScene = sid;
                sceneStart = i;
            }
        }

        return new ScriptAnalysis(
            ScriptId: scriptId,
            TotalBeats: beats.Count,
            TotalScenes: pacing.Count,
            TotalDurationSec: Math.Round(total, 3),
            DialogueRatio: Math.Round(dialogueRatio, 4),
            Density: density,
            EmotionArc: arc,
            SpeakerBalance: speakers,
            Pacing: pacing);
    }
}
