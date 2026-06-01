// Bharat Cinema OS · E7.M1 — Motif identity signer.
//
// Mirrors AssetLedgerSigner / SelfCertReceiptSigner so motif provenance
// shares the SAME signing primitive (Blake2b-256 → textbook RSA over
// the digest). One verifier code path across the product (charter §9).

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Music.V1.Motif;

public static class MotifIdentitySigner
{
    public const string Ns = "cinema.music.real.motif.sign";

    /// <summary>
    /// Canonical JSON bytes of a motif identity with MotifHashBlake2b
    /// and SignatureHex stripped to empty. Deterministic across runs.
    /// </summary>
    public static byte[] CanonicalJson(MotifIdentity motif)
    {
        ArgumentNullException.ThrowIfNull(motif);
        var stripped = motif with { MotifHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    /// <summary>
    /// Sign a motif identity. Returns a new record with
    /// MotifHashBlake2b + SignatureHex populated.
    /// </summary>
    public static MotifIdentity Sign(MotifIdentity motif, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(motif);
        byte[] bytes = CanonicalJson(motif);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return motif with { MotifHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    /// <summary>
    /// Verify a signed motif identity. Returns false on any mismatch.
    /// </summary>
    public static bool Verify(MotifIdentity motif, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(motif);
        if (string.IsNullOrEmpty(motif.MotifHashBlake2b)) return false;
        if (string.IsNullOrEmpty(motif.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(motif);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, motif.MotifHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + motif.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
