// Bharat Cinema OS Â· E1.T1 â€” Tier A frame request signer.
//
// Mirrors MotifIdentitySigner / AssetLedgerSigner / SelfCertReceiptSigner.
// One signing primitive (Blake2b-256 â†’ textbook RSA on digest) across
// the product (charter Â§9).

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Frame;

public static class TierAFrameRequestSigner
{
    public const string Ns = "cinema.tier.a.real.frame.request.sign";

    public static byte[] CanonicalJson(TierAFrameRequest req)
    {
        ArgumentNullException.ThrowIfNull(req);
        var stripped = req with { RequestHashBlake2b = "", SignatureHex = "" };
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

    public static TierAFrameRequest Sign(TierAFrameRequest req, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(req);
        byte[] bytes = CanonicalJson(req);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return req with { RequestHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(TierAFrameRequest req, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(req);
        if (string.IsNullOrEmpty(req.RequestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(req.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(req);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, req.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + req.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
