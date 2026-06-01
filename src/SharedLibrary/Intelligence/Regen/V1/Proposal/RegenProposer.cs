// Bharat Cinema OS · E8.R5 — Regen proposer (CIL #1+#3).

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Regen.V1.Chain;
using SharedLibrary.Intelligence.Regen.V1.Decide;
using SharedLibrary.Intelligence.Regen.V1.Policy;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Regen.V1.Proposal;

public static class RegenProposer
{
    public const string Ns = "cinema.reflect.regen.proposal";

    public static RegenProposal Propose(
        RegenPolicy policy, RegenChain chain, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(chain);
        if (!RegenPolicySigner.Verify(policy, eExp, n)) throw new InvalidOperationException(Reason("policy-unsigned"));
        if (!RegenChainSigner.Verify(chain, eExp, n)) throw new InvalidOperationException(Reason("chain-unsigned"));
        var receipt = RegenLoopEvaluator.Evaluate(policy, chain, d, eExp, n);
        var attempts = chain.Requests[^1].AttemptCount;
        var allowedStr = receipt.Allowed ? "true" : "false";
        var counterfactual = $"{Ns}|allowed:{allowedStr}|reason:{receipt.ReasonCode}|attempts:{attempts}";

        var draft = new RegenProposal(
            Schema: RegenProposal.SchemaTag,
            ReceiptHashBlake2b: receipt.ReceiptHashBlake2b,
            Allowed: receipt.Allowed,
            ReasonCode: receipt.ReasonCode,
            AttemptCount: attempts,
            CounterfactualReason: counterfactual,
            NeverGatesDeterminism: true,
            ProposalHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    private static byte[] CanonicalJson(RegenProposal p)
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

    private static RegenProposal Sign(RegenProposal p, BigInteger d, BigInteger n)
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

    public static bool Verify(RegenProposal p, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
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
