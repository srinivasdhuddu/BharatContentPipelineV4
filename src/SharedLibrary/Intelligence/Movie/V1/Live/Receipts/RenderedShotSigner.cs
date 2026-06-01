// Bharat Cinema OS · N27 Wave N27.2 — D5-future RenderedShotSigner.
//
// Pure-static canonicalize -> Blake2b-256 -> RSA textbook sign,
// mirroring RenderedFrameSigner verbatim. Charter triple D=2753,
// E=17, N=3233. Universal substrate: aggregates any uniform
// (AxisCell, ComposerId) chain of RenderedFrameReceipt into one
// signed RenderedShotReceipt.
//
// Reason-trace Ns: cinema.movie.live.rendered-shot.signer

using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Movie.V1.Live.Receipts;

public static class RenderedShotSigner
{
    public const string Ns = "cinema.movie.live.rendered-shot.signer";

    public static readonly BigInteger FixtureD = RenderedFrameSigner.FixtureD;
    public static readonly BigInteger FixtureE = RenderedFrameSigner.FixtureE;
    public static readonly BigInteger FixtureN = RenderedFrameSigner.FixtureN;

    /// <summary>
    /// Aggregated frame-chain hex = lowercase-hex of
    /// Blake2b-256( UTF-8( frames[0].ContentHashHex + "|"
    ///                   + frames[1].ContentHashHex + "|"
    ///                   + ... + frames[N-1].ContentHashHex ) ).
    /// Order-sensitive: any reorder / drop / insert flips the hex.
    /// </summary>
    public static string AggregateFrameChain(
        IReadOnlyList<RenderedFrameReceipt> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0)
            throw new ArgumentException($"{Ns}|empty-frame-list", nameof(frames));

