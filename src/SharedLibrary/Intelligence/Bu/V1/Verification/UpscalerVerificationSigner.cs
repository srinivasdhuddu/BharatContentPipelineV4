// Bharat Cinema OS · Tier 2.20 · UpscalerVerificationSigner.
//
// Pure-static. ContentId = Blake2b-256(inputHash || scaleBp || modelId
// || seed) — deterministic anchor; same seed+model+scale on identical
// input ⇒ same id. Mint enforces quality floors (PSNR≥30, SSIM≥0.85),
// processing-time budget (≤5000ms), input≠output, determinism replay
// flag true. Charter RSA fixture.
//
// Ns "cinema.bu.verification".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bu.V1.Verification;

public static class UpscalerVerificationSigner
{
    public const string Ns = "cinema.bu.verification";

    public static string ComputeContentId(
        string inputFrameHashBlake2b,
        int    scaleFactorBp,
        string upscalerModelIdHashBlake2b,
        long   seed)
    {
        if (string.IsNullOrEmpty(inputFrameHashBlake2b))
            throw new InvalidOperationException(Reason("input-hash-empty"));
        if (string.IsNullOrEmpty(upscalerModelIdHashBlake2b))
            throw new InvalidOperationException(Reason("model-id-empty"));
        var key = $"{inputFrameHashBlake2b}|{scaleFactorBp.ToString(CultureInfo.InvariantCulture)}|{upscalerModelIdHashBlake2b}|{seed.ToString(CultureInfo.InvariantCulture)}";
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);
    }

    public static UpscalerVerificationReceipt Mint(
        string jobRef,
        string inputFrameHashBlake2b,
        int    scaleFactorBp,
        string upscalerModelIdHashBlake2b,
        string outputFrameHashBlake2b,
        double psnr,
        double ssim,
        long   processingTimeMs,
        long   seed,
        bool   determinismVerified,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(jobRef))
            throw new InvalidOperationException(Reason("job-ref-empty"));
        if (string.IsNullOrEmpty(outputFrameHashBlake2b))
            throw new InvalidOperationException(Reason("output-hash-empty"));
        if (string.Equals(inputFrameHashBlake2b, outputFrameHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("input-equals-output"));
        if (scaleFactorBp < UpscalerVerificationReceipt.ScaleBpMin || scaleFactorBp > UpscalerVerificationReceipt.ScaleBpMax)
            throw new InvalidOperationException(Reason($"scale-bp-out-of-range|{scaleFactorBp}"));
        if (psnr < UpscalerVerificationReceipt.PsnrFloor || psnr > 100.0)
            throw new InvalidOperationException(Reason($"psnr-below-floor|{psnr.ToString("F2", CultureInfo.InvariantCulture)}"));
        if (ssim < UpscalerVerificationReceipt.SsimFloor || ssim > 1.0)
            throw new InvalidOperationException(Reason($"ssim-below-floor|{ssim.ToString("F4", CultureInfo.InvariantCulture)}"));
        if (processingTimeMs < 0 || processingTimeMs > UpscalerVerificationReceipt.ProcessingMsMax)
            throw new InvalidOperationException(Reason($"processing-time-out-of-budget|{processingTimeMs}"));
        if (seed < 0)
            throw new InvalidOperationException(Reason("seed-negative"));
        if (!determinismVerified)
            throw new InvalidOperationException(Reason("determinism-replay-not-verified"));

        var cid = ComputeContentId(inputFrameHashBlake2b, scaleFactorBp, upscalerModelIdHashBlake2b, seed);

        var draft = new UpscalerVerificationReceipt(
            Schema:                     UpscalerVerificationReceipt.SchemaTag,
            JobRef:                     jobRef,
            InputFrameHashBlake2b:      inputFrameHashBlake2b,
            ScaleFactorBp:              scaleFactorBp,
            UpscalerModelIdHashBlake2b: upscalerModelIdHashBlake2b,
            OutputFrameHashBlake2b:     outputFrameHashBlake2b,
            PsnrScore:                  psnr,
            SsimScore:                  ssim,
            ProcessingTimeMs:           processingTimeMs,
            Seed:                       seed,
            DeterminismVerified:        determinismVerified,
            ContentIdBlake2b:           cid,
            ReceiptHashBlake2b:         "",
            SignatureHex:               "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(UpscalerVerificationReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != UpscalerVerificationReceipt.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (!r.DeterminismVerified) return false;
        if (string.Equals(r.InputFrameHashBlake2b, r.OutputFrameHashBlake2b, StringComparison.Ordinal)) return false;
        if (r.PsnrScore < UpscalerVerificationReceipt.PsnrFloor) return false;
        if (r.SsimScore < UpscalerVerificationReceipt.SsimFloor) return false;
        if (r.ProcessingTimeMs < 0 || r.ProcessingTimeMs > UpscalerVerificationReceipt.ProcessingMsMax) return false;
        if (r.ScaleFactorBp < UpscalerVerificationReceipt.ScaleBpMin || r.ScaleFactorBp > UpscalerVerificationReceipt.ScaleBpMax) return false;

        var expectedCid = ComputeContentId(r.InputFrameHashBlake2b, r.ScaleFactorBp, r.UpscalerModelIdHashBlake2b, r.Seed);
        if (!string.Equals(expectedCid, r.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        var draft = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(UpscalerVerificationReceipt r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                r.Schema);
            w.WriteString("job_ref",               r.JobRef);
            w.WriteString("input_frame_hash",      r.InputFrameHashBlake2b);
            w.WriteNumber("scale_factor_bp",       r.ScaleFactorBp);
            w.WriteString("upscaler_model_id",     r.UpscalerModelIdHashBlake2b);
            w.WriteString("output_frame_hash",     r.OutputFrameHashBlake2b);
            w.WriteNumber("psnr",                  r.PsnrScore);
            w.WriteNumber("ssim",                  r.SsimScore);
            w.WriteNumber("processing_time_ms",    r.ProcessingTimeMs);
            w.WriteNumber("seed",                  r.Seed);
            w.WriteBoolean("determinism_verified", r.DeterminismVerified);
            w.WriteString("content_id",            r.ContentIdBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string Reason(string detail) => $"{Ns}/{detail}";
}
