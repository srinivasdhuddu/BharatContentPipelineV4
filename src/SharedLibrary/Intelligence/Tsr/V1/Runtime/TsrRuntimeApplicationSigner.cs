// Bharat Cinema OS · Tier 6.10 — TSR per-character runtime application receipt.
//
// Closes TASK_TEMPORAL_SUBJECTIVITY_RUNTIME: Tier 3.6 shipped TSR curve
// + per-character render hints (TsrHintsSigner.Mint/Verify). This
// primitive binds *applying* those hints to a specific render frame
// inside a job — i.e., proof that signed hints H were used by frame F
// of job J for character C.
//
// Pure-static, closed-form. Refuses unverified TsrRenderHints, mismatched
// character ID, mismatched objective time, negative frame index, empty
// job/kernel trace.
//
// Ns: cinema.metaphysics.tsr.runtime
// Schema: cinema.metaphysics.tsr.runtime.v1

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tsr.V1.Runtime;

public sealed record TsrRuntimeApplicationReceipt(
    string Schema,
    string JobId,
    string KernelTraceId,
    string CharacterId,
    long FrameIndex,
    double ObjectiveTime,
    double SubjectiveTime,
    double ModulatedSlope,
    double MotionBlurFactor,
    double SoundStretchFactor,
    double CutTempoMultiplier,
    string HintsContentId,
    string CurveContentId,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.metaphysics.tsr.runtime.v1";
    public const double ObjectiveTimeMatchTolerance = 1e-12;
}

public static class TsrRuntimeApplicationSigner
{
    public const string Ns = "cinema.metaphysics.tsr.runtime";

    public static TsrRuntimeApplicationReceipt Apply(
        string jobId,
        string kernelTraceId,
        string characterId,
        long frameIndex,
        TsrRenderHints hints,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(jobId))         throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(kernelTraceId)) throw new InvalidOperationException(Reason("kernel-trace-id-empty"));
        if (string.IsNullOrWhiteSpace(characterId))   throw new InvalidOperationException(Reason("character-id-empty"));
        if (frameIndex < 0)                           throw new InvalidOperationException(Reason("frame-negative"));
        if (hints is null)                            throw new InvalidOperationException(Reason("hints-null"));

        if (!TsrHintsSigner.Verify(hints, eExp, n))
            throw new InvalidOperationException(Reason("hints-unverified"));

        if (!string.Equals(hints.CharacterId, characterId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("character-id-mismatch"));

        var draft = new TsrRuntimeApplicationReceipt(
            Schema:              TsrRuntimeApplicationReceipt.SchemaTag,
            JobId:               jobId,
            KernelTraceId:       kernelTraceId,
            CharacterId:         characterId,
            FrameIndex:          frameIndex,
            ObjectiveTime:       hints.ObjectiveTime,
            SubjectiveTime:      hints.SubjectiveTime,
            ModulatedSlope:      hints.ModulatedSlope,
            MotionBlurFactor:    hints.MotionBlurFactor,
            SoundStretchFactor:  hints.SoundStretchFactor,
            CutTempoMultiplier:  hints.CutTempoMultiplier,
            HintsContentId:      hints.ContentIdBlake2b,
            CurveContentId:      hints.CurveContentId,
            ReceiptHashBlake2b:  "",
            SignatureHex:        "");

        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(
        TsrRuntimeApplicationReceipt r,
        TsrRenderHints hints,
        BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != TsrRuntimeApplicationReceipt.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(r.JobId)) return false;
        if (string.IsNullOrWhiteSpace(r.KernelTraceId)) return false;
        if (string.IsNullOrWhiteSpace(r.CharacterId)) return false;
        if (r.FrameIndex < 0) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (hints is null) return false;

        if (!TsrHintsSigner.Verify(hints, eExp, n)) return false;

        if (!string.Equals(hints.CharacterId, r.CharacterId, StringComparison.Ordinal)) return false;
        if (!string.Equals(hints.ContentIdBlake2b, r.HintsContentId, StringComparison.Ordinal)) return false;
        if (!string.Equals(hints.CurveContentId, r.CurveContentId, StringComparison.Ordinal)) return false;

        if (Math.Abs(hints.ObjectiveTime      - r.ObjectiveTime)      > TsrRuntimeApplicationReceipt.ObjectiveTimeMatchTolerance) return false;
        if (Math.Abs(hints.SubjectiveTime     - r.SubjectiveTime)     > 1e-12) return false;
        if (Math.Abs(hints.ModulatedSlope     - r.ModulatedSlope)     > 1e-12) return false;
        if (Math.Abs(hints.MotionBlurFactor   - r.MotionBlurFactor)   > 1e-12) return false;
        if (Math.Abs(hints.SoundStretchFactor - r.SoundStretchFactor) > 1e-12) return false;
        if (Math.Abs(hints.CutTempoMultiplier - r.CutTempoMultiplier) > 1e-12) return false;

        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        var bytes = Canonical(stripped);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static byte[] Canonical(TsrRuntimeApplicationReceipt r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",       r.Schema);
            w.WriteString("jobId",        r.JobId);
            w.WriteString("kernelTrace",  r.KernelTraceId);
            w.WriteString("characterId",  r.CharacterId);
            w.WriteNumber("frame",        r.FrameIndex);
            w.WriteString("tObj",         r.ObjectiveTime.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("tSubj",        r.SubjectiveTime.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("modSlope",     r.ModulatedSlope.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("blur",         r.MotionBlurFactor.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("stretch",      r.SoundStretchFactor.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("tempo",        r.CutTempoMultiplier.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("hintsCid",     r.HintsContentId);
            w.WriteString("curveCid",     r.CurveContentId);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
