// Bharat Cinema OS · E9.T3 — Twin predictor.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.TwinReal.V1.Input;
using SharedLibrary.Intelligence.TwinReal.V1.Weights;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.TwinReal.V1.Predictor;

public static class TwinPredictor
{
    public const string Ns = "cinema.twin.real.predictor";
    public const long Scale = 1_000_000L;

    public static TwinPrediction Predict(TwinWeights weights, TwinInput input, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentNullException.ThrowIfNull(input);
        if (!TwinWeightsSigner.Verify(weights, eExp, n)) throw new InvalidOperationException(Reason("weights-unsigned"));
        if (!TwinInputSigner.Verify(input, eExp, n)) throw new InvalidOperationException(Reason("input-unsigned"));
        if (weights.Weights.Length != input.Features.Length) throw new InvalidOperationException(Reason("length-mismatch"));

        long sum = 0;
        for (var i = 0; i < weights.Weights.Length; i++)
        {
            sum += weights.Weights[i] * input.Features[i];
        }
        var scoreMicro = sum / Scale;

        var draft = new TwinPrediction(
            Schema: TwinPrediction.SchemaTag,
            WeightsHashBlake2b: weights.WeightsHashBlake2b,
            InputHashBlake2b: input.InputHashBlake2b,
            ScoreMicro: scoreMicro,
            PredictionHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    private static byte[] CanonicalJson(TwinPrediction p)
    {
        var stripped = p with { PredictionHashBlake2b = "", SignatureHex = "" };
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

    private static TwinPrediction Sign(TwinPrediction p, BigInteger d, BigInteger n)
    {
        var bytes = CanonicalJson(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return p with
        {
            PredictionHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TwinPrediction p, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (string.IsNullOrEmpty(p.PredictionHashBlake2b)) return false;
        if (string.IsNullOrEmpty(p.SignatureHex)) return false;
        var bytes = CanonicalJson(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PredictionHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
