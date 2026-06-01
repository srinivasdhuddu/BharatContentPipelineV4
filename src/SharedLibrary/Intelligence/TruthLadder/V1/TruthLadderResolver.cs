// Bharat Cinema OS · Tier 2.8 · TruthLadderResolver.
//
// Pure-static resolver. Maps a TruthLadderInput onto exactly one of
// three verdicts:
//   1. RealCinema           — all 8 attestations pass + visual gate
//                              pass + reflective critique pass.
//   2. DeclaredSlideshow    — operator explicitly accepted illusion
//                              (OperatorDeclaredSlideshow == true).
//                              Honest disclosure signed in receipt.
//   3. Refusal              — anything else. Carries reason-trace.
//
// Charter Vow-4: NO silent degradation. If operator did not explicitly
// downgrade (OperatorDeclaredSlideshow != true) and the real-cinema
// bar fails, the result is Refusal — never silent slideshow.
//
// Reason-trace Ns = "cinema.truthladder".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.TruthLadder.V1;

public static class TruthLadderResolver
{
    public const string Ns = "cinema.truthladder";

    public const string ReasonAttestationShort   = "attestation-pass-count-below-required";
    public const string ReasonVisualGateFailed   = "visual-gate-failed";
    public const string ReasonReflectiveFailed   = "reflective-critique-failed";
    public const string ReasonOperatorAccepted   = "operator-accepted-illusion";

    public static TruthLadderReceipt Resolve(
        TruthLadderInput input,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.AttestationPassCount < 0
            || input.AttestationPassCount > TruthLadderInput.RequiredAttestationCount)
            throw new InvalidOperationException(Reason("attestation-pass-count-out-of-range"));
        if (string.IsNullOrEmpty(input.PerformancePlanHashBlake2b))
            throw new InvalidOperationException(Reason("plan-hash-empty"));
        if (string.IsNullOrEmpty(input.SourceRequestHashBlake2b))
            throw new InvalidOperationException(Reason("request-hash-empty"));

        var inputHash = Convert.ToHexString(
            Blake2bHash.Hash(InputCanonicalBytes(input), 32).Digest);

        var realCinemaQualifies =
            input.AttestationPassCount == TruthLadderInput.RequiredAttestationCount
            && input.VisualGatePass
            && input.ReflectiveCritiquePass;

        string verdict;
        string refusalReason;
        bool declared;

        if (realCinemaQualifies)
        {
            verdict       = TruthLadderReceipt.VerdictRealCinema;
            refusalReason = "";
            declared      = false;
        }
        else if (input.OperatorDeclaredSlideshow == true)
        {
            verdict       = TruthLadderReceipt.VerdictDeclaredSlideshow;
            refusalReason = "";
            declared      = true;
        }
        else
        {
            verdict       = TruthLadderReceipt.VerdictRefusal;
            refusalReason = ComposeRefusalReason(input);
            declared      = false;
        }

        var draft = new TruthLadderReceipt(
            Schema:                    TruthLadderReceipt.SchemaTag,
            InputHashBlake2b:          inputHash,
            Verdict:                   verdict,
            RefusalReason:             refusalReason,
            DeclaredSlideshowAccepted: declared,
            ReceiptHashBlake2b:        "",
            SignatureHex:              "");

        var bytes = ReceiptCanonicalBytes(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);

        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TruthLadderReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.Schema != TruthLadderReceipt.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))       return false;
        if (r.Verdict != TruthLadderReceipt.VerdictRealCinema
            && r.Verdict != TruthLadderReceipt.VerdictDeclaredSlideshow
            && r.Verdict != TruthLadderReceipt.VerdictRefusal)
            return false;
        if (r.Verdict == TruthLadderReceipt.VerdictDeclaredSlideshow && !r.DeclaredSlideshowAccepted)
            return false;
        if (r.Verdict != TruthLadderReceipt.VerdictRefusal && !string.IsNullOrEmpty(r.RefusalReason))
            return false;

        var bytes = ReceiptCanonicalBytes(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static string ComposeRefusalReason(TruthLadderInput input)
    {
        var sb = new StringBuilder();
        if (input.AttestationPassCount < TruthLadderInput.RequiredAttestationCount)
        {
            if (sb.Length > 0) sb.Append('+');
            sb.Append(ReasonAttestationShort);
            sb.Append('|').Append(input.AttestationPassCount)
              .Append('/').Append(TruthLadderInput.RequiredAttestationCount);
        }
        if (!input.VisualGatePass)
        {
            if (sb.Length > 0) sb.Append('+');
            sb.Append(ReasonVisualGateFailed);
        }
        if (!input.ReflectiveCritiquePass)
        {
            if (sb.Length > 0) sb.Append('+');
            sb.Append(ReasonReflectiveFailed);
        }
        return sb.ToString();
    }

    private static byte[] InputCanonicalBytes(TruthLadderInput input)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, input);
        return ms.ToArray();
    }

    private static byte[] ReceiptCanonicalBytes(TruthLadderReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped);
        return ms.ToArray();
    }
}
