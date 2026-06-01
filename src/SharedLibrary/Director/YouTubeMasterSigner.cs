// BCOS-D11 — YouTubeMasterSigner (I-4).
// Final published-artifact bundle: title, description, ordered tags,
// mp4 sha-256, JourneyRunHash. Pure-static canonicalize + Blake2b-256 +
// RSA fixture sign. No IO, no clock. One master per FilmId.

using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Director;

/// <summary>Input to <see cref="YouTubeMasterSigner.Sign"/>.</summary>
public sealed record YouTubeMasterRequest(
    string Title,
    string Description,
    IReadOnlyList<string> Tags,
    string Mp4Sha256Hex,
    string JourneyRunHash,
    DateTimeOffset MasteredAtUtc);

/// <summary>Pure-static canonicalize + sign for the YouTube master bundle.</summary>
public static class YouTubeMasterSigner
{
    private const string Ns = "VL.cog.dir.youtube.master";

    public static readonly BigInteger FixtureD = new(2753);
    public static readonly BigInteger FixtureE = new(17);
    public static readonly BigInteger FixtureN = new(3233);

    /// <summary>Canonical bytes:
    ///   v1|{Title}|{Description}|tags=t1,t2,...|{Mp4Sha256Hex}
    ///   |{JourneyRunHash}|{MasteredAtUtc:O}
    /// Tags are joined in caller-supplied order with ','; per CIL we DO
    /// NOT silently re-sort — caller ordering is part of the signed body.
    /// </summary>
    public static byte[] CanonicalBytes(
        string title, string description,
        IReadOnlyList<string> tags,
        string mp4Sha256Hex, string journeyRunHash,
        DateTimeOffset masteredAtUtc)
    {
        var joined = string.Join(',', tags);
        var text = string.Create(CultureInfo.InvariantCulture,
            $"v1|{title}|{description}|tags={joined}|{mp4Sha256Hex}|{journeyRunHash}|{masteredAtUtc.UtcDateTime:O}");
        return Encoding.UTF8.GetBytes(text);
    }

    public static YouTubeMasterVerdict Sign(YouTubeMasterRequest req, BigInteger d, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (string.IsNullOrEmpty(req.Title))
            return new YouTubeMasterVerdict(false, null, $"{Ns}|refuse:missing-title");
        if (string.IsNullOrEmpty(req.Mp4Sha256Hex))
            return new YouTubeMasterVerdict(false, null, $"{Ns}|refuse:missing-mp4-sha256");
        if (string.IsNullOrEmpty(req.JourneyRunHash))
            return new YouTubeMasterVerdict(false, null, $"{Ns}|refuse:missing-journey-hash");
        if (req.Tags is null)
            return new YouTubeMasterVerdict(false, null, $"{Ns}|refuse:missing-tags");

        var bytes  = CanonicalBytes(req.Title, req.Description ?? "", req.Tags,
            req.Mp4Sha256Hex, req.JourneyRunHash, req.MasteredAtUtc);
        var digest = Blake2bHash.Hash(bytes, 32);

        var sb = new StringBuilder(64);
        foreach (var b in digest.Digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        var hashHex = sb.ToString();

        var msg = new BigInteger(digest.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        var sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        var master = new YouTubeMaster(
            Title:          req.Title,
            Description:    req.Description ?? "",
            Tags:           req.Tags,
            Mp4Sha256Hex:   req.Mp4Sha256Hex,
            JourneyRunHash: req.JourneyRunHash,
            MasteredAtUtc:  req.MasteredAtUtc,
            ContentHashHex: hashHex,
            SignatureHex:   sigHex);
        return new YouTubeMasterVerdict(true, master, $"{Ns}|ok:tags={req.Tags.Count}");
    }

    public static YouTubeMasterVerdict SignWithFixture(YouTubeMasterRequest req)
        => Sign(req, FixtureD, FixtureN);

    public static bool Verify(YouTubeMaster master, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(master);
        if (string.IsNullOrEmpty(master.ContentHashHex)) return false;
        if (string.IsNullOrEmpty(master.SignatureHex)) return false;

        var bytes  = CanonicalBytes(master.Title, master.Description, master.Tags,
            master.Mp4Sha256Hex, master.JourneyRunHash, master.MasteredAtUtc);
        var digest = Blake2bHash.Hash(bytes, 32);

        var sb = new StringBuilder(64);
        foreach (var b in digest.Digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        if (!string.Equals(sb.ToString(), master.ContentHashHex, StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(digest.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse("0" + master.SignatureHex,
            NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, e, n);
        return recovered == expectedMsg;
    }

    public static bool VerifyWithFixture(YouTubeMaster master)
        => Verify(master, FixtureE, FixtureN);
}
