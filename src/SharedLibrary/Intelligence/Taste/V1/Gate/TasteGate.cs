// Bharat Cinema OS · E15.T5 — Proposal-only taste gate.
//
// CIL #1: behind determinism, proposal-only. Never mutates state.
// Emits a signed proposal bound to a signed evaluation. The
// `NeverGatesDeterminism` flag is always true — proposals can
// inform downstream choice but cannot replace the deterministic
// pipeline.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Taste.V1.Evaluator;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Taste.V1.Gate;

public static class TasteGate
{
    public const string Ns = "cinema.taste.gate";

    public static TasteProposal Propose(
        TasteEvaluation eval,
        string proposalKind,
        BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(eval);
        ArgumentNullException.ThrowIfNull(proposalKind);
        if (string.IsNullOrEmpty(proposalKind))
            throw new InvalidOperationException(Reason("proposal-kind-empty"));
        if (!TasteEvaluator.Verify(eval, e, n))
            throw new InvalidOperationException(Reason("evaluation-unsigned"));

        var body = new TasteProposal(
            Schema: TasteProposal.SchemaTag,
            EvaluationHashBlake2b: eval.EvaluationHashBlake2b,
            ProposalKind: proposalKind,
            RewardMicro: eval.RewardMicro,
            NeverGatesDeterminism: true,
            ProposalHashBlake2b: "",
            SignatureHex: "");
        return Sign(body, d, e, n);
    }

    public static byte[] CanonicalJson(TasteProposal p)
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

    public static TasteProposal Sign(TasteProposal p, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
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

    public static bool Verify(TasteProposal p, BigInteger eExp, BigInteger n)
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
