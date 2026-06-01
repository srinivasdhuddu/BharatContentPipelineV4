// Bharat Cinema OS · Phase A sub-step A.1 · Counterfactual signer.
//
// Same NES pattern as the other UPC signers.
// Ns "cinema.upc.counterfactual". Reason "{Ns}|{detail}".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Upc.V1.Dispatch;

public static class CounterfactualRenderReceiptSigner
{
    public const string Ns = "cinema.upc.counterfactual";

    public static CounterfactualRenderReceipt Assemble(
        string chosenPlanHashBlake2b,
        string counterfactualPlanHashBlake2b,
        string rankingRationale,
        int counterfactualScoreBp)
    {
        if (string.IsNullOrEmpty(chosenPlanHashBlake2b))
            throw new InvalidOperationException(Reason("chosen-plan-hash-empty"));
        if (string.IsNullOrEmpty(counterfactualPlanHashBlake2b))
            throw new InvalidOperationException(Reason("counterfactual-plan-hash-empty"));
        if (string.Equals(chosenPlanHashBlake2b, counterfactualPlanHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("counterfactual-equals-chosen"));
        if (string.IsNullOrWhiteSpace(rankingRationale))
            throw new InvalidOperationException(Reason("ranking-rationale-empty"));
        if (counterfactualScoreBp < 0 || counterfactualScoreBp > 10_000)
            throw new InvalidOperationException(Reason("score-out-of-range"));

        return new CounterfactualRenderReceipt(
            Schema: CounterfactualRenderReceipt.SchemaTag,
            ChosenPlanHashBlake2b: chosenPlanHashBlake2b,
            CounterfactualPlanHashBlake2b: counterfactualPlanHashBlake2b,
            RankingRationale: rankingRationale,
            CounterfactualScoreBp: counterfactualScoreBp.ToString(CultureInfo.InvariantCulture),
            CounterfactualHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(CounterfactualRenderReceipt r)
    {
        var stripped = r with { CounterfactualHashBlake2b = "", SignatureHex = "" };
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

    public static CounterfactualRenderReceipt Sign(CounterfactualRenderReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            CounterfactualHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CounterfactualRenderReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.CounterfactualHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.CounterfactualHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
