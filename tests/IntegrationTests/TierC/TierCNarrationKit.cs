// Tier-C · Phase C7 — TierCNarrationKit.
//
// Per-story narration-mode invariants — the "voice" axis that
// distinguishes T07 Mythology / T08 Kids / T09 Explainer from each
// other once engine + scriptSource + characterBlends + hdriEnv
// (Phase C6 TierCStorySpec) are equal across all three.
//
// Lock plan (docs/TIER_C_REAL_LOCK_PLAN.md, Phase C7) calls T09 the
// "Whiteboard HDRI, single Narrator" reel. Without this primitive
// the catalog spec alone cannot tell a Mythology reel narrated by a
// solo presenter (wrong) from a real Explainer reel narrated by a
// solo presenter (right). This kit pins:
//
//   * NarrationMode             (Mythology | Kids | Explainer)
//   * ExpectedLanguage          (Hindi for T07/T08, English for T09)
//   * ExpectedSpeakerCount      (3 / 2 / 1)
//   * ExpectedDurationSec       (30 s) ± ToleranceSec
//   * PromptPersonaTag          (operator-readable persona tag)
//
// Charter:
//   #5  reason-trace Ns="tierc.narration.kit.<axis>" echoed in every
//       verdict / throw.
//   #6  sealed primary-ctor records, no body validators.
//   #7  pure stateless static class — no state, no I/O.
//   #12 truthful — gate-only; the actual narration generator + TTS
//       lands when the operator's untracked FiveTier suite + docker
//       voice stack come online.

using System.Collections.Generic;

namespace IntegrationTests.TierC;

/// <summary>The three Tier-C narration personalities.</summary>
public enum NarrationMode { Mythology, Kids, Explainer }

/// <summary>
/// Per-story narration invariants. <see cref="ExpectedSpeakerCount"/>
/// counts unique voices in the script; <see cref="ExpectedDurationSec"/>
/// is the target reel length (Tier-C is 30 s reels);
/// <see cref="DurationToleranceSec"/> is the symmetric ± window the
/// validator allows.
/// </summary>
public sealed record TierCNarrationKit(
    TierCStoryId    Story,
    NarrationMode   Mode,
    string          ExpectedLanguage,
    int             ExpectedSpeakerCount,
    int             ExpectedDurationSec,
    int             DurationToleranceSec,
    string          PromptPersonaTag);

/// <summary>
/// Narration outcome inflated from the actual generated script /
/// manifest. Sealed primary-ctor record. No I/O here — the caller
/// reads the manifest sidecar and constructs this snapshot.
/// </summary>
public sealed record NarrationOutcome(
    NarrationMode   Mode,
    string          Language,
    int             SpeakerCount,
    int             DurationSec);

/// <summary>Verdict of <see cref="TierCNarrationKitValidator"/>.</summary>
public sealed record NarrationVerdict(
    bool                    IsSatisfied,
    IReadOnlyList<string>   Violations,
    string                  Reason);

public static class TierCNarrationCatalog
{
    /// <summary>Reason-trace namespace echoed in every verdict / throw.</summary>
    public const string Ns = "tierc.narration.kit";

    // Persona tags — operator-readable; not script-prompt-format coupled.
    public const string PersonaSageNarrator       = "sage-narrator";
    public const string PersonaWarmTeacher        = "warm-teacher";
    public const string PersonaNeutralPresenter   = "neutral-presenter";

    public const string LanguageHindi   = "hi-IN";
    public const string LanguageEnglish = "en-IN";

    /// <summary>All three Tier-C reels are 30 s.</summary>
    public const int ReelDurationSec       = 30;

    /// <summary>±3 s wall-time tolerance per reel.</summary>
    public const int ReelDurationToleranceSec = 3;

    /// <summary>Phase C5 — T07 Mythology (3 voices, Hindi, sage narrator).</summary>
    public static readonly TierCNarrationKit T07Mythology = new(
        Story:                  TierCStoryId.T07Mythology,
        Mode:                   NarrationMode.Mythology,
        ExpectedLanguage:       LanguageHindi,
        ExpectedSpeakerCount:   3,
        ExpectedDurationSec:    ReelDurationSec,
        DurationToleranceSec:   ReelDurationToleranceSec,
        PromptPersonaTag:       PersonaSageNarrator);

