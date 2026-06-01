// VL.cog.intent — Render Intent Resolver.
//
// Closes the user-facing choice surface: a friendly UserRenderIntent (and
// optional per-scene hints) deterministically projects to a SceneRenderPlan
// the rest of the cognitive plane already understands.
//
// The architecture review explicitly called this out — the user should not
// have to know "BlenderParametric" or "Parallax2_5D"; they pick a vibe
// ("Spiritual", "Kids 3D", "News explainer") and the system maps it. This
// resolver is the deterministic layer of that mapping. The non-deterministic
// path (intent = Auto) is still ML.NET's job upstream.
//
// Position in the chain:
//
//   UserPickedIntent + SceneHint[]  → RenderIntentResolver
//                                          ↓
//                                   SceneRenderPlan
//                                          ↓
//                              JobCognitiveOrchestrator.Run()
//                                          ↓
//                                   JobCognitivePlan
//
// Locked properties (test-pinned):
//
//   1. PURE: no I/O, no clock, no ML.NET. Caller passes plannedAtUtc.
//   2. DETERMINISTIC: same intent + same hints → identical SceneRenderPlan,
//      including Rationale strings (so audit replays match).
//   3. INTENT TEMPLATES (locked):
//        SlideshowFast       — every scene → Slideshow
//        Parallax2_5D       — every scene → Parallax2_5D
//        Premium3D           — every scene → BlenderAutoDirected
//        HybridCinematic     — hero scenes → BlenderAutoDirected,
//                              rest → Parallax2_5D
//        KidsAnimated        — hero scenes → BlenderAutoDirected,
//                              rest → CharacterAnimated
//        SpiritualCalm       — verse scenes → Slideshow,
//                              hero scenes → Parallax2_5D,
//                              rest → Parallax2_5D
//        MythologicalEpic    — battle scenes → BlenderParametric,
//                              dialogue → Parallax2_5D,
//                              rest → Parallax2_5D
//        NewsExplainer       — every scene → Slideshow
//   4. AUTO is rejected here — the caller's responsibility to route Auto
//      to the ML.NET path. Throwing instead of guessing prevents the
//      "silent fallback" anti-pattern.
//   5. RATIONALE STRING: "user-intent:{intent}" baseline + ":hero" /
//      ":battle" / ":verse" / ":dialogue" suffix when a hint drove the
//      decision. This is what shows up in operator UI when they ask
//      "why did scene 3 use Blender?".
//   6. CONFIDENCE: 1.0 for direct user pick (no model uncertainty).

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Friendly user-facing intent. UI shows these, not RenderMode.</summary>
public enum UserRenderIntent
{
    /// <summary>Let ML.NET decide per-scene. NOT handled by this resolver.</summary>
    Auto = 0,

    /// <summary>Cheapest + fastest. Every scene → Slideshow.</summary>
    SlideshowFast = 1,

    /// <summary>Premium 2.5D parallax for the whole video.</summary>
    Parallax2_5D = 2,

    /// <summary>Full 3D Blender for the whole video.</summary>
    Premium3D = 3,

    /// <summary>2.5D backbone with 3D Blender for hero shots.</summary>
    HybridCinematic = 4,

    /// <summary>Sprite character animation, with Blender for hero shots.</summary>
    KidsAnimated = 5,

    /// <summary>Devotional pacing — slideshow for verses, 2.5D otherwise.</summary>
    SpiritualCalm = 6,

    /// <summary>Epic — Blender parametric for battles, 2.5D for dialogue.</summary>
    MythologicalEpic = 7,

    /// <summary>News-style — every scene → Slideshow (fast, cheap, clear).</summary>
    NewsExplainer = 8,
}

/// <summary>Optional per-scene tags that some intents consume.</summary>
public sealed record SceneHint(
    int SceneNumber,
    bool IsHero    = false,
    bool IsBattle  = false,
    bool IsVerse   = false,
    bool IsDialogue = false);

