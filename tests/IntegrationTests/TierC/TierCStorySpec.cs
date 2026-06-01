// Tier-C · Phase C6 — TierCStorySpec.
//
// Per-story manifest invariants for the three Tier-C stories
// (T07 Mythology, T08 Kids, T09 Explainer). The lock plan
// (docs/TIER_C_REAL_LOCK_PLAN.md, Phases C5/C6/C7) requires every
// real Tier-C render to write a manifest sidecar with these fields:
//
//   * engine                = "EEVEE-Next-xvfb"   (C3 dispatcher)
//   * scriptSource          = "gpt-5.2-chat"      (C4 policy happy path)
//   * characterBlends       (per-story, ledger-rooted, 1+)
//   * hdriEnv               (per-story, ledger-rooted, exactly 1)
//   * cyclesShotIndices     (router clamp; ≤ 1 per story by Tier-C
//                             definition — EEVEE is the hero engine,
//                             Cycles is the rare hero shot)
//
// This primitive captures those invariants as sealed records so the
// gate is the single source of truth and any future test simply does:
//
//   TierCStorySpec.T08Kids.AssertSatisfiedBy(manifest);
//
// and the story rules cannot drift silently.
//
// Reason-trace namespace: tierc.story.spec.<axis>. Charter rule #5.
// Pure stateless static class — Charter rule #7. Sealed primary-ctor
// records — Charter rule #6.

using System.Collections.Generic;
using System.Linq;

namespace IntegrationTests.TierC;

/// <summary>The three Tier-C stories.</summary>
public enum TierCStoryId { T07Mythology, T08Kids, T09Explainer }

/// <summary>
/// Per-story manifest invariants. <see cref="ExpectedCharacterBlends"/>
/// is paths under the bharat_media volume (matches asset-ledger
/// <c>path</c> field). <see cref="ExpectedHdriEnv"/> likewise.
/// <see cref="MaxCyclesShotIndices"/> caps how many shots in the plan
/// may be routed to Cycles instead of EEVEE-Next (router clamp from
/// EPIC pillar 1; Tier C is EEVEE-first).
/// </summary>
public sealed record TierCStorySpec(
    TierCStoryId            Story,
    string                  ExpectedEngine,
    string                  ExpectedScriptSource,
    IReadOnlyList<string>   ExpectedCharacterBlends,
    string                  ExpectedHdriEnv,
    int                     MaxCyclesShotIndices,
    string                  StorySlug);

/// <summary>
/// Manifest snapshot the test layer inflates from the on-disk sidecar.
/// Sealed primary-ctor record. Lives next to the spec so callers don't
/// have to invent another DTO.
/// </summary>
public sealed record TierCManifestSnapshot(
    string                  Engine,
    string                  ScriptSource,
    IReadOnlyList<string>   CharacterBlends,
    string                  HdriEnv,
    IReadOnlyList<int>      CyclesShotIndices);

/// <summary>Verdict of <see cref="TierCStorySpecValidator"/>.</summary>
public sealed record StorySpecVerdict(
    bool                    IsSatisfied,
    IReadOnlyList<string>   Violations,
    string                  Reason);

public static class TierCStoryCatalog
{
    /// <summary>Reason-trace namespace echoed in every verdict / throw.</summary>
    public const string Ns = "tierc.story.spec";

    /// <summary>The exact engine string Phase C3 dispatcher writes.</summary>
    public const string EngineEeveeNextXvfb = "EEVEE-Next-xvfb";

    /// <summary>The exact scriptSource Phase C4 policy emits on success.</summary>
    public const string ScriptSourceGptFiveTwoChat = "gpt-5.2-chat";

    /// <summary>Phase C5 — T07 mythology reel (Krishna + Arjuna + Narrator).</summary>
    public static readonly TierCStorySpec T07Mythology = new(
        Story:                   TierCStoryId.T07Mythology,
        ExpectedEngine:          EngineEeveeNextXvfb,
        ExpectedScriptSource:    ScriptSourceGptFiveTwoChat,
        ExpectedCharacterBlends: new[]
        {
            "tier-c/rigs/krishna.blend",
            "tier-c/rigs/arjuna.blend",
            "tier-c/rigs/narrator.blend",
        },
        ExpectedHdriEnv:         "tier-c/hdris/kurukshetra_dawn_2k.hdr",
        MaxCyclesShotIndices:    1,
        StorySlug:               "t07_mythology");

