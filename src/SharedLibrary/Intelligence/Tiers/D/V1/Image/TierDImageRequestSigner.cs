// Bharat Cinema OS · E4.D1 — Tier-D image request signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.D.V1.Image;

public static class TierDImageRequestSigner
{
    public const string Ns = "cinema.tier.d.real.image.request.sign";

    public static byte[] CanonicalJson(TierDImageRequest req)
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

    public static TierDImageRequest Sign(TierDImageRequest req, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(req);
        var bytes = CanonicalJson(req);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);
        return req with { RequestHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(TierDImageRequest req, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(req);
        if (string.IsNullOrEmpty(req.RequestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(req.SignatureHex)) return false;
        var bytes = CanonicalJson(req);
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
