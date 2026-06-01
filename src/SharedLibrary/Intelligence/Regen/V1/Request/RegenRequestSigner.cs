// Bharat Cinema OS · E8.R1 — Regen request signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Regen.V1.Request;

public static class RegenRequestSigner
{
    public const string Ns = "cinema.reflect.regen.request";

    public static RegenRequest Assemble(
        string requestId,
        string axis,
        string previousReceiptHash,
        int attemptCount,
        long scoreMicro,
        long thresholdMicro)
    {
        if (string.IsNullOrWhiteSpace(requestId)) throw new InvalidOperationException(Reason("request-id-empty"));
        if (string.IsNullOrWhiteSpace(axis)) throw new InvalidOperationException(Reason("axis-empty"));
        if (string.IsNullOrWhiteSpace(previousReceiptHash)) throw new InvalidOperationException(Reason("previous-hash-empty"));
        if (attemptCount < 0) throw new InvalidOperationException(Reason("attempt-negative"));
        if (attemptCount > RegenRequest.MaxAttempts) throw new InvalidOperationException(Reason("attempt-over-max"));
        if (scoreMicro < 0) throw new InvalidOperationException(Reason("score-negative"));
        if (thresholdMicro < 0) throw new InvalidOperationException(Reason("threshold-negative"));
        return new RegenRequest(
            Schema: RegenRequest.SchemaTag,
            RequestId: requestId,
            Axis: axis,
            PreviousReceiptHashBlake2b: previousReceiptHash,
            AttemptCount: attemptCount,
            ScoreMicro: scoreMicro,
            ThresholdMicro: thresholdMicro,
            RequestHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(RegenRequest r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var stripped = r with { RequestHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static RegenRequest Sign(RegenRequest r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RequestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RegenRequest r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.RequestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
