// Bharat Cinema OS · N25 Wave N25.2 — D2 RenderedFrameReceipt.
//
// Sealed signed attestation that ONE rendered PNG frame came from
// a specific AxisCell triple + ISceneComposer at a fixed UTC.
// Universal substrate — works for any tenant, zero pilot tokens.
//
// Reason-trace Ns: cinema.movie.live.rendered-frame.receipt

namespace SharedLibrary.Intelligence.Movie.V1.Live.Receipts;

/// <summary>
/// Per-frame composer-output receipt. Sibling to (NOT replacement
/// for) <see cref="CinematicLiveMovieReceipt"/>: the latter covers
/// the full audio+mux pipeline output (.mp4), this covers a single
/// composer-rendered PNG bound to its axis-cell of origin.
/// </summary>
public sealed record RenderedFrameReceipt(
    string         StoryAxisTag,
    string         NativityAxisTag,
    string         FormatAxisTag,
    string         ComposerId,
    string         FrameRelPath,
    long           FrameBytes,
    string         FrameHashBlake2bHex,
    int            WidthPx,
    int            HeightPx,
    int            Samples,
    DateTimeOffset RenderedAtUtc,
    string         ContentHashHex,
    string         SignatureHex)
{
    /// <summary>Canonical body schema tag (versioned).</summary>
    public const string SchemaTag = "v1";

    /// <summary>Charter fixed UTC for fixtures.</summary>
    public static readonly DateTimeOffset FixedFixtureUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);
}
