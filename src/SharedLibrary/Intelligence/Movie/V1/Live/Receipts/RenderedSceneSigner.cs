// Bharat Cinema OS · N28 Wave N28.2 — D7-new RenderedSceneSigner.
//
// Pure-static canonicalize -> Blake2b-256 -> RSA textbook sign,
// mirroring RenderedShotSigner verbatim. Charter triple D=2753,
// E=17, N=3233. Universal substrate: aggregates any uniform
// (AxisCell, ComposerId) chain of RenderedShotReceipt into one
// signed RenderedSceneReceipt.
//
// Reason-trace Ns: cinema.movie.live.rendered-scene.signer

using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Movie.V1.Live.Receipts;

public static class RenderedSceneSigner
{
    public const string Ns = "cinema.movie.live.rendered-scene.signer";

    public static readonly BigInteger FixtureD = RenderedFrameSigner.FixtureD;
    public static readonly BigInteger FixtureE = RenderedFrameSigner.FixtureE;
    public static readonly BigInteger FixtureN = RenderedFrameSigner.FixtureN;

    /// <summary>
    /// Aggregated shot-chain hex = lowercase-hex of
    /// Blake2b-256( UTF-8( shots[0].ContentHashHex + "|"
    ///                   + shots[1].ContentHashHex + "|"
    ///                   + ... + shots[N-1].ContentHashHex ) ).
    /// Order-sensitive: any reorder / drop / insert flips the hex.
    /// </summary>
    public static string AggregateShotChain(
        IReadOnlyList<RenderedShotReceipt> shots)
    {
        ArgumentNullException.ThrowIfNull(shots);
        if (shots.Count == 0)
            throw new ArgumentException($"{Ns}|empty-shot-list", nameof(shots));

        var sb = new StringBuilder();
        for (var i = 0; i < shots.Count; i++)
        {
            if (i > 0) sb.Append('|');
            var s = shots[i];
            if (string.IsNullOrEmpty(s.ContentHashHex))
                throw new ArgumentException(
                    $"{Ns}|shot[{i}]-missing-content-hash", nameof(shots));
            sb.Append(s.ContentHashHex);
        }
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var digest = Blake2bHash.Hash(bytes, 32).Digest;
        return ToLowerHex(digest);
    }

    /// <summary>
    /// Canonical body bytes:
    ///   scene-v1|{SceneId}|{Story}|{Nativity}|{Format}|{ComposerId}
    ///   |{ShotCount}|{ChainHex}|{StartedAtUtc:O}|{CompletedAtUtc:O}
    /// </summary>
    public static byte[] CanonicalBytes(
        string sceneId, string story, string nativity, string format,
        string composerId, int shotCount, string chainHex,
        DateTimeOffset startedAtUtc, DateTimeOffset completedAtUtc)
    {
        var text = string.Create(CultureInfo.InvariantCulture,
            $"{RenderedSceneReceipt.SchemaTag}|{sceneId}|{story}|{nativity}|{format}|{composerId}|{shotCount}|{chainHex}|{startedAtUtc.UtcDateTime:O}|{completedAtUtc.UtcDateTime:O}");
        return Encoding.UTF8.GetBytes(text);
    }

