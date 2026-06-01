// P1.8 — Pure URL parser for YouTube video URLs. Used by both the stub
// and the prod Data-API-v3 adapter to extract the video id before
// dispatching. Reason-trace Ns: cinema.prelaunch.ytmonitor.

using System;
using System.Text.RegularExpressions;

namespace SharedLibrary.YouTubeMonitoring;

public static class YouTubeUrlParser
{
    public const string Ns = "cinema.prelaunch.ytmonitor";

    // youtube.com/watch?v=<id>, youtu.be/<id>, youtube.com/shorts/<id>,
    // youtube.com/embed/<id>. Video id is exactly 11 chars [A-Za-z0-9_-].
    private static readonly Regex Watch = new(
        @"[?&]v=(?<id>[A-Za-z0-9_-]{11})\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex Short = new(
        @"youtu\.be/(?<id>[A-Za-z0-9_-]{11})\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex Shorts = new(
        @"/shorts/(?<id>[A-Za-z0-9_-]{11})\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex Embed = new(
        @"/embed/(?<id>[A-Za-z0-9_-]{11})\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Extract the 11-char YouTube video id from a URL. Throws
    /// <see cref="ArgumentException"/> with reason-trace
    /// <c>cinema.prelaunch.ytmonitor|url|malformed</c> when the URL is
    /// not a recognisable YouTube video URL.
    /// </summary>
    public static string ExtractVideoId(string youtubeUrl)
    {
        if (string.IsNullOrWhiteSpace(youtubeUrl))
            throw new ArgumentException(Ns + "|url|empty", nameof(youtubeUrl));

        foreach (var rx in new[] { Watch, Short, Shorts, Embed })
        {
            var m = rx.Match(youtubeUrl);
            if (m.Success) return m.Groups["id"].Value;
        }

        throw new ArgumentException(
            Ns + "|url|malformed|input=" + youtubeUrl, nameof(youtubeUrl));
    }
}
