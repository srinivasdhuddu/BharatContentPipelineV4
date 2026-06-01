// Bharat Cinema OS · E24 — Replay Theatre signers.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Replay.V1;

public static class ReplayRequestSigner
{
    public const string Ns = "cinema.replay.request";

    public static ReplayRequestReceipt Assemble(
        string jobId,
        string originalReceiptHashBlake2b,
        string originalOutputHashBlake2b,
        long requestedAtMicros)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrEmpty(originalReceiptHashBlake2b)) throw new InvalidOperationException(Reason("original-receipt-hash-empty"));
        if (string.IsNullOrEmpty(originalOutputHashBlake2b)) throw new InvalidOperationException(Reason("original-output-hash-empty"));
        if (requestedAtMicros <= 0) throw new InvalidOperationException(Reason("requested-at-non-positive"));

        return new ReplayRequestReceipt(
            ReplayRequestReceipt.SchemaTag,
            jobId,
            originalReceiptHashBlake2b,
            originalOutputHashBlake2b,
            requestedAtMicros,
            "",
            "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(ReplayRequestReceipt r)
    {
        var stripped = r with { RequestHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static ReplayRequestReceipt Sign(ReplayRequestReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RequestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ReplayRequestReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.RequestHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

public static class ReplayResultSigner
{
    public const string Ns = "cinema.replay.result";

    public static ReplayResultReceipt Assemble(
        ReplayRequestReceipt request,
        string reproducedOutputHashBlake2b)
    {
        if (request is null) throw new InvalidOperationException(Reason("request-null"));
        if (string.IsNullOrEmpty(request.RequestHashBlake2b) || string.IsNullOrEmpty(request.SignatureHex))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(reproducedOutputHashBlake2b))
            throw new InvalidOperationException(Reason("reproduced-output-hash-empty"));

        bool equal = string.Equals(request.OriginalOutputHashBlake2b, reproducedOutputHashBlake2b, StringComparison.OrdinalIgnoreCase);

        return new ReplayResultReceipt(
            ReplayResultReceipt.SchemaTag,
            request.JobId,
            request.RequestHashBlake2b,
            request.OriginalOutputHashBlake2b,
            reproducedOutputHashBlake2b,
            equal,
            equal ? ReplayVerdict.Pass : ReplayVerdict.Fail,
            "",
            "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(ReplayResultReceipt r)
    {
        var stripped = r with { ResultHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static ReplayResultReceipt Sign(ReplayResultReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ResultHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ReplayResultReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.ResultHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ResultHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
