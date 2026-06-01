// P2.4 — Signed pin of the per-story Telugu (N1) voice-track budget
// allocation contract + deterministic trim/pad PLAN math for the
// Bharat Five-Tier cinema pipeline. Pure-static, sealed.
// Reason-trace Ns: cinema.phase2.telugu-voice.
//
// AUDIT (2026-05-14, audit-before-draft Rule 13):
//   • `src/VoiceService/Program.cs` registers `SarvamVoiceService`
//     (HTTP client → api.sarvam.ai). That layer renders WHOLE
//     utterances per-language. No per-beat budget contract.
//   • `OrchestratorService/Services/StageExecutors/VoiceStageExecutor`
//     wraps narration generation but does NOT honour per-beat
//     budgets — no trim, no pad, no policy.
//   • The T02 baseline-43 failure ("reel renders end-to-end on the
//     laptop": 90s actual vs 30s±2s expected) traces directly to
//     this missing allocation: 5 beats × Sarvam-natural-pace ≈ 18s
//     per beat → 90s total. P2.4 pins the CONTRACT + the PLAN
//     math; P2.7 wires the actual ffmpeg trim/pad path at the
//     render-dispatch callsite. T02 truly closes at P2.7 E2E.
//   • No `TeluguVoiceBeatBudget*` surface in `SharedLibrary/`. Greenfield.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins (1) the per-beat target/tolerance contract
//   derived from `TierRenderBudgetMatrix` ÷ `StoryPromptTemplateMatrix`
//   beat count, and (2) the deterministic trim/pad PLAN math given an
//   observed per-beat actual. It does NOT invoke Sarvam TTS, does
//   NOT mux audio bytes, does NOT touch ffmpeg. Those land at P2.7.
//   T02 baseline-43 failure REMAINS baseline-tolerated through P2.4;
//   genuine closure = P2.7. The plan math here is the contract that
//   P2.7 must obey.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using SharedLibrary.Narrative.Prompts;
using SharedLibrary.RenderBudget;

namespace SharedLibrary.Voice;

/// <summary>P2.4 — one per-story Telugu voice-budget row.</summary>
public sealed record TeluguVoiceBeatBudgetRow(
    string StoryId,
    string Tier,
    int    BeatCount,
    double TotalTargetSec,
    double TotalToleranceSec,
    double PerBeatTargetSec,
    double PerBeatToleranceSec);

/// <summary>P2.4 — deterministic per-beat trim/pad plan.</summary>
public sealed record VoiceBeatPlan(
    string StoryId,
    int    BeatIndex,
    double ObservedSec,
    double TargetSec,
    double ToleranceSec,
    double TrimSec,
    double PadSec,
    bool   WithinBand,
    string Reason);

/// <summary>
/// P2.4 — Pure-static pin of the per-story Telugu (N1) voice-track
/// budget contract + trim/pad PLAN math. For all 13 stories (T01..T13).
/// </summary>
public static class TeluguVoiceBeatBudgetMatrix
{
    public const string Ns       = "cinema.phase2.telugu-voice";
    public const string Language = "te";

    /// <summary>13 rows sorted Ordinal by StoryId.</summary>
    public static readonly ImmutableArray<TeluguVoiceBeatBudgetRow> Rows =
        BuildRows();

    private static ImmutableArray<TeluguVoiceBeatBudgetRow> BuildRows()
    {
        var b = ImmutableArray.CreateBuilder<TeluguVoiceBeatBudgetRow>();
        foreach (var script in StoryPromptTemplateMatrix.Rows)
        {
            double total      = script.TargetDurationSec;
            double totTol     = script.ToleranceSec;
            int    beats      = script.BeatCount;
            double perBeat    = total  / beats;
            double perBeatTol = totTol / beats;
            b.Add(new TeluguVoiceBeatBudgetRow(
                StoryId:             script.StoryId,
                Tier:                script.Tier,
                BeatCount:           beats,
                TotalTargetSec:      total,
                TotalToleranceSec:   totTol,
                PerBeatTargetSec:    perBeat,
                PerBeatToleranceSec: perBeatTol));
        }
        return b.ToImmutable();
    }

