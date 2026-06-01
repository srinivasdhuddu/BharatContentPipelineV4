using SharedLibrary.Director;

namespace MotionDirectorService.Services;

public interface IMotionDirector
{
    ShotPlan Plan(ShotPlanRequest req);
}

/// <summary>
/// Deterministic, rule-based director. Same input → byte-identical ShotPlan
/// → identical CognitiveBundleHash → caller can short-circuit to cache.
/// No LLMs, no randomness, no clocks.
///
/// Engine selection (priority order, short-circuit on first match):
///   1. Override in <c>req.Overrides[beatId]</c>          → that engine.
///   2. Kind == "dialogue":
///        - characters.Count == 1, intensity ≥ 0.55       → TalkingCharacter3D
///        - else                                          → TalkingCharacter2D
///   3. Kind == "action"                                  → Cinematic3D
///   4. Kind == "revelation"                              → Parallax2_5D push-in
///   5. Kind == "establishing"                            → Parallax2_5D
///   6. Kind == "transition" + duration &lt; 1.5s         → Slideshow (hard cut)
///   7. Default ("visual" or unknown)                     → Parallax2_5D
///
/// Shot type / lens / camera derive from kind + intensity, picked from a
/// small fixed lookup so hashes stay stable.
/// </summary>
public sealed class DeterministicMotionDirector : IMotionDirector
{
    private static readonly Dictionary<string, double> EmotionIntensity = new(StringComparer.OrdinalIgnoreCase)
    {
        ["calm"] = 0.20, ["serene"] = 0.20, ["devotional"] = 0.35, ["reflective"] = 0.30,
        ["sad"] = 0.55, ["mournful"] = 0.65, ["fear"] = 0.70, ["doubt"] = 0.50,
        ["anger"] = 0.85, ["rage"] = 0.95, ["tense"] = 0.75, ["urgent"] = 0.80,
        ["joy"] = 0.65, ["triumphant"] = 0.85, ["heroic"] = 0.85, ["awe"] = 0.75,
        ["mystical"] = 0.55, ["revelation"] = 0.80, ["epic"] = 0.90, ["neutral"] = 0.40
    };

    private static readonly Dictionary<string, BgmMood> EmotionToBgm = new(StringComparer.OrdinalIgnoreCase)
    {
        ["calm"] = BgmMood.Calm, ["serene"] = BgmMood.Calm, ["reflective"] = BgmMood.Reflective,
        ["devotional"] = BgmMood.Devotional, ["mystical"] = BgmMood.Mystical,
        ["sad"] = BgmMood.Mournful, ["mournful"] = BgmMood.Mournful, ["doubt"] = BgmMood.Mournful,
        ["fear"] = BgmMood.Tense, ["tense"] = BgmMood.Tense, ["urgent"] = BgmMood.Tense,
        ["anger"] = BgmMood.Action, ["rage"] = BgmMood.Action, ["epic"] = BgmMood.Action,
        ["joy"] = BgmMood.Triumphant, ["triumphant"] = BgmMood.Triumphant, ["heroic"] = BgmMood.Triumphant,
        ["awe"] = BgmMood.Mystical, ["revelation"] = BgmMood.Mystical, ["neutral"] = BgmMood.Calm
    };

