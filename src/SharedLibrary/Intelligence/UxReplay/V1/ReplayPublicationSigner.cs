// Bharat Cinema OS · E31 — Replay publication signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.UxReplay.V1;

public static class ReplayPublicationSigner
{
    public const string Ns = "cinema.ux.replay.publication";

    public static ReplayPublication Assemble(
        string publicUrl, string receiptHash, string originalHash,
        string reproducedHash, long publishedAtMicros)
    {
        if (string.IsNullOrWhiteSpace(publicUrl)) throw new InvalidOperationException(Reason("public-url-empty"));
        if (!publicUrl.StartsWith("https://", StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("public-url-not-https"));
        if (string.IsNullOrEmpty(receiptHash)) throw new InvalidOperationException(Reason("receipt-hash-empty"));
        if (string.IsNullOrEmpty(originalHash)) throw new InvalidOperationException(Reason("original-output-hash-empty"));
        if (string.IsNullOrEmpty(reproducedHash)) throw new InvalidOperationException(Reason("reproduced-output-hash-empty"));
        if (publishedAtMicros <= 0) throw new InvalidOperationException(Reason("published-at-non-positive"));

        var passes = string.Equals(originalHash, reproducedHash, StringComparison.OrdinalIgnoreCase);

        return new ReplayPublication(
            ReplayPublication.SchemaTag, publicUrl, receiptHash,
            originalHash, reproducedHash, passes, publishedAtMicros, "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(ReplayPublication r)
    {
        var stripped = r with { PublicationHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static ReplayPublication Sign(ReplayPublication r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            PublicationHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ReplayPublication r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.PublicationHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PublicationHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