    /// <summary>Lookup by StoryId. Throws <see cref="KeyNotFoundException"/>.</summary>
    public static TeluguVoiceBeatBudgetRow For(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        foreach (var r in Rows)
            if (string.Equals(r.StoryId, storyId, StringComparison.Ordinal)) return r;
        throw new KeyNotFoundException(Ns + "|story-unknown|" + storyId);
    }

    /// <summary>True if <paramref name="observedSec"/> is within ±tolerance of perBeat target.</summary>
    public static bool HonoursBeat(TeluguVoiceBeatBudgetRow row, double observedSec)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (double.IsNaN(observedSec) || double.IsInfinity(observedSec) || observedSec < 0.0)
            return false;
        double lo = row.PerBeatTargetSec - row.PerBeatToleranceSec;
        double hi = row.PerBeatTargetSec + row.PerBeatToleranceSec;
        return observedSec >= lo && observedSec <= hi;
    }

    /// <summary>
    /// Pure-static deterministic plan. Returns the trim (seconds to
    /// remove from tail of beat audio) or pad (seconds of silence to
    /// append) required to honour the per-beat budget exactly at the
    /// target value when out-of-band. Never both non-zero.
    /// </summary>
    public static VoiceBeatPlan Plan(TeluguVoiceBeatBudgetRow row, int beatIndex, double observedSec)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (beatIndex < 0 || beatIndex >= row.BeatCount)
            throw new ArgumentOutOfRangeException(nameof(beatIndex),
                Ns + "|beat-index-out-of-range|story=" + row.StoryId
                   + "|index=" + beatIndex + "|count=" + row.BeatCount);
        if (double.IsNaN(observedSec) || double.IsInfinity(observedSec) || observedSec < 0.0)
            throw new ArgumentOutOfRangeException(nameof(observedSec),
                Ns + "|observed-invalid|story=" + row.StoryId + "|sec=" + observedSec);

        double lo = row.PerBeatTargetSec - row.PerBeatToleranceSec;
        double hi = row.PerBeatTargetSec + row.PerBeatToleranceSec;

        if (observedSec >= lo && observedSec <= hi)
            return new VoiceBeatPlan(row.StoryId, beatIndex, observedSec,
                row.PerBeatTargetSec, row.PerBeatToleranceSec,
                TrimSec: 0.0, PadSec: 0.0,
                WithinBand: true,
                Reason: Ns + "|within-band|story=" + row.StoryId + "|beat=" + beatIndex);

        if (observedSec > hi)
        {
            double trim = observedSec - row.PerBeatTargetSec;
            return new VoiceBeatPlan(row.StoryId, beatIndex, observedSec,
                row.PerBeatTargetSec, row.PerBeatToleranceSec,
                TrimSec: trim, PadSec: 0.0,
                WithinBand: false,
                Reason: Ns + "|trim-tail|story=" + row.StoryId + "|beat=" + beatIndex
                          + "|trim=" + trim.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
        }

        // observedSec < lo
        double pad = row.PerBeatTargetSec - observedSec;
        return new VoiceBeatPlan(row.StoryId, beatIndex, observedSec,
            row.PerBeatTargetSec, row.PerBeatToleranceSec,
            TrimSec: 0.0, PadSec: pad,
            WithinBand: false,
            Reason: Ns + "|pad-silence|story=" + row.StoryId + "|beat=" + beatIndex
                      + "|pad=" + pad.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Canonical StoryIds sorted Ordinal (13 entries).</summary>
    public static readonly ImmutableArray<string> CanonicalStoryIds =
        Rows.Select(r => r.StoryId)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToImmutableArray();
}
