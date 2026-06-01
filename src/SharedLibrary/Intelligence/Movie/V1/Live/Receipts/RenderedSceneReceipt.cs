// Bharat Cinema OS · N28 Wave N28.2 — D7-new RenderedSceneReceipt.
//
// Sealed signed attestation that an ORDERED set of rendered shots
// (each itself a signed RenderedShotReceipt) came from the same
// AxisCell triple + ISceneComposer at a fixed UTC. Top rung of
// the three-tier provenance ladder (frame -> shot -> scene).
// Universal substrate — works for any tenant, zero pilot tokens.
//
// Per charter rule #6 the receipt body is primitive-only: the
// per-shot chain is encoded as ONE aggregated hex string
// (`ShotContentHashChainHex`) rather than an embedded collection.
//
// Reason-trace Ns: cinema.movie.live.rendered-scene.receipt

namespace SharedLibrary.Intelligence.Movie.V1.Live.Receipts;

/// <summary>
/// Per-scene composer-output receipt. Sibling to (NOT replacement
/// for) <see cref="RenderedShotReceipt"/>: the latter signs an
/// ORDERED CHAIN of frame receipts, this signs an ORDERED CHAIN
/// of shot receipts as one scene.
/// </summary>
public sealed record RenderedSceneReceipt(
    string         SceneId,
    string         StoryAxisTag,
    string         NativityAxisTag,
    string         FormatAxisTag,
    string         ComposerId,
    int            ShotCount,
    string         ShotContentHashChainHex,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset CompletedAtUtc,
    string         ContentHashHex,
    string         SignatureHex)
{
    /// <summary>Canonical body schema tag (versioned).</summary>
    public const string SchemaTag = "scene-v1";

    /// <summary>Charter fixed UTC for fixtures.</summary>
    public static readonly DateTimeOffset FixedFixtureUtc =
        RenderedFrameReceipt.FixedFixtureUtc;
}
