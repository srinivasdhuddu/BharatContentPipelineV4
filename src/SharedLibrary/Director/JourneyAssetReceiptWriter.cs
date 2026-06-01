// BCOS-D11 — JourneyAssetReceiptWriter (I-9).
// Pure-static canonicalize + Blake2b-256 + RSA fixture sign, mirroring
// RecipeSigner and CharacterBakeLocker. No IO, no clock.

using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Director;

/// <summary>Request to bind an asset to a JourneyRun and emit a signed receipt.</summary>
public sealed record AssetReceiptRequest(
    string AssetId,
    string AssetKind,
    string AssetPathHint,
    string AssetSha256Hex,
    string JourneyRunHash,
    string ShotId,
    DateTimeOffset WrittenAtUtc);

/// <summary>Pure-static writer: canonicalize → Blake2b-256 → RSA sign.</summary>
public static class JourneyAssetReceiptWriter
{
    private const string Ns = "VL.cog.dir.asset.receipt";

    public static readonly BigInteger FixtureD = new(2753);
    public static readonly BigInteger FixtureE = new(17);
    public static readonly BigInteger FixtureN = new(3233);

    /// <summary>Canonical bytes: strict pipe-delimited, InvariantCulture.
    /// Schema:
    ///   v1|{AssetId}|{AssetKind}|{AssetPathHint}|{AssetSha256Hex}
    ///   |{JourneyRunHash}|{ShotId}|{WrittenAtUtc:O}
    /// </summary>
    public static byte[] CanonicalBytes(
        string assetId, string assetKind, string assetPathHint,
        string assetSha256Hex, string journeyRunHash,
        string shotId, DateTimeOffset writtenAtUtc)
    {
        var text = string.Create(CultureInfo.InvariantCulture,
            $"v1|{assetId}|{assetKind}|{assetPathHint}|{assetSha256Hex}|{journeyRunHash}|{shotId}|{writtenAtUtc.UtcDateTime:O}");
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>Write + sign with the supplied (d, n). Pure; deterministic.</summary>
    public static AssetReceiptVerdict Write(AssetReceiptRequest req, BigInteger d, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (string.IsNullOrEmpty(req.AssetId))
            return new AssetReceiptVerdict(false, null, $"{Ns}|refuse:missing-asset-id");
        if (string.IsNullOrEmpty(req.AssetKind))
            return new AssetReceiptVerdict(false, null, $"{Ns}|refuse:missing-asset-kind");
        if (string.IsNullOrEmpty(req.AssetSha256Hex))
            return new AssetReceiptVerdict(false, null, $"{Ns}|refuse:missing-sha256:{req.AssetId}");
        if (string.IsNullOrEmpty(req.JourneyRunHash))
            return new AssetReceiptVerdict(false, null, $"{Ns}|refuse:missing-journey-hash:{req.AssetId}");

        var bytes  = CanonicalBytes(req.AssetId, req.AssetKind, req.AssetPathHint ?? "",
            req.AssetSha256Hex, req.JourneyRunHash, req.ShotId ?? "", req.WrittenAtUtc);
        var digest = Blake2bHash.Hash(bytes, 32);

        var sb = new StringBuilder(64);
        foreach (var b in digest.Digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        var hashHex = sb.ToString();

        var msg = new BigInteger(digest.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        var sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        var receipt = new AssetReceipt(
            AssetId:        req.AssetId,
            AssetKind:      req.AssetKind,
            AssetPathHint:  req.AssetPathHint ?? "",
            AssetSha256Hex: req.AssetSha256Hex,
            JourneyRunHash: req.JourneyRunHash,
            ShotId:         req.ShotId ?? "",
            WrittenAtUtc:   req.WrittenAtUtc,
            ContentHashHex: hashHex,
            SignatureHex:   sigHex);
        return new AssetReceiptVerdict(true, receipt, $"{Ns}|ok:{req.AssetId}:{req.AssetKind}");
    }

    /// <summary>Sign with the charter fixture triple (D=2753, E=17, N=3233).</summary>
    public static AssetReceiptVerdict WriteWithFixture(AssetReceiptRequest req)
        => Write(req, FixtureD, FixtureN);

    /// <summary>Verify recovers the canonical digest residue under (e, n).</summary>
    public static bool Verify(AssetReceipt receipt, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.ContentHashHex)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;

        var bytes  = CanonicalBytes(receipt.AssetId, receipt.AssetKind, receipt.AssetPathHint,
            receipt.AssetSha256Hex, receipt.JourneyRunHash, receipt.ShotId, receipt.WrittenAtUtc);
        var digest = Blake2bHash.Hash(bytes, 32);

        var sb = new StringBuilder(64);
        foreach (var b in digest.Digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        if (!string.Equals(sb.ToString(), receipt.ContentHashHex, StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(digest.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse("0" + receipt.SignatureHex,
            NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, e, n);
        return recovered == expectedMsg;
    }

    public static bool VerifyWithFixture(AssetReceipt receipt)
        => Verify(receipt, FixtureE, FixtureN);
}
