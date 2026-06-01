// Bharat Cinema OS · E9.T5 — Twin proposal assembler.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.TwinReal.V1.Input;
using SharedLibrary.Intelligence.TwinReal.V1.Predictor;
using SharedLibrary.Intelligence.TwinReal.V1.Weights;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.TwinReal.V1.Proposal;

public static class TwinProposalAssembler
{
    public const string Ns = "cinema.twin.real.proposal";

    public static TwinProposal Assemble(
        TwinPrediction prediction,
        TwinWeights weights,
        TwinInput input,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(prediction);
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentNullException.ThrowIfNull(input);
        if (!TwinPredictor.Verify(prediction, eExp, n)) throw new InvalidOperationException(Reason("prediction-unsigned"));
        if (weights.Weights.IsDefault || input.Features.IsDefault || weights.Weights.Length != input.Features.Length)
            throw new InvalidOperationException(Reason("weights-input-length-mismatch"));

        var topIdx = 0;
        var botIdx = 0;
        var topContrib = long.MinValue;
        var botContrib = long.MaxValue;
        for (var i = 0; i < weights.Weights.Length; i++)
        {
            var c = weights.Weights[i] * input.Features[i];
            if (c > topContrib) { topContrib = c; topIdx = i; }
            if (c < botContrib) { botContrib = c; botIdx = i; }
        }

        var counterfactual = string.Format(
            CultureInfo.InvariantCulture,
            "{0}|score:{1}|axis-top:{2}/{3}|axis-bot:{4}/{5}",
            Ns,
            prediction.ScoreMicro,
            topIdx, topContrib,
            botIdx, botContrib);

        var draft = new TwinProposal(
            Schema: TwinProposal.SchemaTag,
            PredictionHashBlake2b: prediction.PredictionHashBlake2b,
            ScoreMicro: prediction.ScoreMicro,
            NeverGatesDeterminism: true,
            Counterfactual: counterfactual,
            ProposalHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    private static byte[] CanonicalJson(TwinProposal p)
    {
        var stripped = p with { ProposalHashBlake2b = "", SignatureHex = "" };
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

    private static TwinProposal Sign(TwinProposal p, BigInteger d, BigInteger n)
    {
        var bytes = CanonicalJson(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return p with
        {
            ProposalHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TwinProposal p, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (!p.NeverGatesDeterminism) return false;
        if (string.IsNullOrEmpty(p.ProposalHashBlake2b)) return false;
        if (string.IsNullOrEmpty(p.SignatureHex)) return false;
        var bytes = CanonicalJson(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.ProposalHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
