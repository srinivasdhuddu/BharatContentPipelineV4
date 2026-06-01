// Bharat Cinema OS · Tier 2.21 · Poc30sCompletionSigner.
//
// Pure-static. Given a Stage-1 `Poc30sReceipt`, projects a Completion
// receipt with content-id + render-SLA ceilings + brother-verdict pin.
// Charter RSA (D=2753 E=17 N=3233). Ns "cinema.poc30s.completion".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Poc30s.V1.Completion;

public static class Poc30sCompletionSigner
{
    public const string Ns = "cinema.poc30s.completion";

    public static string ComputeContentId(
        string performancePlanHashBlake2b,
        string frameBundleHashBlake2b,
        string bgmWavHashBlake2b,
        string voiceWavHashBlake2b,
        int    fps,
        int    durationSeconds)
    {
        if (string.IsNullOrEmpty(performancePlanHashBlake2b))
            throw new InvalidOperationException(Reason("perf-plan-hash-empty"));
        if (string.IsNullOrEmpty(frameBundleHashBlake2b))
            throw new InvalidOperationException(Reason("frame-bundle-hash-empty"));
        var key = $"{performancePlanHashBlake2b}|{frameBundleHashBlake2b}|{bgmWavHashBlake2b}|{voiceWavHashBlake2b}|{fps.ToString(CultureInfo.InvariantCulture)}|{durationSeconds.ToString(CultureInfo.InvariantCulture)}";
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);
    }

    public static Poc30sCompletionReceipt Mint(
        Poc30sReceipt source,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Schema != Poc30sReceipt.SchemaTag)
            throw new InvalidOperationException(Reason("source-schema-mismatch"));
        if (string.IsNullOrEmpty(source.ReceiptHashBlake2b))
            throw new InvalidOperationException(Reason("source-receipt-hash-empty"));

        if (source.DurationSeconds < Poc30sCompletionReceipt.DurationFloorSeconds ||
            source.DurationSeconds >= Poc30sCompletionReceipt.DurationCeilSeconds)
            throw new InvalidOperationException(Reason($"duration-out-of-window|{source.DurationSeconds}"));

        if (source.RenderWallclockMs < 0 ||
            source.RenderWallclockMs > Poc30sCompletionReceipt.RenderWallclockMsMax)
            throw new InvalidOperationException(Reason($"wallclock-budget-exceeded|{source.RenderWallclockMs}"));

        if (source.GpuSecondsThousandths < 0 ||
            source.GpuSecondsThousandths > Poc30sCompletionReceipt.GpuSecondsThousandthsMax)
            throw new InvalidOperationException(Reason($"gpu-seconds-budget-exceeded|{source.GpuSecondsThousandths}"));

        if (source.PeakVramMb < 0 ||
            source.PeakVramMb > Poc30sCompletionReceipt.PeakVramMbMax)
            throw new InvalidOperationException(Reason($"vram-budget-exceeded|{source.PeakVramMb}"));

        if (!source.AllInnovationsWitnessed)
            throw new InvalidOperationException(Reason("innovations-not-all-witnessed"));

        if (string.Equals(source.BrotherVerdict, Poc30sReceipt.VerdictPending, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("brother-verdict-still-pending"));

        var cid = ComputeContentId(
            source.PerformancePlanHashBlake2b,
            source.FrameBundleHashBlake2b,
            source.BgmWavHashBlake2b,
            source.VoiceWavHashBlake2b,
            source.Fps,
            source.DurationSeconds);

        var draft = new Poc30sCompletionReceipt(
            Schema:                   Poc30sCompletionReceipt.SchemaTag,
            PocId:                    source.PocId,
            SourceReceiptHashBlake2b: source.ReceiptHashBlake2b,
            DurationSeconds:          source.DurationSeconds,
            Fps:                      source.Fps,
            RenderWallclockMs:        source.RenderWallclockMs,
            GpuSecondsThousandths:    source.GpuSecondsThousandths,
            PeakVramMb:               source.PeakVramMb,
            AllInnovationsWitnessed:  source.AllInnovationsWitnessed,
            BrotherVerdict:           source.BrotherVerdict,
            ContentIdBlake2b:         cid,
            ReceiptHashBlake2b:       "",
            SignatureHex:             "");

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

    public static bool Verify(Poc30sCompletionReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != Poc30sCompletionReceipt.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (r.DurationSeconds <  Poc30sCompletionReceipt.DurationFloorSeconds) return false;
        if (r.DurationSeconds >= Poc30sCompletionReceipt.DurationCeilSeconds)  return false;
        if (r.RenderWallclockMs     > Poc30sCompletionReceipt.RenderWallclockMsMax)     return false;
        if (r.GpuSecondsThousandths > Poc30sCompletionReceipt.GpuSecondsThousandthsMax) return false;
        if (r.PeakVramMb            > Poc30sCompletionReceipt.PeakVramMbMax)            return false;
        if (!r.AllInnovationsWitnessed) return false;
        if (string.Equals(r.BrotherVerdict, Poc30sReceipt.VerdictPending, StringComparison.Ordinal)) return false;

        var draft = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(Poc30sCompletionReceipt r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                       r.Schema);
            w.WriteString("poc_id",                       r.PocId);
            w.WriteString("source_receipt_hash",          r.SourceReceiptHashBlake2b);
            w.WriteNumber("duration_seconds",             r.DurationSeconds);
            w.WriteNumber("fps",                          r.Fps);
            w.WriteNumber("render_wallclock_ms",          r.RenderWallclockMs);
            w.WriteNumber("gpu_seconds_thousandths",      r.GpuSecondsThousandths);
            w.WriteNumber("peak_vram_mb",                 r.PeakVramMb);
            w.WriteBoolean("all_innovations_witnessed",   r.AllInnovationsWitnessed);
            w.WriteString("brother_verdict",              r.BrotherVerdict);
            w.WriteString("content_id",                   r.ContentIdBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string Reason(string detail) => $"{Ns}/{detail}";
}