    /// <summary>Phase C6 — T08 Kids (2 voices, Hindi, warm teacher).</summary>
    public static readonly TierCNarrationKit T08Kids = new(
        Story:                  TierCStoryId.T08Kids,
        Mode:                   NarrationMode.Kids,
        ExpectedLanguage:       LanguageHindi,
        ExpectedSpeakerCount:   2,
        ExpectedDurationSec:    ReelDurationSec,
        DurationToleranceSec:   ReelDurationToleranceSec,
        PromptPersonaTag:       PersonaWarmTeacher);

    /// <summary>Phase C7 — T09 Explainer (1 voice, English, neutral presenter).</summary>
    public static readonly TierCNarrationKit T09Explainer = new(
        Story:                  TierCStoryId.T09Explainer,
        Mode:                   NarrationMode.Explainer,
        ExpectedLanguage:       LanguageEnglish,
        ExpectedSpeakerCount:   1,
        ExpectedDurationSec:    ReelDurationSec,
        DurationToleranceSec:   ReelDurationToleranceSec,
        PromptPersonaTag:       PersonaNeutralPresenter);

    /// <summary>All three kits in lock-plan order (C5 → C6 → C7).</summary>
    public static readonly IReadOnlyList<TierCNarrationKit> All =
        new[] { T07Mythology, T08Kids, T09Explainer };

    /// <summary>Lookup the kit for a given story id (throws on unknown).</summary>
    public static TierCNarrationKit ForStory(TierCStoryId story) => story switch
    {
        TierCStoryId.T07Mythology => T07Mythology,
        TierCStoryId.T08Kids      => T08Kids,
        TierCStoryId.T09Explainer => T09Explainer,
        _ => throw new ArgumentOutOfRangeException(
            nameof(story), story,
            $"[{Ns}.story] unknown story id {story}"),
    };
}

public static class TierCNarrationKitValidator
{
    /// <summary>Reason-trace namespace echoed in every violation.</summary>
    public const string Ns = "tierc.narration.kit";

    /// <summary>
    /// Validate <paramref name="outcome"/> against <paramref name="kit"/>.
    /// Returns a verdict with every violated invariant separately listed —
    /// callers can decide to throw or aggregate. Pure function, no I/O.
    /// </summary>
    public static NarrationVerdict Validate(TierCNarrationKit kit, NarrationOutcome outcome)
    {
        if (kit is null)     throw new ArgumentNullException(nameof(kit));
        if (outcome is null) throw new ArgumentNullException(nameof(outcome));

        var violations = new List<string>();

        if (outcome.Mode != kit.Mode)
            violations.Add($"[{Ns}.mode] expected {kit.Mode} got {outcome.Mode}");

        if (!string.Equals(outcome.Language, kit.ExpectedLanguage, StringComparison.Ordinal))
            violations.Add($"[{Ns}.language] expected \"{kit.ExpectedLanguage}\" got \"{outcome.Language}\"");

        if (outcome.SpeakerCount != kit.ExpectedSpeakerCount)
            violations.Add(
                $"[{Ns}.speakerCount] expected {kit.ExpectedSpeakerCount} got {outcome.SpeakerCount}");

        var dt = Math.Abs(outcome.DurationSec - kit.ExpectedDurationSec);
        if (dt > kit.DurationToleranceSec)
            violations.Add(
                $"[{Ns}.durationSec] expected {kit.ExpectedDurationSec}±{kit.DurationToleranceSec}s " +
                $"got {outcome.DurationSec}s (delta={dt}s)");

        var ok = violations.Count == 0;
        var reason = ok
            ? $"[{Ns}.satisfied] story={kit.Story} mode={kit.Mode} all invariants green"
            : $"[{Ns}.violated] story={kit.Story} mode={kit.Mode} violations={violations.Count}";

        return new NarrationVerdict(ok, violations, reason);
    }
}