    public static RenderedSceneReceipt Sign(
        string                             sceneId,
        AxisCell                           axisCell,
        ISceneComposer                     composer,
        IReadOnlyList<RenderedShotReceipt> shots,
        DateTimeOffset                     startedAtUtc,
        DateTimeOffset                     completedAtUtc,
        BigInteger                         d,
        BigInteger                         n)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sceneId);
        ArgumentNullException.ThrowIfNull(axisCell);
        ArgumentNullException.ThrowIfNull(composer);
        ArgumentNullException.ThrowIfNull(shots);
        if (shots.Count == 0)
            throw new ArgumentException($"{Ns}|empty-shot-list", nameof(shots));

        // All shots must share the same axis triple and composer id —
        // a scene is by definition single-tenant single-composer.
        for (var i = 0; i < shots.Count; i++)
        {
            var s = shots[i];
            if (s.StoryAxisTag    != axisCell.StoryAxisTag    ||
                s.NativityAxisTag != axisCell.NativityAxisTag ||
                s.FormatAxisTag   != axisCell.FormatAxisTag)
                throw new InvalidOperationException(
                    $"{Ns}|shot[{i}]-axis-cell-mismatch|expected={axisCell.StoryAxisTag}/{axisCell.NativityAxisTag}/{axisCell.FormatAxisTag}|got={s.StoryAxisTag}/{s.NativityAxisTag}/{s.FormatAxisTag}");
            if (s.ComposerId != composer.ComposerId)
                throw new InvalidOperationException(
                    $"{Ns}|shot[{i}]-composer-mismatch|expected={composer.ComposerId}|got={s.ComposerId}");
        }

        var chainHex = AggregateShotChain(shots);

        var bytes = CanonicalBytes(
            sceneId,
            axisCell.StoryAxisTag,
            axisCell.NativityAxisTag,
            axisCell.FormatAxisTag,
            composer.ComposerId,
            shots.Count,
            chainHex,
            startedAtUtc,
            completedAtUtc);

        var contentDigest = Blake2bHash.Hash(bytes, 32).Digest;
        var contentHashHex = ToLowerHex(contentDigest);

        var msg = new BigInteger(contentDigest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        var sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return new RenderedSceneReceipt(
            SceneId:                 sceneId,
            StoryAxisTag:            axisCell.StoryAxisTag,
            NativityAxisTag:         axisCell.NativityAxisTag,
            FormatAxisTag:           axisCell.FormatAxisTag,
            ComposerId:              composer.ComposerId,
            ShotCount:               shots.Count,
            ShotContentHashChainHex: chainHex,
            StartedAtUtc:            startedAtUtc,
            CompletedAtUtc:          completedAtUtc,
            ContentHashHex:          contentHashHex,
            SignatureHex:            sigHex);
    }

    public static RenderedSceneReceipt SignWithFixture(
        string sceneId, AxisCell axisCell, ISceneComposer composer,
        IReadOnlyList<RenderedShotReceipt> shots,
        DateTimeOffset startedAtUtc, DateTimeOffset completedAtUtc)
        => Sign(sceneId, axisCell, composer, shots,
                startedAtUtc, completedAtUtc, FixtureD, FixtureN);

    public static bool Verify(RenderedSceneReceipt receipt, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.ContentHashHex))           return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex))             return false;
        if (string.IsNullOrEmpty(receipt.ShotContentHashChainHex))  return false;

        var bytes = CanonicalBytes(
            receipt.SceneId,
            receipt.StoryAxisTag,
            receipt.NativityAxisTag,
            receipt.FormatAxisTag,
            receipt.ComposerId,
            receipt.ShotCount,
            receipt.ShotContentHashChainHex,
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

    public static bool VerifyWithFixture(RenderedSceneReceipt receipt)
        => Verify(receipt, FixtureE, FixtureN);

    /// <summary>
    /// Verify the receipt's chain field matches the actual ordered
    /// list of per-shot receipts. Use this in conjunction with
    /// <see cref="Verify"/> to prove the shot chain was NOT
    /// reordered / dropped / inserted after signing AND each
    /// individual shot receipt still verifies under the fixture.
    /// </summary>
    public static bool VerifyShots(
        RenderedSceneReceipt receipt,
        IReadOnlyList<RenderedShotReceipt> shots)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentNullException.ThrowIfNull(shots);

        if (shots.Count != receipt.ShotCount) return false;

        for (var i = 0; i < shots.Count; i++)
        {
            if (!RenderedShotSigner.VerifyWithFixture(shots[i]))
                return false;
        }

        var chainHex = AggregateShotChain(shots);
        return string.Equals(chainHex, receipt.ShotContentHashChainHex,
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