    public ShotPlan Plan(ShotPlanRequest req)
    {
        if (req.Beats is null || req.Beats.Count == 0)
        {
            var emptyHash = ShotPlanHasher.Compute(req.ScriptId, 0, Array.Empty<ShotEntry>());
            return new ShotPlan(
                PlanId: $"plan_{emptyHash[..12]}",
                ScriptId: req.ScriptId,
                TotalDurationSec: 0,
                Shots: Array.Empty<ShotEntry>(),
                CognitiveBundleHash: emptyHash);
        }

        var shots = new List<ShotEntry>(req.Beats.Count);
        double total = 0;
        for (int i = 0; i < req.Beats.Count; i++)
        {
            var b = req.Beats[i];
            double dur = Math.Max(0.5, b.DurationSec);
            total += dur;
            double inten = EmotionIntensity.GetValueOrDefault(b.Emotion ?? "neutral", 0.40);
            string emotion = (b.Emotion ?? "neutral").ToLowerInvariant();
            string kind = (b.Kind ?? "visual").ToLowerInvariant();

            ShotEngine engine;
            if (req.Overrides is not null && req.Overrides.TryGetValue(b.Id, out var ov))
            {
                engine = ov;
            }
            else
            {
                engine = kind switch
                {
                    "dialogue" => (b.Characters.Count == 1 && inten >= 0.55)
                        ? ShotEngine.TalkingCharacter3D
                        : ShotEngine.TalkingCharacter2D,
                    "action" => ShotEngine.Cinematic3D,
                    "revelation" => ShotEngine.Parallax2_5D,
                    "establishing" => ShotEngine.Parallax2_5D,
                    "transition" => dur < 1.5 ? ShotEngine.Slideshow : ShotEngine.Parallax2_5D,
                    _ => ShotEngine.Parallax2_5D
                };
            }

            var (shot, lens, camera) = SelectFraming(engine, kind, inten, b.Characters.Count);
            string lighting = SelectLighting(emotion, engine);
            BgmMood bgm = EmotionToBgm.GetValueOrDefault(emotion, BgmMood.Calm);
            CutStyle cut = SelectCut(kind, inten, i == req.Beats.Count - 1);
            bool lipSync = engine is ShotEngine.TalkingCharacter2D or ShotEngine.TalkingCharacter3D
                           || (kind == "dialogue" && !string.IsNullOrEmpty(b.DialogueText));

            string? voice = string.IsNullOrWhiteSpace(b.Speaker)
                ? (kind == "dialogue" ? "narrator" : null)
                : b.Speaker;

            shots.Add(new ShotEntry(
                Index: i,
                BeatId: b.Id,
                SceneId: b.SceneId,
                Engine: engine,
                Shot: shot,
                Lens: lens,
                Camera: camera,
                Lighting: lighting,
                DurationSec: Math.Round(dur, 3),
                VoiceSpeaker: voice,
                LipSync: lipSync,
                Emotion: emotion,
                BgmMood: bgm,
                CutToNext: cut,
                EnvironmentId: b.EnvironmentId,
                Characters: b.Characters,
                Dialogue: b.DialogueText,
                Notes: null));
        }

        var hash = ShotPlanHasher.Compute(req.ScriptId, Math.Round(total, 3), shots);
        return new ShotPlan(
            PlanId: $"plan_{hash[..12]}",
            ScriptId: req.ScriptId,
            TotalDurationSec: Math.Round(total, 3),
            Shots: shots,
            CognitiveBundleHash: hash);
    }

    private static (ShotType, Lens, CameraMove) SelectFraming(
        ShotEngine engine, string kind, double inten, int charCount)
    {
        switch (engine)
        {
            case ShotEngine.TalkingCharacter3D:
            case ShotEngine.TalkingCharacter2D:
                // Tighter framing as intensity climbs.
                if (inten >= 0.85) return (ShotType.ExtremeCloseup, Lens.Tele85mm, CameraMove.PushIn);
                if (inten >= 0.55) return (ShotType.Closeup, Lens.Portrait50mm, CameraMove.PushIn);
                return (ShotType.Medium, Lens.Portrait50mm, CameraMove.Static);

            case ShotEngine.Cinematic3D:
                if (charCount >= 2 && inten >= 0.75) return (ShotType.Wide, Lens.Standard35mm, CameraMove.OrbitLeft);
                if (inten >= 0.85) return (ShotType.Wide, Lens.Wide24mm, CameraMove.Handheld);
                if (kind == "action") return (ShotType.Medium, Lens.Standard35mm, CameraMove.PanRight);
                return (ShotType.Medium, Lens.Standard35mm, CameraMove.Static);

            case ShotEngine.Parallax2_5D:
                if (kind == "revelation") return (ShotType.Wide, Lens.Wide24mm, CameraMove.PushIn);
                if (kind == "establishing") return (ShotType.Establishing, Lens.Wide24mm, CameraMove.PullOut);
                if (inten >= 0.70) return (ShotType.Wide, Lens.Standard35mm, CameraMove.PushIn);
                return (ShotType.Medium, Lens.Standard35mm, CameraMove.PanLeft);

            case ShotEngine.Slideshow:
            default:
                return (ShotType.Medium, Lens.Standard35mm, CameraMove.Static);
        }
    }

    private static string SelectLighting(string emotion, ShotEngine engine) => emotion switch
    {
        "devotional" or "mystical" or "revelation" or "awe" => "rim-golden",
        "tense" or "fear" or "urgent" => "low-key-cool",
        "sad" or "mournful" or "doubt" => "low-key-warm",
        "anger" or "rage" or "epic" => "high-contrast-warm",
        "triumphant" or "heroic" or "joy" => "high-key-golden",
        "calm" or "serene" or "reflective" => "soft-natural",
        _ => engine == ShotEngine.TalkingCharacter3D || engine == ShotEngine.TalkingCharacter2D
             ? "soft-key-fill"
             : "natural"
    };

    private static CutStyle SelectCut(string kind, double inten, bool isLast)
    {
        if (isLast) return CutStyle.Fade;
        if (kind == "transition") return CutStyle.Dissolve;
        if (kind == "revelation") return CutStyle.MatchCut;
        if (inten >= 0.80) return CutStyle.HardCut;
        if (inten <= 0.30) return CutStyle.Dissolve;
        return CutStyle.HardCut;
    }
}
