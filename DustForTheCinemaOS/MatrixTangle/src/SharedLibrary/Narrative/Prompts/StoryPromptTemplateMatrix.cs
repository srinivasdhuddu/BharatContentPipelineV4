// P2.2 — Signed pin of the per-story script-gen prompt template +
// per-story budget/beat contract for the Bharat Five-Tier cinema
// pipeline. Pure-static, sealed, deterministic.
// Reason-trace Ns: cinema.phase2.script-gen.
//
// AUDIT (2026-05-14, audit-before-draft Rule 13):
//   • Existing `SharedLibrary.Narrative.Script.*` is the runtime
//     NarrativePlan + Beat record surface — it consumes scripts but
//     does NOT pin per-story prompt templates.
//   • The FiveTier xUnit suite hard-codes `(Topic, BeatCount, Kind)`
//     literals inline per T0X test class. Drift between those
//     literals + production prompt skeletons = silent script-gen
//     regression.
//   • T10..T13 do NOT exist as FiveTier tests today. P2.1 pinned
//     them as DeferredStoryIds for budget-aware lint; P2.2
//     establishes their (Tier, Target, Tolerance, BeatCount, Genre,
//     PromptTemplate) — actual end-to-end mp4s land at P2.11.
//   • No `StoryPromptTemplate*` / `ScriptManifest*` surface in
//     `SharedLibrary/`. Greenfield.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins the TEMPLATE + CONTRACT. It does NOT invoke
//   any real LLM, nor expand storyboards (P2.3), nor allocate
//   per-beat voice budgets (P2.4), nor wire the prod composer
//   callsite (P2.8). T10..T13 templates are pinned but lack
//   FiveTier integration coverage until P2.11. The T02 baseline
//   failure remains baseline-tolerated; trim path lands at P2.4 /
//   P2.7 as previously declared.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Narrative.Prompts;

/// <summary>P2.2 — one per-story prompt-template + budget row.</summary>
public sealed record StoryPromptTemplateRow(
    string StoryId,
    string Tier,
    string Genre,
    double TargetDurationSec,
    double ToleranceSec,
    int    BeatCount,
    string PromptTemplate);

/// <summary>
/// P2.2 — Pure-static pin of the per-story script-gen prompt template
/// matrix. Sealed so drift between FiveTier xUnit literals + the
/// production prompt skeleton trips the P2.2 lint. For T01..T09
/// (Tier, Target, Tolerance) must match
/// <c>SharedLibrary.RenderBudget.TierRenderBudgetMatrix</c> exactly.
/// T10..T13 are established here per P2.1 DeferredStoryIds.
/// </summary>
public static class StoryPromptTemplateMatrix
{
    public const string Ns = "cinema.phase2.script-gen";

    // ───── Canonical tier names (mirrors TierRenderBudgetMatrix) ─────
    public const string TierA = "A";
    public const string TierB = "B";
    public const string TierC = "C";

    // ───── Canonical prompt-template skeleton ─────
    // Slots: {storyId} {genre} {beatCount} {targetSec} {topic}
    // Deterministic — no LLM-side randomness at the template layer.
    private const string Skeleton =
        "[bharat-cinema|story={storyId}|genre={genre}|beats={beatCount}|target={targetSec}s]\n" +
        "Topic: {topic}\n" +
        "Produce exactly {beatCount} beats. Each beat: one sentence " +
        "of Bharat-native narration in N1-Telugu register, suitable " +
        "for natural-pace Sarvam TTS. Total spoken duration target " +
        "{targetSec} seconds. Deterministic, no improvisation.";

