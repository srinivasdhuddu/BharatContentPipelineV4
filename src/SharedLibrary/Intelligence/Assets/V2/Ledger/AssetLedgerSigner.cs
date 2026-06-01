// Bharat Cinema OS · E6.A3 — Asset ledger signer.
//
// Mirrors SharedLibrary.Intelligence.Lab.SelfCert.SelfCertReceiptSigner
// so the asset ledger and self-cert receipts share the SAME signing
// primitive (Blake2b-256 → textbook RSA over the digest). One verifier
// code path across the product (charter §9).

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Assets.V2.Ledger;

public static class AssetLedgerSigner
{
    public const string Ns = "cinema.assets.real.ledger.sign";

    /// <summary>
    /// Canonical JSON bytes of an entry with ContentHashBlake2b +
    /// SignatureHex stripped to empty. Deterministic across runs.
    /// </summary>
    public static byte[] CanonicalJson(AssetLedgerEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var stripped = entry with { ContentHashBlake2b = "", SignatureHex = "" };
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
    /// Sign an entry: Blake2b-256 over CanonicalJson, then textbook
    /// RSA over the digest. Returns a new entry with hash + sig populated.
    /// </summary>
    public static AssetLedgerEntry Sign(AssetLedgerEntry entry, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(entry);
        byte[] bytes = CanonicalJson(entry);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return entry with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    /// <summary>
    /// Verify a signed entry. Returns false on any mismatch.
    /// </summary>
    public static bool Verify(AssetLedgerEntry entry, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (string.IsNullOrEmpty(entry.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(entry.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(entry);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, entry.ContentHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + entry.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
