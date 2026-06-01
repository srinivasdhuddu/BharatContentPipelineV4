// Bharat Cinema OS · N27 Wave N27.2 — D5-future RenderedShotReceipt.
//
// Sealed signed attestation that an ORDERED set of rendered PNG
// frames came from the same AxisCell triple + ISceneComposer at
// a fixed UTC. Universal substrate — works for any tenant, zero
// pilot tokens.
//
// Per charter rule #6 the receipt body is primitive-only: the
// per-frame chain is encoded as ONE aggregated hex string
// (`FrameContentHashChainHex`) rather than an embedded collection.
// The full list of per-frame receipts is reconstructable from
// disk; the chain hex makes any per-frame mutation, reorder,
// drop, or insert detectable at shot-verify time.
//
// Reason-trace Ns: cinema.movie.live.rendered-shot.receipt

namespace SharedLibrary.Intelligence.Movie.V1.Live.Receipts;

/// <summary>
/// Per-shot composer-output receipt. Sibling to (NOT replacement
/// for) <see cref="RenderedFrameReceipt"/>: the latter signs ONE
/// PNG frame, this signs an ORDERED CHAIN of frame receipts as
/// one shot.
/// </summary>
public sealed record RenderedShotReceipt(
    string         ShotId,
    string         StoryAxisTag,
    string         NativityAxisTag,
    string         FormatAxisTag,
    string         ComposerId,
    int            FrameCount,
    string         FrameContentHashChainHex,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset CompletedAtUtc,
    string         ContentHashHex,
    string         SignatureHex)
{
    /// <summary>Canonical body schema tag (versioned).</summary>
    public const string SchemaTag = "shot-v1";

    /// <summary>Charter fixed UTC for fixtures.</summary>
    public static readonly DateTimeOffset FixedFixtureUtc =
        RenderedFrameReceipt.FixedFixtureUtc;
}
