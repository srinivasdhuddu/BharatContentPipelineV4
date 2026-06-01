// Bharat Cinema OS · E30 — Why-Engine signer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.UxWhy.V1;

public static class WhyExplanationSigner
{
    public const string Ns = "cinema.ux.why.answer";

    public static WhyExplanation Assemble(
        string frameReceiptHash, long frameAtMicros,
        string canonCitationHash, ImmutableArray<string> reasonTraceNamespaces,
        string plainLanguageAnswer)
    {
        if (string.IsNullOrEmpty(frameReceiptHash)) throw new InvalidOperationException(Reason("frame-receipt-hash-empty"));
        if (frameAtMicros <= 0) throw new InvalidOperationException(Reason("frame-at-non-positive"));
        if (string.IsNullOrEmpty(canonCitationHash)) throw new InvalidOperationException(Reason("canon-citation-hash-empty"));
        if (reasonTraceNamespaces.IsDefault) throw new InvalidOperationException(Reason("reason-trace-namespaces-default"));
        if (reasonTraceNamespaces.IsEmpty) throw new InvalidOperationException(Reason("reason-trace-namespaces-empty"));
        foreach (var rt in reasonTraceNamespaces)
            if (string.IsNullOrWhiteSpace(rt)) throw new InvalidOperationException(Reason("reason-trace-namespace-blank"));
        if (string.IsNullOrWhiteSpace(plainLanguageAnswer))
            throw new InvalidOperationException(Reason("plain-language-answer-empty"));

        var sb = new StringBuilder();
        sb.Append("cinema.ux.why.merkle:").Append(reasonTraceNamespaces.Length).Append('|');
        for (int i = 0; i < reasonTraceNamespaces.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(reasonTraceNamespaces[i]);
        }
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new WhyExplanation(
            WhyExplanation.SchemaTag,
            frameReceiptHash, frameAtMicros, canonCitationHash,
            reasonTraceNamespaces,
            Convert.ToHexString(merkle.Digest),
            plainLanguageAnswer, "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(WhyExplanation r)
    {
        var stripped = r with { AnswerHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static WhyExplanation Sign(WhyExplanation r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            AnswerHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WhyExplanation r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.AnswerHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AnswerHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
