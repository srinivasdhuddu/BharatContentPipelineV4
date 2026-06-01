// Bharat Cinema OS · E20.G5 — Canon gate proposer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.CanonGate.V1.Evaluate;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.CanonGate.V1.Proposal;

public static class CanonGateProposer
{
    public const string Ns = "cinema.gate.canon.proposal";

    public static CanonGateProposal Propose(CanonGateReceipt receipt, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (!CanonGateEvaluator.Verify(receipt, eExp, n))
            throw new InvalidOperationException(Reason("receipt-unsigned"));

        var violationsCount = string.IsNullOrEmpty(receipt.ViolationsConcatenated)
            ? 0
            : receipt.ViolationsConcatenated.Split('|', StringSplitOptions.RemoveEmptyEntries).Length;
        var hardFail = !receipt.Passed;
        var counterfactual = string.Format(
            CultureInfo.InvariantCulture,
            "{0}|passed:{1}|violations:{2}|hard-fail:{3}",
            Ns,
            receipt.Passed ? "true" : "false",
            violationsCount,
            hardFail ? "true" : "false");

        var proposal = new CanonGateProposal(
            Schema: CanonGateProposal.SchemaTag,
            ReceiptHashBlake2b: receipt.ReceiptHashBlake2b,
            Passed: receipt.Passed,
            ViolationsConcatenated: receipt.ViolationsConcatenated,
            CounterfactualReason: counterfactual,
            NeverGatesDeterminism: true,
            ProposalHashBlake2b: "",
            SignatureHex: "");

        return Sign(proposal, d, eExp, n);
    }

    public static byte[] CanonicalJson(CanonGateProposal p)
    {
        ArgumentNullException.ThrowIfNull(p);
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

    public static CanonGateProposal Sign(CanonGateProposal p, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(CanonGateProposal p, BigInteger eExp, BigInteger n)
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
