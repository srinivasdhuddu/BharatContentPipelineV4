// Bharat Cinema OS · E15.T3 — Reward model evaluator.
//
// Linear weighted reward over reflective scores. Behind determinism,
// proposal-only at the gate. Counterfactual = top + bottom axis
// contributors, deterministic ordering by axis tag on ties.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Taste.V1.Input;
using SharedLibrary.Intelligence.Taste.V1.Weights;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Taste.V1.Evaluator;

public static class TasteEvaluator
{
    public const string Ns = "cinema.taste.evaluator";

    public static TasteEvaluation Evaluate(
        TasteWeightVector weights,
        TasteScoreInput input,
        BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentNullException.ThrowIfNull(input);
        if (!TasteWeightVectorSigner.Verify(weights, e, n))
            throw new InvalidOperationException(Reason("weights-unsigned"));
        if (!TasteScoreInputSigner.Verify(input, e, n))
            throw new InvalidOperationException(Reason("input-unsigned"));

        var wAxes = weights.Weights.Select(w => w.AxisTag).OrderBy(a => a, StringComparer.Ordinal).ToArray();
        var iAxes = input.AxisScores.Select(s => s.AxisTag).OrderBy(a => a, StringComparer.Ordinal).ToArray();
        if (!wAxes.SequenceEqual(iAxes, StringComparer.Ordinal))
            throw new InvalidOperationException(Reason("axis-coverage-mismatch"));

        var scoreMap = input.AxisScores.ToDictionary(s => s.AxisTag, s => s.ScoreMicro, StringComparer.Ordinal);
        long reward = 0L;
        string topAxis = "";
        long topContrib = long.MinValue;
        string botAxis = "";
        long botContrib = long.MaxValue;
        foreach (var w in weights.Weights.OrderBy(x => x.AxisTag, StringComparer.Ordinal))
        {
            long contrib = (w.WeightMicro * scoreMap[w.AxisTag]) / 1_000_000L;
            reward += contrib;
            if (contrib > topContrib || (contrib == topContrib && string.CompareOrdinal(w.AxisTag, topAxis) < 0))
            { topContrib = contrib; topAxis = w.AxisTag; }
            if (contrib < botContrib || (contrib == botContrib && string.CompareOrdinal(w.AxisTag, botAxis) < 0))
            { botContrib = contrib; botAxis = w.AxisTag; }
        }

        var counterfactual = string.Create(CultureInfo.InvariantCulture,
            $"{Ns}|reward:{reward}|top:{topAxis}/{topContrib}|bot:{botAxis}/{botContrib}");

        var body = new TasteEvaluation(
            Schema: TasteEvaluation.SchemaTag,
            WeightsHashBlake2b: weights.WeightsHashBlake2b,
            InputHashBlake2b: input.InputHashBlake2b,
            RewardMicro: reward,
            CounterfactualReason: counterfactual,
            EvaluationHashBlake2b: "",
            SignatureHex: "");

        return Sign(body, d, e, n);
    }

    public static byte[] CanonicalJson(TasteEvaluation v)
    {
        ArgumentNullException.ThrowIfNull(v);
        var stripped = v with { EvaluationHashBlake2b = "", SignatureHex = "" };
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

    public static TasteEvaluation Sign(TasteEvaluation v, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(v);
        var bytes = CanonicalJson(v);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return v with
        {
            EvaluationHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TasteEvaluation v, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(v);
        if (string.IsNullOrEmpty(v.EvaluationHashBlake2b)) return false;
        if (string.IsNullOrEmpty(v.SignatureHex)) return false;
        var bytes = CanonicalJson(v);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), v.EvaluationHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + v.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
