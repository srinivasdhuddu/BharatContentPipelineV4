// P1.8 — Deterministic Development / charter binding of IYouTubeVideoMonitor.
// No network I/O. Returns a stable zero-stats snapshot keyed off the
// parsed video id so tests are bit-replayable.
// Reason-trace Ns: cinema.prelaunch.ytmonitor.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.YouTubeMonitoring;

public sealed class StubYouTubeVideoMonitor : IYouTubeVideoMonitor
{
    public const string Ns = IYouTubeVideoMonitor.Ns;
    public const string SourceTag = "stub";

    private readonly TimeProvider _clock;

    public StubYouTubeVideoMonitor(TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
    }

    public Task<YouTubeVideoSnapshot> FetchAsync(string youtubeUrl, CancellationToken ct = default)
    {
        var videoId = YouTubeUrlParser.ExtractVideoId(youtubeUrl);
        var nowIso  = _clock.GetUtcNow().UtcDateTime
                            .ToString("O", CultureInfo.InvariantCulture);
        var snap = new YouTubeVideoSnapshot(
            YoutubeUrl:      youtubeUrl,
            VideoId:         videoId,
            Title:           $"stub|{videoId}",
            ViewCount:       0,
            LikeCount:       0,
            CommentCount:    0,
            PolicyStatus:    YouTubePolicyStatus.Unknown,
            PolicyFlags:     Array.Empty<string>(),
            FetchedAtUtcIso: nowIso,
            Source:          SourceTag);
        return Task.FromResult(snap);
    }
}
