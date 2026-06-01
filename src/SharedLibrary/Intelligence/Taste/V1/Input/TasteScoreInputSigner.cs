// Bharat Cinema OS · E15.T2 — Taste score input signer.
//
// Reflective per-axis scores (∈ [0..1_000_000] micro). Bound to a
// receipt id so a single eval is reproducible from (weights, input).

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Taste.V1.Input;

public static class TasteScoreInputSigner
{
    public const string Ns = "cinema.taste.input";

    public const long ScoreMin = 0L;
    public const long ScoreMax = 1_000_000L;

    public static TasteScoreInput Assemble(string receiptId, ImmutableArray<AxisScore> scores)
    {
        ArgumentNullException.ThrowIfNull(receiptId);
        if (string.IsNullOrEmpty(receiptId)) throw new InvalidOperationException(Reason("receipt-id-empty"));
        if (scores.IsDefault) throw new InvalidOperationException(Reason("axis-scores-default"));
        if (scores.Length == 0) throw new InvalidOperationException(Reason("axis-scores-empty"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in scores)
        {
            if (string.IsNullOrEmpty(s.AxisTag))
                throw new InvalidOperationException(Reason("axis-tag-empty"));
            if (s.ScoreMicro < ScoreMin || s.ScoreMicro > ScoreMax)
                throw new InvalidOperationException(Reason("score-out-of-range"));
            if (!seen.Add(s.AxisTag))
                throw new InvalidOperationException(Reason("duplicate-axis"));
        }

        return new TasteScoreInput(
            Schema: TasteScoreInput.SchemaTag,
            ReceiptId: receiptId,
            AxisScores: scores,
            InputHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TasteScoreInput i)
    {
        ArgumentNullException.ThrowIfNull(i);
        var stripped = i with { InputHashBlake2b = "", SignatureHex = "" };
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

    public static TasteScoreInput Sign(TasteScoreInput i, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(i);
        var bytes = CanonicalJson(i);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return i with
        {
            InputHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TasteScoreInput i, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(i);
        if (string.IsNullOrEmpty(i.InputHashBlake2b)) return false;
        if (string.IsNullOrEmpty(i.SignatureHex)) return false;
        if (i.AxisScores.IsDefault) return false;
        var bytes = CanonicalJson(i);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), i.InputHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + i.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
