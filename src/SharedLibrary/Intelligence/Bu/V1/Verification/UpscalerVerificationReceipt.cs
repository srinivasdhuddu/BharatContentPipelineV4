// Bharat Cinema OS · Tier 2.20 · BharatUpscaler verification receipt.
//
// Layered on top of existing BuUpscaleRequest/BuUpscaleReport (Bu/V1/
// Upscaler/, Ns cinema.bu.request|report|upscaler). This adds a runtime
// regression receipt with quality floors (PSNR/SSIM) + processing-time
// budget + determinism replay flag + content-id anchor.
//
// Sealed primary-ctor only. Pure-static signer in companion file.

namespace SharedLibrary.Intelligence.Bu.V1.Verification;

public sealed record UpscalerVerificationReceipt(
    string Schema,
    string JobRef,
    string InputFrameHashBlake2b,
    int    ScaleFactorBp,
    string UpscalerModelIdHashBlake2b,
    string OutputFrameHashBlake2b,
    double PsnrScore,
    double SsimScore,
    long   ProcessingTimeMs,
    long   Seed,
    bool   DeterminismVerified,
    string ContentIdBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag       = "cinema.bu.verification.v1";
    public const double PsnrFloor       = 30.0;
    public const double SsimFloor       = 0.85;
    public const long   ProcessingMsMax = 5000;
    public const int    ScaleBpMin      = 10001;  // > 1.0×
    public const int    ScaleBpMax      = 80000;  // ≤ 8.0×
}
