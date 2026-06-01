// P1.8 — Production binding of IYouTubeVideoMonitor. Calls YouTube Data
// API v3 (https://www.googleapis.com/youtube/v3/videos?id=<id>&part=...)
// through an injected HttpClient. Requires YOUTUBE_DATA_API__KEY from
// IConfiguration. STRICTLY READ-ONLY — only GETs the `videos` endpoint.
//
// Reason-trace Ns: cinema.prelaunch.ytmonitor.
//
// Honesty note: the adapter is wire-correct (request shape, response
// parser, policy-status mapping) but has not been exercised against
// the live API in this commit. P1.8 ships the surface; live key + smoke
// is operator boundary.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.YouTubeMonitoring;

public sealed class YouTubeDataApiV3VideoMonitor : IYouTubeVideoMonitor
{
    public const string Ns          = IYouTubeVideoMonitor.Ns;
    public const string SourceTag   = "youtube-data-api-v3";
    public const string ConfigKey   = "YOUTUBE_DATA_API__KEY";
    public const string Endpoint    = "https://www.googleapis.com/youtube/v3/videos";

    private readonly HttpClient _http;
    private readonly string     _apiKey;
    private readonly TimeProvider _clock;

    public YouTubeDataApiV3VideoMonitor(HttpClient http, string apiKey, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ArgumentException(Ns + "|api-key-empty", nameof(apiKey));
        _http   = http;
        _apiKey = apiKey;
        _clock  = clock ?? TimeProvider.System;
    }

    public async Task<YouTubeVideoSnapshot> FetchAsync(string youtubeUrl, CancellationToken ct = default)
    {
        var videoId = YouTubeUrlParser.ExtractVideoId(youtubeUrl);

        var uri = $"{Endpoint}?part=snippet,statistics,status&id={Uri.EscapeDataString(videoId)}&key={Uri.EscapeDataString(_apiKey)}";

        using var resp = await _http.GetAsync(uri, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var payload = await resp.Content.ReadFromJsonAsync<YtVideosResponse>(cancellationToken: ct).ConfigureAwait(false)
                      ?? throw new InvalidOperationException(Ns + "|response-null");

        if (payload.Items is null || payload.Items.Count == 0)
            throw new InvalidOperationException(Ns + "|video-not-found|id=" + videoId);

        var item = payload.Items[0];
        var snap = new YouTubeVideoSnapshot(
            YoutubeUrl:      youtubeUrl,
            VideoId:         videoId,
            Title:           item.Snippet?.Title ?? string.Empty,
            ViewCount:       ParseLong(item.Statistics?.ViewCount),
            LikeCount:       ParseLong(item.Statistics?.LikeCount),
            CommentCount:    ParseLong(item.Statistics?.CommentCount),
            PolicyStatus:    MapPolicyStatus(item.Status),
            PolicyFlags:     CollectFlags(item.Status),
            FetchedAtUtcIso: _clock.GetUtcNow().UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            Source:          SourceTag);
        return snap;
    }

    public static long ParseLong(string? s)
        => long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0L;

    public static YouTubePolicyStatus MapPolicyStatus(YtStatus? status)
    {
        if (status is null) return YouTubePolicyStatus.Unknown;
        // Data API v3 status.privacyStatus = public|private|unlisted
        // Data API v3 status.uploadStatus  = processed|failed|rejected|deleted|uploaded
        var upload = (status.UploadStatus ?? string.Empty).ToLowerInvariant();
        return upload switch
        {
            "processed" => YouTubePolicyStatus.Ok,
            "uploaded"  => YouTubePolicyStatus.Ok,
            "failed"    => YouTubePolicyStatus.Limited,
            "rejected"  => YouTubePolicyStatus.Removed,
            "deleted"   => YouTubePolicyStatus.Removed,
            _           => YouTubePolicyStatus.Unknown,
        };
    }

    public static IReadOnlyList<string> CollectFlags(YtStatus? status)
    {
        if (status is null) return Array.Empty<string>();
        var flags = new List<string>();
        if (!string.IsNullOrWhiteSpace(status.UploadStatus))  flags.Add($"uploadStatus={status.UploadStatus}");
        if (!string.IsNullOrWhiteSpace(status.PrivacyStatus)) flags.Add($"privacyStatus={status.PrivacyStatus}");
        if (!string.IsNullOrWhiteSpace(status.FailureReason)) flags.Add($"failureReason={status.FailureReason}");
        if (!string.IsNullOrWhiteSpace(status.RejectionReason)) flags.Add($"rejectionReason={status.RejectionReason}");
        return flags;
    }

    // ── Data API v3 response shapes (minimal) ──────────────────────────
    public sealed class YtVideosResponse
    {
        [JsonPropertyName("items")] public List<YtVideoItem>? Items { get; set; }
    }
    public sealed class YtVideoItem
    {
        [JsonPropertyName("id")]         public string?       Id         { get; set; }
        [JsonPropertyName("snippet")]    public YtSnippet?    Snippet    { get; set; }
        [JsonPropertyName("statistics")] public YtStatistics? Statistics { get; set; }
        [JsonPropertyName("status")]     public YtStatus?     Status     { get; set; }
    }
    public sealed class YtSnippet
    {
        [JsonPropertyName("title")] public string? Title { get; set; }
    }
    public sealed class YtStatistics
    {
        [JsonPropertyName("viewCount")]    public string? ViewCount    { get; set; }
        [JsonPropertyName("likeCount")]    public string? LikeCount    { get; set; }
        [JsonPropertyName("commentCount")] public string? CommentCount { get; set; }
    }
    public sealed class YtStatus
    {
        [JsonPropertyName("uploadStatus")]    public string? UploadStatus    { get; set; }
        [JsonPropertyName("privacyStatus")]   public string? PrivacyStatus   { get; set; }
        [JsonPropertyName("failureReason")]   public string? FailureReason   { get; set; }
        [JsonPropertyName("rejectionReason")] public string? RejectionReason { get; set; }
    }
}