        var sb = new StringBuilder();
        for (var i = 0; i < frames.Count; i++)
        {
            if (i > 0) sb.Append('|');
            var f = frames[i];
            if (string.IsNullOrEmpty(f.ContentHashHex))
                throw new ArgumentException(
                    $"{Ns}|frame[{i}]-missing-content-hash", nameof(frames));
            sb.Append(f.ContentHashHex);
        }
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var digest = Blake2bHash.Hash(bytes, 32).Digest;
        return ToLowerHex(digest);
    }

    /// <summary>
    /// Canonical body bytes:
    ///   shot-v1|{ShotId}|{Story}|{Nativity}|{Format}|{ComposerId}
    ///   |{FrameCount}|{ChainHex}|{StartedAtUtc:O}|{CompletedAtUtc:O}
    /// </summary>
    public static byte[] CanonicalBytes(
        string shotId, string story, string nativity, string format,
        string composerId, int frameCount, string chainHex,
        DateTimeOffset startedAtUtc, DateTimeOffset completedAtUtc)
    {
        var text = string.Create(CultureInfo.InvariantCulture,
            $"{RenderedShotReceipt.SchemaTag}|{shotId}|{story}|{nativity}|{format}|{composerId}|{frameCount}|{chainHex}|{startedAtUtc.UtcDateTime:O}|{completedAtUtc.UtcDateTime:O}");
        return Encoding.UTF8.GetBytes(text);
    }

    public static RenderedShotReceipt Sign(
        string                              shotId,
        AxisCell                            axisCell,
        ISceneComposer                      composer,
        IReadOnlyList<RenderedFrameReceipt> frames,
        DateTimeOffset                      startedAtUtc,
        DateTimeOffset                      completedAtUtc,
        BigInteger                          d,
        BigInteger                          n)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(shotId);
        ArgumentNullException.ThrowIfNull(axisCell);
        ArgumentNullException.ThrowIfNull(composer);
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0)
            throw new ArgumentException($"{Ns}|empty-frame-list", nameof(frames));

        // All frames must share the same axis triple and composer id —
        // a shot is by definition single-tenant single-composer.
        for (var i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            if (f.StoryAxisTag    != axisCell.StoryAxisTag    ||
                f.NativityAxisTag != axisCell.NativityAxisTag ||
                f.FormatAxisTag   != axisCell.FormatAxisTag)
                throw new InvalidOperationException(
                    $"{Ns}|frame[{i}]-axis-cell-mismatch|expected={axisCell.StoryAxisTag}/{axisCell.NativityAxisTag}/{axisCell.FormatAxisTag}|got={f.StoryAxisTag}/{f.NativityAxisTag}/{f.FormatAxisTag}");
            if (f.ComposerId != composer.ComposerId)
                throw new InvalidOperationException(
                    $"{Ns}|frame[{i}]-composer-mismatch|expected={composer.ComposerId}|got={f.ComposerId}");
        }

        var chainHex = AggregateFrameChain(frames);

        var bytes = CanonicalBytes(
            shotId,
            axisCell.StoryAxisTag,
            axisCell.NativityAxisTag,
            axisCell.FormatAxisTag,
            composer.ComposerId,
            frames.Count,
            chainHex,
            startedAtUtc,
            completedAtUtc);

        var contentDigest = Blake2bHash.Hash(bytes, 32).Digest;
        var contentHashHex = ToLowerHex(contentDigest);

        var msg = new BigInteger(contentDigest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        var sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return new RenderedShotReceipt(
            ShotId:                   shotId,
            StoryAxisTag:             axisCell.StoryAxisTag,
            NativityAxisTag:          axisCell.NativityAxisTag,
            FormatAxisTag:            axisCell.FormatAxisTag,
            ComposerId:               composer.ComposerId,
            FrameCount:               frames.Count,
            FrameContentHashChainHex: chainHex,
            StartedAtUtc:             startedAtUtc,
            CompletedAtUtc:           completedAtUtc,
            ContentHashHex:           contentHashHex,
            SignatureHex:             sigHex);
    }

    public static RenderedShotReceipt SignWithFixture(
        string shotId, AxisCell axisCell, ISceneComposer composer,
        IReadOnlyList<RenderedFrameReceipt> frames,
        DateTimeOffset startedAtUtc, DateTimeOffset completedAtUtc)
        => Sign(shotId, axisCell, composer, frames,
                startedAtUtc, completedAtUtc, FixtureD, FixtureN);

    public static bool Verify(RenderedShotReceipt receipt, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.ContentHashHex))            return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex))              return false;
        if (string.IsNullOrEmpty(receipt.FrameContentHashChainHex))  return false;

        var bytes = CanonicalBytes(
            receipt.ShotId,
            receipt.StoryAxisTag,
            receipt.NativityAxisTag,
            receipt.FormatAxisTag,
            receipt.ComposerId,
            receipt.FrameCount,
            receipt.FrameContentHashChainHex,
            receipt.StartedAtUtc,
            receipt.CompletedAtUtc);

        var contentDigest = Blake2bHash.Hash(bytes, 32).Digest;
        var contentHashHex = ToLowerHex(contentDigest);
        if (!string.Equals(contentHashHex, receipt.ContentHashHex,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(contentDigest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse("0" + receipt.SignatureHex,
            NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, e, n);
        return recovered == expectedMsg;
    }

    public static bool VerifyWithFixture(RenderedShotReceipt receipt)
        => Verify(receipt, FixtureE, FixtureN);

    /// <summary>
    /// Verify the receipt's chain field matches the actual ordered
    /// list of per-frame receipts. Use this in conjunction with
    /// <see cref="Verify"/> to prove the frame chain was NOT
    /// reordered / dropped / inserted after signing AND each
    /// individual frame receipt still verifies under the fixture.
    /// </summary>
    public static bool VerifyFrames(
        RenderedShotReceipt receipt,
        IReadOnlyList<RenderedFrameReceipt> frames)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentNullException.ThrowIfNull(frames);

        if (frames.Count != receipt.FrameCount) return false;

        // Each per-frame receipt must itself verify under the fixture.
        for (var i = 0; i < frames.Count; i++)
        {
            if (!RenderedFrameSigner.VerifyWithFixture(frames[i]))
                return false;
        }

        var chainHex = AggregateFrameChain(frames);
        return string.Equals(chainHex, receipt.FrameContentHashChainHex,
                             StringComparison.OrdinalIgnoreCase);
    }

    private static string ToLowerHex(byte[] bytes)
    {
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes)
            sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}
