// Bharat Cinema OS · Tier 4.8 · OsEditor signer + applier.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.OsAsEditor.V1;

public static class OsEditorProposalSigner
{
    public const string Ns = "cinema.editor.proposal";

    public static OsEditorProposal Propose(
        long beatIndex,
        OsEditorVerdict verdict,
        long tightenDeltaMs,
        long currentDurationMs,
        long declaredFloorMs,
        IReadOnlyList<string> reasonTrace,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ValidateInputs(beatIndex, verdict, tightenDeltaMs, currentDurationMs, declaredFloorMs, reasonTrace);

        var cid   = ComputeContentId(beatIndex, verdict, tightenDeltaMs, currentDurationMs, reasonTrace);
        var draft = new OsEditorProposal(
            Schema:                 OsEditorProposal.SchemaTag,
            BeatIndex:              beatIndex,
            Verdict:                verdict,
            VerdictOrdinal:         (int)verdict,
            TightenDeltaMs:         tightenDeltaMs,
            DeclaredFloorMs:        declaredFloorMs,
            CurrentDurationMs:      currentDurationMs,
            ReasonTrace:            reasonTrace,
            OperatorApproved:       false, // proposals start un-approved
            OperatorSignatureHex:   "",
            ContentIdBlake2bHex:    cid,
            ProposalHashBlake2bHex: "",
            SignatureHex:           "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ProposalHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(OsEditorProposal p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != OsEditorProposal.SchemaTag) return false;
        if ((int)p.Verdict != p.VerdictOrdinal) return false;
        try { ValidateInputs(p.BeatIndex, p.Verdict, p.TightenDeltaMs, p.CurrentDurationMs, p.DeclaredFloorMs, p.ReasonTrace); }
        catch { return false; }
        var expectedCid = ComputeContentId(p.BeatIndex, p.Verdict, p.TightenDeltaMs, p.CurrentDurationMs, p.ReasonTrace);
        if (!string.Equals(expectedCid, p.ContentIdBlake2bHex, StringComparison.Ordinal)) return false;

        var draft = p with { ProposalHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.ProposalHashBlake2bHex, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static void ValidateInputs(
        long beat, OsEditorVerdict verdict, long deltaMs, long currentMs, long floorMs,
        IReadOnlyList<string> reasonTrace)
    {
        if (beat < 0)
            throw new InvalidOperationException(Reason($"beat-negative|{beat}"));
        if (!Enum.IsDefined(typeof(OsEditorVerdict), verdict))
            throw new InvalidOperationException(Reason($"verdict-undef|{verdict}"));
        if (currentMs < 0 || floorMs < 0)
            throw new InvalidOperationException(Reason("duration-negative"));
        if (currentMs < floorMs)
            throw new InvalidOperationException(Reason($"current-below-floor|{currentMs}|{floorMs}"));

        if (reasonTrace is null || reasonTrace.Count < OsEditorProposal.MinReasonTraceCount)
            throw new InvalidOperationException(Reason("reason-trace-too-few"));
        foreach (var r in reasonTrace)
            if (string.IsNullOrWhiteSpace(r))
                throw new InvalidOperationException(Reason("reason-entry-blank"));

        switch (verdict)
        {
            case OsEditorVerdict.Tighten:
                // SACRED D-2 RULE: tighten reduces; delta MUST be > 0
                // AND must not drive duration below DeclaredFloorMs.
                if (deltaMs <= 0)
                    throw new InvalidOperationException(Reason($"tighten-delta-not-positive|{deltaMs}"));
                if (currentMs - deltaMs < floorMs)
                    throw new InvalidOperationException(Reason($"tighten-breaches-floor|{currentMs}-{deltaMs}<{floorMs}"));
                break;
            case OsEditorVerdict.Extend:
                if (deltaMs <= 0)
                    throw new InvalidOperationException(Reason($"extend-delta-not-positive|{deltaMs}"));
                break;
            case OsEditorVerdict.Keep:
            case OsEditorVerdict.Reinvent:
            case OsEditorVerdict.FlagForBrother:
                if (deltaMs != 0)
                    throw new InvalidOperationException(Reason($"non-time-verdict-with-delta|{verdict}|{deltaMs}"));
                break;
        }
    }

    private static string ComputeContentId(
        long beat, OsEditorVerdict v, long delta, long current, IReadOnlyList<string> reason)
    {
        var sb = new StringBuilder();
        sb.Append(beat).Append('|').Append((int)v).Append('|')
          .Append(delta).Append('|').Append(current).Append('|');
        foreach (var r in reason) sb.Append(r).Append(';');
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    private static byte[] CanonicalJson(OsEditorProposal p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     p.Schema);
            w.WriteNumber("beat",       p.BeatIndex);
            w.WriteNumber("verdict",    p.VerdictOrdinal);
            w.WriteNumber("delta_ms",   p.TightenDeltaMs);
            w.WriteNumber("current_ms", p.CurrentDurationMs);
            w.WriteNumber("floor_ms",   p.DeclaredFloorMs);
            w.WriteBoolean("approved",  p.OperatorApproved);
            w.WriteString("op_sig",     p.OperatorSignatureHex);
            w.WriteString("content_id", p.ContentIdBlake2bHex);
            w.WriteStartArray("trace");
            foreach (var r in p.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class OsEditorApplier
{
    public const string Ns = "cinema.editor.applier";

    /// <summary>
    /// Apply an operator-signed acknowledgement to a proposal, returning
    /// a re-signed proposal with OperatorApproved=true. Requires:
    ///   1. proposal must independently verify with the OS's signer.
    ///   2. operator must sign Blake2b(proposal.ContentId|"approve") via
    ///      their own (D_op, N_op) — supplied here for the lock gate.
    ///      Cross-key tampering ⇒ apply refused.
    /// Never auto-applies: caller MUST hand in a real operator
    /// signature; missing/blank refused.
    /// </summary>
    public static OsEditorProposal? Apply(
        OsEditorProposal proposal,
        string operatorSignatureHex,
        BigInteger osE, BigInteger osN,
        BigInteger operatorE, BigInteger operatorN,
        BigInteger osD)
    {
        if (proposal is null) return null;
        if (string.IsNullOrWhiteSpace(operatorSignatureHex)) return null;
        if (!OsEditorProposalSigner.Verify(proposal, osE, osN)) return null;
        if (!BigInteger.TryParse(operatorSignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var opSig)) return null;

        // Operator must have signed Blake2b(proposal.ContentId|"approve").
        var msgBytes = Encoding.UTF8.GetBytes(proposal.ContentIdBlake2bHex + "|approve");
        var hash     = Blake2bHash.Hash(msgBytes, 32);
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % operatorN;
        var verified = BigInteger.ModPow(opSig, operatorE, operatorN);
        if (expected != verified) return null;

        // Re-mint the proposal with OperatorApproved=true + operator sig
        // embedded, re-signed under OS's private key (so the *applied*
        // form is also a verifiable artifact).
        var draft = proposal with
        {
            OperatorApproved       = true,
            OperatorSignatureHex   = operatorSignatureHex,
            ProposalHashBlake2bHex = "",
            SignatureHex           = "",
        };
        var bytes = CanonicalJsonForReseal(draft);
        var rehash = Blake2bHash.Hash(bytes, 32);
        var msgInt = new BigInteger(rehash.Digest, isUnsigned: true, isBigEndian: true) % osN;
        var sig    = RsaModularSign.Sign(msgInt, osD, osN);
        return draft with
        {
            ProposalHashBlake2bHex = Convert.ToHexString(rehash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool VerifyApplied(OsEditorProposal p, BigInteger osE, BigInteger osN, BigInteger operatorE, BigInteger operatorN)
    {
        if (p is null || !p.OperatorApproved) return false;
        if (string.IsNullOrEmpty(p.OperatorSignatureHex)) return false;

        // Verify the resealed signature.
        var draft = p with { ProposalHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJsonForReseal(draft);
        var rehash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(rehash.Digest), p.ProposalHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msgInt = new BigInteger(rehash.Digest, isUnsigned: true, isBigEndian: true) % osN;
        if (BigInteger.ModPow(sig, osE, osN) != msgInt) return false;

        // Verify operator sig over ContentId|approve.
        if (!BigInteger.TryParse(p.OperatorSignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var opSig)) return false;
        var opMsgBytes = Encoding.UTF8.GetBytes(p.ContentIdBlake2bHex + "|approve");
        var opHash = Blake2bHash.Hash(opMsgBytes, 32);
        var expected = new BigInteger(opHash.Digest, isUnsigned: true, isBigEndian: true) % operatorN;
        return BigInteger.ModPow(opSig, operatorE, operatorN) == expected;
    }

    /// <summary>Helper: operator signs the approval message with their private key.</summary>
    public static string SignApproval(string contentIdHex, BigInteger operatorD, BigInteger operatorN)
    {
        var msgBytes = Encoding.UTF8.GetBytes(contentIdHex + "|approve");
        var hash     = Blake2bHash.Hash(msgBytes, 32);
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % operatorN;
        var sig      = RsaModularSign.Sign(msg, operatorD, operatorN);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    private static byte[] CanonicalJsonForReseal(OsEditorProposal p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     p.Schema);
            w.WriteNumber("beat",       p.BeatIndex);
            w.WriteNumber("verdict",    p.VerdictOrdinal);
            w.WriteNumber("delta_ms",   p.TightenDeltaMs);
            w.WriteNumber("current_ms", p.CurrentDurationMs);
            w.WriteNumber("floor_ms",   p.DeclaredFloorMs);
            w.WriteBoolean("approved",  p.OperatorApproved);
            w.WriteString("op_sig",     p.OperatorSignatureHex);
            w.WriteString("content_id", p.ContentIdBlake2bHex);
            w.WriteStartArray("trace");
            foreach (var r in p.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
