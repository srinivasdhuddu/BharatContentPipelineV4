// Bharat Cinema OS · N25 Wave N25.2 — D2 RenderedFrameSigner.
//
// Pure-static canonicalize -> Blake2b-256 -> RSA textbook sign,
// mirroring YouTubeMasterSigner verbatim. Charter triple D=2753,
// E=17, N=3233. Universal substrate: signs any AxisCell + composer
// + PNG bytes triple, no pilot vocabulary.
//
// Reason-trace Ns: cinema.movie.live.rendered-frame.signer

using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Movie.V1.Live.Receipts;

public static class RenderedFrameSigner
{
    public const string Ns = "cinema.movie.live.rendered-frame.signer";

    public static readonly BigInteger FixtureD = new(2753);
    public static readonly BigInteger FixtureE = new(17);
    public static readonly BigInteger FixtureN = new(3233);

    /// <summary>
    /// Canonical body bytes:
    ///   v1|{Story}|{Nativity}|{Format}|{ComposerId}|{RelPath}
    ///   |{Bytes}|{FrameHashHex}|{W}|{H}|{Samples}|{RenderedAtUtc:O}
    /// All fields invariant-culture, frame hash lowercase hex.
    /// </summary>
    public static byte[] CanonicalBytes(
        string story, string nativity, string format,
        string composerId, string frameRelPath,
        long frameBytes, string frameHashHex,
        int widthPx, int heightPx, int samples,
        DateTimeOffset renderedAtUtc)
    {
        var text = string.Create(CultureInfo.InvariantCulture,
            $"{RenderedFrameReceipt.SchemaTag}|{story}|{nativity}|{format}|{composerId}|{frameRelPath}|{frameBytes}|{frameHashHex}|{widthPx}|{heightPx}|{samples}|{renderedAtUtc.UtcDateTime:O}");
        return Encoding.UTF8.GetBytes(text);
    }

    public static RenderedFrameReceipt Sign(
        AxisCell        axisCell,
        ISceneComposer  composer,
        string          frameRelPath,
        byte[]          framePngBytes,
        int             widthPx,
        int             heightPx,
        int             samples,
        DateTimeOffset  renderedAtUtc,
        BigInteger      d,
        BigInteger      n)
    {
        ArgumentNullException.ThrowIfNull(axisCell);
        ArgumentNullException.ThrowIfNull(composer);
        ArgumentException.ThrowIfNullOrWhiteSpace(frameRelPath);
        ArgumentNullException.ThrowIfNull(framePngBytes);
        if (framePngBytes.Length == 0)
            throw new ArgumentException($"{Ns}|frame-bytes-empty", nameof(framePngBytes));
        if (widthPx  <= 0) throw new ArgumentOutOfRangeException(nameof(widthPx));
        if (heightPx <= 0) throw new ArgumentOutOfRangeException(nameof(heightPx));
        if (samples  <= 0) throw new ArgumentOutOfRangeException(nameof(samples));

        var frameDigest = Blake2bHash.Hash(framePngBytes, 32).Digest;
        var frameHashHex = ToLowerHex(frameDigest);

        var bytes  = CanonicalBytes(
            axisCell.StoryAxisTag,
            axisCell.NativityAxisTag,
            axisCell.FormatAxisTag,
            composer.ComposerId,
            frameRelPath,
            framePngBytes.LongLength,
            frameHashHex,
            widthPx, heightPx, samples,
            renderedAtUtc);

        var contentDigest = Blake2bHash.Hash(bytes, 32).Digest;
        var contentHashHex = ToLowerHex(contentDigest);

        var msg = new BigInteger(contentDigest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        var sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return new RenderedFrameReceipt(
            StoryAxisTag:        axisCell.StoryAxisTag,
            NativityAxisTag:     axisCell.NativityAxisTag,
            FormatAxisTag:       axisCell.FormatAxisTag,
            ComposerId:          composer.ComposerId,
            FrameRelPath:        frameRelPath,
            FrameBytes:          framePngBytes.LongLength,
            FrameHashBlake2bHex: frameHashHex,
            WidthPx:             widthPx,
            HeightPx:            heightPx,
            Samples:             samples,
            RenderedAtUtc:       renderedAtUtc,
            ContentHashHex:      contentHashHex,
            SignatureHex:        sigHex);
    }

    public static RenderedFrameReceipt SignWithFixture(
        AxisCell axisCell, ISceneComposer composer,
        string frameRelPath, byte[] framePngBytes,
        int widthPx, int heightPx, int samples,
        DateTimeOffset renderedAtUtc)
        => Sign(axisCell, composer, frameRelPath, framePngBytes,
                widthPx, heightPx, samples, renderedAtUtc,
                FixtureD, FixtureN);

    public static bool Verify(RenderedFrameReceipt receipt, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.ContentHashHex)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex))   return false;
        if (string.IsNullOrEmpty(receipt.FrameHashBlake2bHex)) return false;

        var bytes = CanonicalBytes(
            receipt.StoryAxisTag,
            receipt.NativityAxisTag,
            receipt.FormatAxisTag,
            receipt.ComposerId,
            receipt.FrameRelPath,
            receipt.FrameBytes,
            receipt.FrameHashBlake2bHex,
            receipt.WidthPx, receipt.HeightPx, receipt.Samples,
            receipt.RenderedAtUtc);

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

    public static bool VerifyWithFixture(RenderedFrameReceipt receipt)
        => Verify(receipt, FixtureE, FixtureN);

    /// <summary>
    /// Verify the receipt's frame-hash field matches the actual
    /// PNG bytes on disk. Use this in conjunction with
    /// <see cref="Verify"/> to prove the bytes were NOT swapped
    /// after signing.
    /// </summary>
    public static bool VerifyFrameBytes(RenderedFrameReceipt receipt, byte[] candidatePngBytes)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentNullException.ThrowIfNull(candidatePngBytes);
        var digest = Blake2bHash.Hash(candidatePngBytes, 32).Digest;
        var hex = ToLowerHex(digest);
        return string.Equals(hex, receipt.FrameHashBlake2bHex,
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
