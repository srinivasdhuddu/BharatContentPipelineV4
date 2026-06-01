// Bharat Cinema OS · Fusion F1 — CinemaFusionBundle signing helper.
//
// Pure-static + stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.fusion.bundle" echoed in every reason (charter #5).
// Determinism contract (charter #4): same bundle → byte-equal
// canonical JSON → identical Blake2b → identical RSA signature.
//
// This helper is the F1 surface only. It does NOT produce a bundle
// (that is F2..F5). It signs / verifies / hashes one.

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Fusion;

/// <summary>
/// Pure-static signing + hashing helper for
/// <see cref="CinemaFusionBundle"/> and
/// <see cref="CinemaFusionVerdict"/>.
/// </summary>
public static class CinemaFusionBundleOps
{
    /// <summary>Reason-trace namespace (charter rule #5).</summary>
    public const string Ns = "cinema.fusion.bundle";

    /// <summary>
    /// Compute a deterministic <see cref="KernelTraceId"/> from
    /// <c>(jobId, stageId, seed)</c>. Same triple → same id; one
    /// flipped byte → different id. The id is a 16-byte Blake2b
    /// hex string (32 hex chars) — short enough to embed into
    /// every Reason without blowing up logs, long enough to be
    /// collision-resistant for any one story.
    /// </summary>
    public static KernelTraceId NewTraceId(
        string jobId, string stageId, string seed)
    {
        var bytes = Encoding.UTF8.GetBytes(
            $"{jobId ?? string.Empty}|{stageId ?? string.Empty}|" +
            $"{seed ?? string.Empty}");
        var hash = Blake2bHash.Hash(bytes, 16);
        return new KernelTraceId(Convert.ToHexString(hash.Digest));
    }

    /// <summary>Canonical JSON bytes of a fusion bundle.</summary>
    public static byte[] CanonicalJson(CinemaFusionBundle bundle)
    {
        return JsonSerializer.SerializeToUtf8Bytes(
            bundle, CanonicalOptions());
    }

    /// <summary>Canonical JSON bytes of a fusion verdict.</summary>
    public static byte[] CanonicalJson(CinemaFusionVerdict verdict)
    {
        return JsonSerializer.SerializeToUtf8Bytes(
            verdict, CanonicalOptions());
    }

    /// <summary>Blake2b-256 hex of the bundle's canonical JSON.</summary>
    public static string Blake2bHex(CinemaFusionBundle bundle)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(bundle), 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>Blake2b-256 hex of the verdict's canonical JSON.</summary>
    public static string Blake2bHex(CinemaFusionVerdict verdict)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(verdict), 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>
    /// Textbook-RSA sign of the bundle's canonical hash. Fixture
    /// triple <c>(D=2753, E=17, N=3233)</c> is used in tests
    /// (charter rule #9).
    /// </summary>
    public static string SignHex(
        CinemaFusionBundle bundle, BigInteger d, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(bundle), 32);
        var msg = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Verify a signature produced by <see cref="SignHex"/> against
    /// the canonical hash of <paramref name="bundle"/>. Returns
    /// false on empty / malformed signatures.
    /// </summary>
    public static bool VerifyHex(
        CinemaFusionBundle bundle, string signatureHex,
        BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(bundle), 32);
        var expected = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        BigInteger sig;
        try
        {
            sig = BigInteger.Parse(
                "0" + signatureHex, NumberStyles.HexNumber,
                CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            return false;
        }
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    /// <summary>
    /// Seal a bundle into a signed <see cref="CinemaFusionVerdict"/>.
    /// The verdict binds the canonical hash + signature AT SEAL TIME
    /// so any later tampering with the bundle breaks
    /// <see cref="VerifyVerdict"/>.
    /// </summary>
    public static CinemaFusionVerdict Seal(
        CinemaFusionBundle bundle, BigInteger d, BigInteger n)
    {
        var hashHex = Blake2bHex(bundle);
        var sigHex = SignHex(bundle, d, n);
        return new CinemaFusionVerdict(
            Bundle: bundle,
            CanonicalHashHex: hashHex,
            SignatureHex: sigHex,
            Reason:
                $"{Ns}.seal.trace={bundle.TraceId.Value}." +
                $"frozen={bundle.PrivacyFrozen}.hash={hashHex}");
    }

    /// <summary>
    /// Verify a previously sealed verdict. Recomputes the canonical
    /// hash from the embedded bundle; if it no longer matches the
    /// recorded <see cref="CinemaFusionVerdict.CanonicalHashHex"/>
    /// or the signature does not verify, returns false.
    /// </summary>
    public static bool VerifyVerdict(
        CinemaFusionVerdict verdict, BigInteger eExp, BigInteger n)
    {
        if (verdict is null) return false;
        var hashNow = Blake2bHex(verdict.Bundle);
        if (!string.Equals(
            hashNow, verdict.CanonicalHashHex, StringComparison.Ordinal))
        {
            return false;
        }
        return VerifyHex(verdict.Bundle, verdict.SignatureHex, eExp, n);
    }

    private static JsonSerializerOptions CanonicalOptions() =>
        new()
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling =
                System.Text.Json.Serialization.JsonNumberHandling
                    .AllowNamedFloatingPointLiterals,
        };
}
