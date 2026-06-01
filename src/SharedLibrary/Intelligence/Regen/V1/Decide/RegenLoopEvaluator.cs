// Bharat Cinema OS · E8.R4 — Regen loop evaluator.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Regen.V1.Chain;
using SharedLibrary.Intelligence.Regen.V1.Policy;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Regen.V1.Decide;

public static class RegenLoopEvaluator
{
    public const string Ns = "cinema.reflect.regen.decide";

    public static RegenDecisionReceipt Evaluate(
        RegenPolicy policy, RegenChain chain, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(chain);
        if (!RegenPolicySigner.Verify(policy, eExp, n)) throw new InvalidOperationException(Reason("policy-unsigned"));
        if (!RegenChainSigner.Verify(chain, eExp, n)) throw new InvalidOperationException(Reason("chain-unsigned"));

        var last = chain.Requests[^1];
        var scoreMet = last.ScoreMicro >= policy.ThresholdMicro;
        var exhausted = last.AttemptCount >= policy.MaxAttempts;
        bool allowed;
        string reason;
        if (scoreMet)
        {
            allowed = false;
            reason = RegenDecisionReceipt.ReasonDeniedScoreMet;
        }
        else if (exhausted)
        {
            allowed = false;
            reason = RegenDecisionReceipt.ReasonDeniedAttemptsExhausted;
        }
        else
        {
            allowed = true;
            reason = RegenDecisionReceipt.ReasonAllowed;
        }

        var draft = new RegenDecisionReceipt(
            Schema: RegenDecisionReceipt.SchemaTag,
            PolicyHashBlake2b: policy.PolicyHashBlake2b,
            ChainHashBlake2b: chain.ChainHashBlake2b,
            Allowed: allowed,
            ReasonCode: reason,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    private static byte[] CanonicalJson(RegenDecisionReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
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

    private static RegenDecisionReceipt Sign(RegenDecisionReceipt r, BigInteger d, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RegenDecisionReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