public static class RenderIntentResolver
{
    /// <summary>
    /// Resolve a user-picked intent + per-scene hints into a SceneRenderPlan.
    /// Pure, deterministic, no I/O.
    /// </summary>
    /// <param name="jobId">Stamped onto the resulting plan.</param>
    /// <param name="intent">User's pick. Must NOT be <see cref="UserRenderIntent.Auto"/>.</param>
    /// <param name="sceneHints">One per scene. Must be non-empty and have unique SceneNumbers.</param>
    /// <param name="plannedAtUtc">Caller-supplied timestamp (keeps the resolver pure).</param>
    public static SceneRenderPlan Resolve(
        Guid jobId,
        UserRenderIntent intent,
        IReadOnlyList<SceneHint> sceneHints,
        DateTimeOffset plannedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(sceneHints);

        if (intent == UserRenderIntent.Auto)
        {
            throw new ArgumentException(
                "UserRenderIntent.Auto is not handled by RenderIntentResolver — " +
                "route to the ML.NET planner upstream instead.",
                nameof(intent));
        }
        if (sceneHints.Count == 0)
        {
            throw new ArgumentException("sceneHints must contain at least one scene.", nameof(sceneHints));
        }
        var seen = new HashSet<int>();
        foreach (var h in sceneHints)
        {
            if (!seen.Add(h.SceneNumber))
                throw new ArgumentException(
                    $"Duplicate SceneNumber {h.SceneNumber} in sceneHints.", nameof(sceneHints));
        }

        var decisions = sceneHints
            .OrderBy(h => h.SceneNumber)   // determinism
            .Select(h => DecideForScene(intent, h))
            .ToArray();

        return new SceneRenderPlan(jobId, decisions, plannedAtUtc);
    }

    /// <summary>Convenience for uniform intents that don't need hints.</summary>
    public static SceneRenderPlan Resolve(
        Guid jobId,
        UserRenderIntent intent,
        int sceneCount,
        DateTimeOffset plannedAtUtc)
    {
        if (sceneCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(sceneCount), "must be > 0");

        var hints = Enumerable.Range(1, sceneCount)
            .Select(n => new SceneHint(n))
            .ToArray();
        return Resolve(jobId, intent, hints, plannedAtUtc);
    }

    /// <summary>
    /// Locked rule table: intent + hint → mode + rationale tag.
    /// Each switch arm is one row of the user-facing menu.
    /// </summary>
    private static SceneRenderModeDecision DecideForScene(UserRenderIntent intent, SceneHint hint)
    {
        var (mode, hintTag) = intent switch
        {
            UserRenderIntent.SlideshowFast    => (RenderMode.Slideshow,           (string?)null),
            UserRenderIntent.Parallax2_5D    => (RenderMode.Parallax2_5D,       (string?)null),
            UserRenderIntent.Premium3D        => (RenderMode.BlenderAutoDirected, (string?)null),
            UserRenderIntent.NewsExplainer    => (RenderMode.Slideshow,           (string?)null),

            UserRenderIntent.HybridCinematic =>
                hint.IsHero
                    ? (RenderMode.BlenderAutoDirected, "hero")
                    : (RenderMode.Parallax2_5D,       (string?)null),

            UserRenderIntent.KidsAnimated =>
                hint.IsHero
                    ? (RenderMode.BlenderAutoDirected, "hero")
                    : (RenderMode.CharacterAnimated,   (string?)null),

            UserRenderIntent.SpiritualCalm =>
                hint.IsVerse
                    ? (RenderMode.Slideshow,         "verse")
                : hint.IsHero
                    ? (RenderMode.Parallax2_5D,     "hero")
                    : (RenderMode.Parallax2_5D,     (string?)null),

            UserRenderIntent.MythologicalEpic =>
                hint.IsBattle
                    ? (RenderMode.BlenderParametric, "battle")
                : hint.IsDialogue
                    ? (RenderMode.Parallax2_5D,     "dialogue")
                    : (RenderMode.Parallax2_5D,     (string?)null),

            _ => throw new ArgumentOutOfRangeException(nameof(intent), intent, "Unknown intent."),
        };

        var baseRationale = $"user-intent:{intent}";
        var rationale = hintTag is null ? baseRationale : $"{baseRationale}:{hintTag}";

        return new SceneRenderModeDecision(
            SceneNumber: hint.SceneNumber,
            ChosenMode:  mode,
            Confidence:  1.0f,                  // direct user pick → no model uncertainty
            Rationale:   new[] { rationale });
    }
}
