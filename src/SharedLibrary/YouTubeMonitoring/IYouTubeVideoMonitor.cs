// P1.8 — Read-only YouTube video monitoring surface for already-published
// URLs. The real Cinema OS does NOT push videos to YouTube; once a video
// is externally published the operator hands its URL to the OS for
// monitoring views / likes / content-policy status.
//
// Reason-trace Ns: cinema.prelaunch.ytmonitor.
//
// Two registered implementations:
//   * StubYouTubeVideoMonitor       — deterministic, Development binding.
//                                     Pulls the video id from the URL and
//                                     fabricates a stable zero-stats
//                                     snapshot. No network I/O.
//   * YouTubeDataApiV3VideoMonitor  — prod binding. Calls YouTube Data API
//                                     v3 via injected HttpClient. Requires
//                                     YOUTUBE_DATA_API__KEY in config;
//                                     missing key under non-Dev throws.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.YouTubeMonitoring;

/// <summary>P1.8 — content-policy status as reported by YouTube.</summary>
public enum YouTubePolicyStatus
{
    Unknown   = 0,
    Ok        = 1,
    Limited   = 2,
    Removed   = 3,
    Suspended = 4,
}

/// <summary>P1.8 — read-only snapshot of a published YouTube video.</summary>
public sealed record YouTubeVideoSnapshot(
    string                YoutubeUrl,
    string                VideoId,
    string                Title,
    long                  ViewCount,
    long                  LikeCount,
    long                  CommentCount,
    YouTubePolicyStatus   PolicyStatus,
    IReadOnlyList<string> PolicyFlags,
    string                FetchedAtUtcIso,
    string                Source);

/// <summary>
/// P1.8 — read-only monitor for an externally published YouTube URL.
/// Strictly observe-only; the implementation MUST NOT upload, edit,
/// comment, or otherwise mutate state on YouTube.
/// </summary>
public interface IYouTubeVideoMonitor
{
    public const string Ns = "cinema.prelaunch.ytmonitor";

    /// <summary>Fetch the current snapshot. Throws on malformed URL.</summary>
    Task<YouTubeVideoSnapshot> FetchAsync(string youtubeUrl, CancellationToken ct = default);
}
