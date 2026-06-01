// P2.3 — Signed pin of the per-story storyboard contract: deterministic
// shot-list traversal from script → per-beat shot rows. Pure-static,
// sealed, deterministic. Reason-trace Ns: cinema.phase2.storyboard.
//
// AUDIT (2026-05-14, audit-before-draft Rule 13):
//   • `SharedLibrary.Narrative.Compiler.MultiPassCinematicCompiler`
//     does runtime beats→shots via `IPerformanceCompiler`, but pins
//     no per-story shot-list contract — drift between expected shot
//     count + actor cast + camera cycle and what the compiler
//     emits is silent today.
//   • No `Storyboard*` surface anywhere in `SharedLibrary/`. Greenfield.
//   • The 13 stories pinned by P2.2 each have a beat count.
//     P2.3 default: shotCount = beatCount (1 shot per beat). This is
//     the conservative pin — multi-shot beats (cutaways, B-roll) are
//     a P2.5 motif-binding deliverable, not a P2.3 contract.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins the CONTRACT (per-story shot count, actor
//   cast, deterministic camera cycle). It does NOT invoke the
//   `MultiPassCinematicCompiler`, does NOT bind motifs (P2.5), does
//   NOT instantiate Krishna rig (P2.6), does NOT dispatch render
//   (P2.7). The T02 baseline failure path is unaffected.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Storyboard;

/// <summary>P2.3 — one per-story storyboard contract row.</summary>
public sealed record StoryboardShotRow(
    string                StoryId,
    string                Tier,
    int                   BeatCount,
    int                   ShotCount,
    ImmutableArray<string> ActorCast,
    ImmutableArray<string> CameraCycle);

/// <summary>
/// P2.3 — Pure-static pin of the per-story storyboard contract.
/// Sealed so drift between the per-story expected shot graph + the
/// `MultiPassCinematicCompiler` output trips the P2.3 lint.
/// BeatCount + Tier MUST match P2.2 <c>StoryPromptTemplateMatrix</c>.
/// </summary>
public static class StoryboardShotMatrix
{
    public const string Ns = "cinema.phase2.storyboard";

    // ───── Canonical tier names (mirrors P2.1 + P2.2) ─────
    public const string TierA = "A";
    public const string TierB = "B";
    public const string TierC = "C";

    // ───── Canonical camera-move vocabulary (sorted Ordinal) ─────
    public const string CamClose       = "close-up";
    public const string CamEstablishing = "establishing";
    public const string CamMedium      = "medium";
    public const string CamOverShoulder = "over-shoulder";
    public const string CamWide        = "wide";

    /// <summary>Deterministic 5-element camera cycle used by Tier-A/Tier-C 5-beat stories.</summary>
    private static readonly ImmutableArray<string> Cam5 =
        ImmutableArray.Create(CamEstablishing, CamMedium, CamCloseUp(), CamOverShoulder, CamWide);
    private static string CamCloseUp() => CamClose;

    /// <summary>Deterministic 8-element camera cycle for Tier-B 8-beat stories.</summary>
    private static readonly ImmutableArray<string> Cam8 = ImmutableArray.Create(
        CamEstablishing, CamMedium, CamClose, CamOverShoulder,
        CamWide,         CamMedium, CamClose, CamWide);

    /// <summary>Deterministic 10-element camera cycle for Tier-B 10-beat podcast.</summary>
    private static readonly ImmutableArray<string> Cam10 = ImmutableArray.Create(
        CamEstablishing, CamMedium,        CamOverShoulder, CamMedium,
        CamOverShoulder, CamClose,         CamOverShoulder, CamMedium,
        CamOverShoulder, CamWide);

    // ───── Canonical actor casts (sorted Ordinal) ─────
    private static readonly ImmutableArray<string> CastNarrator         = ImmutableArray.Create("narrator");
    private static readonly ImmutableArray<string> CastNarratorChild    = ImmutableArray.Create("child",     "narrator");
    private static readonly ImmutableArray<string> CastHostGuest        = ImmutableArray.Create("guest",     "host");
    private static readonly ImmutableArray<string> CastKrishnaArjuna    = ImmutableArray.Create("arjuna",    "krishna", "narrator");

    /// <summary>13 rows sorted Ordinal by StoryId.</summary>
    public static readonly ImmutableArray<StoryboardShotRow> Rows =
        ImmutableArray.Create(
            new StoryboardShotRow("T01", TierA, 5,  5,  CastNarrator,      Cam5),
            new StoryboardShotRow("T02", TierA, 5,  5,  CastNarrator,      Cam5),
            new StoryboardShotRow("T03", TierA, 5,  5,  CastNarrator,      Cam5),
            new StoryboardShotRow("T04", TierB, 8,  8,  CastNarrator,      Cam8),
            new StoryboardShotRow("T05", TierB, 10, 10, CastHostGuest,     Cam10),
            new StoryboardShotRow("T06", TierB, 8,  8,  CastNarrator,      Cam8),
            new StoryboardShotRow("T07", TierC, 5,  5,  CastKrishnaArjuna, Cam5),
            new StoryboardShotRow("T08", TierC, 5,  5,  CastNarratorChild, Cam5),
            new StoryboardShotRow("T09", TierC, 5,  5,  CastNarrator,      Cam5),
            new StoryboardShotRow("T10", TierC, 5,  5,  CastNarrator,      Cam5),
            new StoryboardShotRow("T11", TierC, 5,  5,  CastNarrator,      Cam5),
            new StoryboardShotRow("T12", TierC, 5,  5,  CastNarrator,      Cam5),
            new StoryboardShotRow("T13", TierC, 5,  5,  CastNarratorChild, Cam5)
        );

    /// <summary>Lookup by StoryId. Throws <see cref="KeyNotFoundException"/>.</summary>
    public static StoryboardShotRow For(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        foreach (var r in Rows)
            if (string.Equals(r.StoryId, storyId, StringComparison.Ordinal)) return r;
        throw new KeyNotFoundException(Ns + "|story-unknown|" + storyId);
    }

    /// <summary>Canonical StoryIds sorted Ordinal (13 entries).</summary>
    public static readonly ImmutableArray<string> CanonicalStoryIds =
        Rows.Select(r => r.StoryId)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToImmutableArray();

    /// <summary>Canonical actor names sorted Ordinal (union across rows).</summary>
    public static readonly ImmutableArray<string> CanonicalActors =
        Rows.SelectMany(r => r.ActorCast)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(a => a, StringComparer.Ordinal)
            .ToImmutableArray();

    /// <summary>Canonical camera-move vocabulary sorted Ordinal.</summary>
    public static readonly ImmutableArray<string> CanonicalCameraMoves =
        Rows.SelectMany(r => r.CameraCycle)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToImmutableArray();
}
