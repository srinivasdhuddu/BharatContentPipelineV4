// VL.cog.feedback — Innovation 4.4: Failure Memory.
//
// Phase E captures per-engine failure RATES (count of failed runs ÷ total
// runs). That's enough to demote an engine, but not enough to ROUTE around
// known failure modes. Two engines may have identical 22% failure rates,
// yet one fails on Blender OOM (fixable: shrink the scene) while the other
// fails on missing voice assets (fixable: regenerate the voice).
//
// Failure Memory turns the rate into a PATTERN: for each engine, how many
// times did each kind of failure happen? The router consumes this pattern
// to make smarter decisions:
//
//   • "BlenderParametric crashes on >12 character scenes" — auto-route
//     those to Parallax2_5D
//   • "ffmpeg-cinematic times out on >5-min scripts" — split before render
//   • "voice quota hit 4× this hour" — back off and retry later
//
// This file is the ENUM + CLASSIFIER. The journal projection is in
// RenderOutcomeJournal.cs (extended with EngineFailurePattern). The
// JobOutcomeRecord carries an optional FailureReason so a single failed
// outcome can attribute itself.
//
// Locked properties (test-pinned):
//
//   1. PURE — Classify() is a side-effect-free string sniffer.
//   2. CASE-INSENSITIVE — error messages from worker logs vary in case.
//   3. EXHAUSTIVE FALLBACK — every input maps to exactly one enum value;
//      Unknown is the catch-all when no pattern matches.
//   4. ORDERING-INDEPENDENT — multiple matches resolve via priority list,
//      not first-match (so log-format reshuffles don't change verdicts).
//   5. STABLE ENUM ORDINALS — int values are persisted; never reorder.

using System;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Why a job (or batch) failed. Persisted as int — DO NOT REORDER.
/// </summary>
public enum RenderFailureReason
{
    /// <summary>Unattributed failure or no error message was available.</summary>
    Unknown            = 0,

    /// <summary>Asset was expected but never arrived (asset slot stayed empty).</summary>
    AssetMissing       = 1,

    /// <summary>Blender process ran out of memory (OOM) or crashed mid-render.</summary>
    BlenderOom         = 2,

    /// <summary>FFmpeg failed — codec, container, filter graph, or pixel-format issue.</summary>
    FfmpegCodec        = 3,

    /// <summary>Voice provider (Sarvam / Azure) returned 429 or quota exceeded.</summary>
    VoiceQuota         = 4,

    /// <summary>HTTP timeout / DNS / connection reset talking to a downstream service.</summary>
    NetworkTimeout     = 5,

    /// <summary>Render time exceeded the dispatcher's hard wall-clock cap.</summary>
    RenderTimeout      = 6,

    /// <summary>Worker died (host crash, OOM kill at OS level, container restarted).</summary>
    WorkerCrash        = 7,

    /// <summary>Disk full / write permission denied / artifact storage rejected the upload.</summary>
    StorageFailure     = 8,

    /// <summary>Input was structurally invalid (script too long, scene count of zero, etc.).</summary>
    InvalidInput       = 9,
}

/// <summary>
/// Pure projection from a free-text error message to a typed
/// <see cref="RenderFailureReason"/>. Used by the failure handlers and by
/// any future log-mining backfill.
/// </summary>
public static class RenderFailureClassifier
{
    /// <summary>
    /// Best-effort classification. Returns <see cref="RenderFailureReason.Unknown"/>
    /// when no pattern matches or the input is null/blank.
    /// </summary>
    public static RenderFailureReason Classify(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return RenderFailureReason.Unknown;

        var m = message.ToLowerInvariant();

        // Order matters when multiple patterns could match — most specific first.
        // Each branch is a small AND/OR group of the strongest signal words for
        // that failure mode.

        // VoiceQuota — "429" + "voice"/"sarvam"/"tts" OR explicit "quota"
        if ((m.Contains("429") && (m.Contains("voice") || m.Contains("sarvam") || m.Contains("tts")))
            || m.Contains("quota exceeded")
            || (m.Contains("quota") && (m.Contains("voice") || m.Contains("sarvam"))))
            return RenderFailureReason.VoiceQuota;

        // BlenderOom — "blender" + "oom"/"out of memory" OR explicit "killed (signal 9)"
        if ((m.Contains("blender") && (m.Contains("oom") || m.Contains("out of memory")))
            || m.Contains("killed (signal 9)"))
            return RenderFailureReason.BlenderOom;

        // FfmpegCodec — "ffmpeg" + "codec"/"pix_fmt"/"unsupported"/"invalid argument"
        if (m.Contains("ffmpeg") &&
            (m.Contains("codec") || m.Contains("pix_fmt") || m.Contains("unsupported")
             || m.Contains("invalid argument") || m.Contains("muxer")))
            return RenderFailureReason.FfmpegCodec;

        // RenderTimeout — explicit "render" + "timeout" OR "wall clock" + "exceeded"
        if ((m.Contains("render") && m.Contains("timeout"))
            || (m.Contains("wall") && m.Contains("exceeded")))
            return RenderFailureReason.RenderTimeout;

        // NetworkTimeout — generic timeout / dns / connection words
        if (m.Contains("timeout") || m.Contains("timed out")
            || m.Contains("dns") || m.Contains("connection refused")
            || m.Contains("connection reset"))
            return RenderFailureReason.NetworkTimeout;

        // AssetMissing — "asset" + "missing"/"not found"/"404"
        if (m.Contains("asset") && (m.Contains("missing") || m.Contains("not found") || m.Contains("404")))
            return RenderFailureReason.AssetMissing;

        // StorageFailure — "no space" / "disk full" / "permission denied" / "blob"+"failed"
        if (m.Contains("no space") || m.Contains("disk full")
            || m.Contains("permission denied")
            || (m.Contains("blob") && m.Contains("fail")))
            return RenderFailureReason.StorageFailure;

        // InvalidInput — "validation"/"invalid input"/"bad request"/"400"
        if (m.Contains("validation") || m.Contains("invalid input")
            || m.Contains("bad request") || m.Contains(" 400 "))
            return RenderFailureReason.InvalidInput;

        // WorkerCrash — "worker" + "crash"/"died"/"exit code"/"sigsegv"
        if (m.Contains("sigsegv")
            || (m.Contains("worker") && (m.Contains("crash") || m.Contains("died") || m.Contains("exit code"))))
            return RenderFailureReason.WorkerCrash;

        return RenderFailureReason.Unknown;
    }
}

/// <summary>
/// Per-engine failure-mode breakdown — produced by the journal alongside
/// the existing <c>EnginePrior</c>. Two engines with identical failure
/// rates can have wildly different patterns; the router consumes this to
/// make pattern-aware routing decisions.
/// </summary>
/// <param name="EngineId">The engine id (matches <c>EnginePrior.EngineId</c>).</param>
/// <param name="TotalFailureCount">Total failed runs in window — sum of <see cref="CountsByReason"/>.</param>
/// <param name="DominantReason">The reason with the highest count; <see cref="RenderFailureReason.Unknown"/> when no failures.</param>
/// <param name="CountsByReason">Per-reason failure tally. Keys with zero counts are omitted.</param>
public sealed record EngineFailurePattern(
    string EngineId,
    int TotalFailureCount,
    RenderFailureReason DominantReason,
    System.Collections.Generic.IReadOnlyDictionary<RenderFailureReason, int> CountsByReason);