    /// <summary>Phase C6 — T08 kids reel (Narrator + Kid stand-in on Schoolyard HDRI).</summary>
    public static readonly TierCStorySpec T08Kids = new(
        Story:                   TierCStoryId.T08Kids,
        ExpectedEngine:          EngineEeveeNextXvfb,
        ExpectedScriptSource:    ScriptSourceGptFiveTwoChat,
        ExpectedCharacterBlends: new[]
        {
            "tier-c/rigs/narrator.blend",
            "tier-c/rigs/kid.blend",
        },
        ExpectedHdriEnv:         "tier-c/hdris/schoolyard_2k.hdr",
        MaxCyclesShotIndices:    1,
        StorySlug:               "t08_kids");

    /// <summary>Phase C7 — T09 explainer reel (Narrator only on Whiteboard HDRI).</summary>
    public static readonly TierCStorySpec T09Explainer = new(
        Story:                   TierCStoryId.T09Explainer,
        ExpectedEngine:          EngineEeveeNextXvfb,
        ExpectedScriptSource:    ScriptSourceGptFiveTwoChat,
        ExpectedCharacterBlends: new[]
        {
            "tier-c/rigs/narrator.blend",
        },
        ExpectedHdriEnv:         "tier-c/hdris/whiteboard_studio_2k.hdr",
        MaxCyclesShotIndices:    1,
        StorySlug:               "t09_explainer");

    /// <summary>All three stories in lock-plan order.</summary>
    public static readonly IReadOnlyList<TierCStorySpec> All =
        new[] { T07Mythology, T08Kids, T09Explainer };
}

public static class TierCStorySpecValidator
{
    /// <summary>Reason-trace namespace echoed in every violation reason.</summary>
    public const string Ns = "tierc.story.spec";

    /// <summary>
    /// Validate <paramref name="manifest"/> against <paramref name="spec"/>.
    /// Returns a verdict with every violated invariant separately listed —
    /// callers can decide to throw or aggregate. Pure function, no I/O.
    /// </summary>
    public static StorySpecVerdict Validate(TierCStorySpec spec, TierCManifestSnapshot manifest)
    {
        if (spec is null)     throw new ArgumentNullException(nameof(spec));
        if (manifest is null) throw new ArgumentNullException(nameof(manifest));

        var violations = new List<string>();

        if (!string.Equals(manifest.Engine, spec.ExpectedEngine, StringComparison.Ordinal))
            violations.Add($"[{Ns}.engine] expected \"{spec.ExpectedEngine}\" got \"{manifest.Engine}\"");

        if (!string.Equals(manifest.ScriptSource, spec.ExpectedScriptSource, StringComparison.Ordinal))
            violations.Add($"[{Ns}.scriptSource] expected \"{spec.ExpectedScriptSource}\" got \"{manifest.ScriptSource}\"");

        if (!string.Equals(manifest.HdriEnv, spec.ExpectedHdriEnv, StringComparison.Ordinal))
            violations.Add($"[{Ns}.hdriEnv] expected \"{spec.ExpectedHdriEnv}\" got \"{manifest.HdriEnv}\"");

        var expectedSet = spec.ExpectedCharacterBlends.OrderBy(s => s, StringComparer.Ordinal).ToArray();
        var actualSet   = (manifest.CharacterBlends ?? Array.Empty<string>())
                          .OrderBy(s => s, StringComparer.Ordinal).ToArray();
        if (!expectedSet.SequenceEqual(actualSet, StringComparer.Ordinal))
            violations.Add(
                $"[{Ns}.characterBlends] expected [{string.Join(", ", expectedSet)}] " +
                $"got [{string.Join(", ", actualSet)}]");

        var cyclesCount = manifest.CyclesShotIndices?.Count ?? 0;
        if (cyclesCount > spec.MaxCyclesShotIndices)
            violations.Add(
                $"[{Ns}.cyclesShotIndices] count {cyclesCount} exceeds max {spec.MaxCyclesShotIndices} " +
                "(Tier-C is EEVEE-first; router clamp violated)");

        var ok = violations.Count == 0;
        var reason = ok
            ? $"[{Ns}.satisfied] story={spec.Story} all invariants green"
            : $"[{Ns}.violated] story={spec.Story} violations={violations.Count}";

        return new StorySpecVerdict(ok, violations, reason);
    }
}