    internal static string Template(string storyId, string genre, int beatCount, double targetSec)
        => Skeleton
            .Replace("{storyId}",   storyId,                          StringComparison.Ordinal)
            .Replace("{genre}",     genre,                            StringComparison.Ordinal)
            .Replace("{beatCount}", beatCount.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{targetSec}", targetSec.ToString("F1", System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

    /// <summary>
    /// 13 rows sorted Ordinal by StoryId. T01..T09 budgets MUST match
    /// the P2.1 <c>TierRenderBudgetMatrix</c>. T10..T13 budgets are
    /// established here.
    /// </summary>
    public static readonly ImmutableArray<StoryPromptTemplateRow> Rows =
        ImmutableArray.Create(
            new StoryPromptTemplateRow("T01", TierA, "news",           30.0, 2.0, 5,  Template("T01", "news",           5,  30.0)),
            new StoryPromptTemplateRow("T02", TierA, "devotional",     30.0, 2.0, 5,  Template("T02", "devotional",     5,  30.0)),
            new StoryPromptTemplateRow("T03", TierA, "motivational",   30.0, 2.0, 5,  Template("T03", "motivational",   5,  30.0)),
            new StoryPromptTemplateRow("T04", TierB, "storytelling",   60.0, 3.0, 8,  Template("T04", "storytelling",   8,  60.0)),
            new StoryPromptTemplateRow("T05", TierB, "podcast",        90.0, 4.0, 10, Template("T05", "podcast",        10, 90.0)),
            new StoryPromptTemplateRow("T06", TierB, "history",        60.0, 3.0, 8,  Template("T06", "history",        8,  60.0)),
            new StoryPromptTemplateRow("T07", TierC, "mythology",      30.0, 4.0, 5,  Template("T07", "mythology",      5,  30.0)),
            new StoryPromptTemplateRow("T08", TierC, "kids",           30.0, 4.0, 5,  Template("T08", "kids",           5,  30.0)),
            new StoryPromptTemplateRow("T09", TierC, "explainer",      30.0, 4.0, 5,  Template("T09", "explainer",      5,  30.0)),
            // T10..T13 — established here per P2.1 DeferredStoryIds.
            // Tier-C creative-short slot (matches T07..T09 pattern):
            // 30s ± 4s, 5 beats, distinct Bharat-narrative genres.
            new StoryPromptTemplateRow("T10", TierC, "reflection",     30.0, 4.0, 5,  Template("T10", "reflection",     5,  30.0)),
            new StoryPromptTemplateRow("T11", TierC, "festival",       30.0, 4.0, 5,  Template("T11", "festival",       5,  30.0)),
            new StoryPromptTemplateRow("T12", TierC, "folk",           30.0, 4.0, 5,  Template("T12", "folk",           5,  30.0)),
            new StoryPromptTemplateRow("T13", TierC, "children",       30.0, 4.0, 5,  Template("T13", "children",       5,  30.0))
        );

    /// <summary>Lookup by StoryId. Throws <see cref="KeyNotFoundException"/>.</summary>
    public static StoryPromptTemplateRow For(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        foreach (var r in Rows)
            if (string.Equals(r.StoryId, storyId, StringComparison.Ordinal)) return r;
        throw new KeyNotFoundException(Ns + "|story-unknown|" + storyId);
    }

    /// <summary>
    /// Render the deterministic prompt for <paramref name="storyId"/>
    /// against an operator-supplied topic. Pure-static, no LLM call.
    /// </summary>
    public static string RenderPrompt(string storyId, string topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        var row = For(storyId);
        return row.PromptTemplate.Replace("{topic}", topic, StringComparison.Ordinal);
    }

    /// <summary>Canonical StoryIds sorted Ordinal (13 entries).</summary>
    public static readonly ImmutableArray<string> CanonicalStoryIds =
        Rows.Select(r => r.StoryId)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToImmutableArray();

    /// <summary>Canonical genres sorted Ordinal.</summary>
    public static readonly ImmutableArray<string> CanonicalGenres =
        Rows.Select(r => r.Genre)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(g => g, StringComparer.Ordinal)
            .ToImmutableArray();

    /// <summary>StoryIds newly established by P2.2 (were DeferredStoryIds at P2.1).</summary>
    public static readonly ImmutableArray<string> NewlyPinnedStoryIds =
        ImmutableArray.Create("T10", "T11", "T12", "T13");
}
