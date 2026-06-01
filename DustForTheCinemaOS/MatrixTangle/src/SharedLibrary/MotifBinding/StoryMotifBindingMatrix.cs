// P2.5 — Signed pin of the per-(storyId, shotIndex) motif binding
// contract for the Bharat Five-Tier cinema pipeline. Pure-static,
// sealed, deterministic.
// Reason-trace Ns: cinema.phase2.motif-binding.
//
// AUDIT (2026-05-14, audit-before-draft Rule 13):
//   • P1.10 ships 8 canonical motif ids via
//     `SharedLibrary.MotifAssets.MotifAssetManifest.CanonicalMotifIds`:
//     anger.brass | calm.river | fear.tremor | grief.still |
//     hope.dawn | joy.bound | tension.coil | wonder.arc.
//   • P1.10 ships `IMotifAssetResolver` (FS prod, Stub dev) — resolves
//     motifId → real audio file + hash + duration + license.
//   • No per-(storyId, shotIndex) binding pin exists. The
//     `MotifBrain` selects motifs at runtime from emotion signals;
//     no design-time deterministic per-shot pin.
//   • P2.3 `StoryboardShotMatrix` pins shot counts per story.
//     P2.5 pins (storyId, shotIndex) → motifId for every shot.
//   • Greenfield for `SharedLibrary/MotifBinding/`.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins the CONTRACT mapping. It does NOT invoke the
//   resolver, does NOT load audio bytes, does NOT mix or duck audio.
//   The audio file resolution + mix-down callsite lands at P2.7 (real
//   render dispatch) + P2.8 (composer wire-in). The mapping here is
//   what those downstream layers must obey.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using SharedLibrary.MotifAssets;
using SharedLibrary.Storyboard;

namespace SharedLibrary.MotifBinding;

/// <summary>P2.5 — one per-story motif palette row (shotIndex → motifId).</summary>
public sealed record StoryMotifPaletteRow(
    string                    StoryId,
    string                    Tier,
    string                    Genre,
    string                    BaseMotifId,
    ImmutableArray<string>    PerShotMotifIds);

/// <summary>P2.5 — one resolved per-shot binding output.</summary>
public sealed record ShotMotifBinding(
    string StoryId,
    int    ShotIndex,
    string MotifId,
    string Reason);

/// <summary>
/// P2.5 — Pure-static pin of the per-(storyId, shotIndex) motif
/// binding contract. For every shot in P2.3 `StoryboardShotMatrix`,
/// a deterministic motif id is pinned drawn from P1.10
/// `MotifAssetManifest.CanonicalMotifIds`.
/// </summary>
public static class StoryMotifBindingMatrix
{
    public const string Ns = "cinema.phase2.motif-binding";

    // ───── Canonical motif vocabulary (mirrors P1.10) ─────
    public const string Anger     = "anger.brass";
    public const string Calm      = "calm.river";
    public const string Fear      = "fear.tremor";
    public const string Grief     = "grief.still";
    public const string Hope      = "hope.dawn";
    public const string Joy       = "joy.bound";
    public const string Tension   = "tension.coil";
    public const string Wonder    = "wonder.arc";

    /// <summary>13 per-story palette rows sorted Ordinal by StoryId.</summary>
    public static readonly ImmutableArray<StoryMotifPaletteRow> Rows =
        ImmutableArray.Create(
            // T01 news — calm factual progression
            Row("T01", "A", "news",           Calm,
                Calm, Calm, Hope, Calm, Hope),
            // T02 devotional — hope-grief arc resolving to hope
            Row("T02", "A", "devotional",     Hope,
                Hope, Grief, Hope, Wonder, Hope),
            // T03 motivational — building joy
            Row("T03", "A", "motivational",   Joy,
                Calm, Hope, Hope, Joy, Joy),
            // T04 storytelling — wonder arc (8 shots)
            Row("T04", "B", "storytelling",   Wonder,
                Calm, Wonder, Hope, Tension, Grief, Hope, Wonder, Joy),
            // T05 podcast — calm conversation (10 shots)
            Row("T05", "B", "podcast",        Calm,
                Calm, Calm, Hope, Calm, Wonder, Calm, Calm, Hope, Calm, Hope),
            // T06 history — grief reflection (8 shots)
            Row("T06", "B", "history",        Grief,
                Calm, Grief, Tension, Grief, Hope, Wonder, Grief, Hope),
            // T07 mythology — Krishna/Arjuna wonder // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)
            Row("T07", "C", "mythology",      Wonder,
                Wonder, Tension, Anger, Wonder, Hope),
            // T08 kids — joy-bound child + narrator
            Row("T08", "C", "kids",           Joy,
                Joy, Wonder, Joy, Hope, Joy),
            // T09 explainer — calm clear pacing
            Row("T09", "C", "explainer",      Calm,
                Calm, Hope, Calm, Wonder, Calm),
            // T10 reflection — grief-stillness inward
            Row("T10", "C", "reflection",     Grief,
                Calm, Grief, Grief, Hope, Grief),
            // T11 festival — joy bound communal
            Row("T11", "C", "festival",       Joy,
                Hope, Joy, Joy, Wonder, Joy),
            // T12 folk — hope dawn community
            Row("T12", "C", "folk",           Hope,
                Calm, Hope, Joy, Hope, Hope),
            // T13 children — wonder + joy
            Row("T13", "C", "children",       Joy,
                Wonder, Joy, Hope, Joy, Joy)
        );

    private static StoryMotifPaletteRow Row(
        string storyId, string tier, string genre, string baseMotif, params string[] perShot)
        => new(storyId, tier, genre, baseMotif, perShot.ToImmutableArray());

    /// <summary>Lookup by StoryId. Throws <see cref="KeyNotFoundException"/>.</summary>
    public static StoryMotifPaletteRow For(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        foreach (var r in Rows)
            if (string.Equals(r.StoryId, storyId, StringComparison.Ordinal)) return r;
        throw new KeyNotFoundException(Ns + "|story-unknown|" + storyId);
    }

    /// <summary>
    /// Resolve a deterministic motif id for one shot. Pure-static — no
    /// resolver call, no audio I/O. The downstream resolver (P1.10
    /// <see cref="IMotifAssetResolver"/>) consumes this binding.
    /// </summary>
    public static ShotMotifBinding Bind(string storyId, int shotIndex)
    {
        var row = For(storyId);
        if (shotIndex < 0 || shotIndex >= row.PerShotMotifIds.Length)
            throw new ArgumentOutOfRangeException(nameof(shotIndex),
                Ns + "|shot-index-out-of-range|story=" + storyId
                   + "|index=" + shotIndex + "|count=" + row.PerShotMotifIds.Length);
        var motifId = row.PerShotMotifIds[shotIndex];
        return new ShotMotifBinding(
            StoryId:   storyId,
            ShotIndex: shotIndex,
            MotifId:   motifId,
            Reason:    Ns + "|bind|story=" + storyId + "|shot=" + shotIndex
                          + "|motif=" + motifId);
    }

    /// <summary>Canonical StoryIds sorted Ordinal (13 entries).</summary>
    public static readonly ImmutableArray<string> CanonicalStoryIds =
        Rows.Select(r => r.StoryId)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToImmutableArray();

    /// <summary>Canonical motif vocabulary (mirrors P1.10), sorted Ordinal.</summary>
    public static readonly ImmutableArray<string> CanonicalMotifIds =
        MotifAssetManifest.CanonicalMotifIds
            .OrderBy(m => m, StringComparer.Ordinal)
            .ToImmutableArray();
}
