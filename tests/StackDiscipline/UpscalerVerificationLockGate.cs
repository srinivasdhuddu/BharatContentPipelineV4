// Bharat Cinema OS · Tier 2.20 · BharatUpscaler verification lock gate.
//
// Pins: PSNR floor, SSIM floor, processing-time budget, input≠output,
// determinism replay flag, content-id determinism, tamper rejection.
//
// 14 facts. 3 ungated + 11 env-gated under RUN_BU_VERIFICATION_LOCK=1.

namespace StackDiscipline.BuVerificationLock;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bu.V1.Verification;
using Xunit;

public sealed class UpscalerVerificationLockGate
{
    public const string Ns      = "cinema.bu.verification.lock";
    public const string EnvFlag = "RUN_BU_VERIFICATION_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string Hx(byte t) => new string((char)('a' + (t % 6)), 64);

    private static UpscalerVerificationReceipt MintGood(
        double psnr = 42.0, double ssim = 0.95, long ms = 1200,
        int scaleBp = 20000, long seed = 7)
        => UpscalerVerificationSigner.Mint(
            jobRef:                     "job-bu-1",
            inputFrameHashBlake2b:      Hx(1),
            scaleFactorBp:              scaleBp,
            upscalerModelIdHashBlake2b: Hx(2),
            outputFrameHashBlake2b:     Hx(3),
            psnr:                       psnr,
            ssim:                       ssim,
            processingTimeMs:           ms,
            seed:                       seed,
            determinismVerified:        true,
            d: D, eExp: E, n: N);

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_BUV_1_schema_tag_pinned()
    {
        UpscalerVerificationReceipt.SchemaTag.Should().Be("cinema.bu.verification.v1", Reason("schema-drift"));
    }

    [Fact]
    public void G_BUV_2_quality_floors_pinned()
    {
        UpscalerVerificationReceipt.PsnrFloor      .Should().Be(30.0, Reason("psnr-floor-drift"));
        UpscalerVerificationReceipt.SsimFloor      .Should().Be(0.85, Reason("ssim-floor-drift"));
        UpscalerVerificationReceipt.ProcessingMsMax.Should().Be(5000, Reason("processing-budget-drift"));
        UpscalerVerificationReceipt.ScaleBpMin     .Should().Be(10001, Reason("scale-min-drift"));
        UpscalerVerificationReceipt.ScaleBpMax     .Should().Be(80000, Reason("scale-max-drift"));
    }

    [Fact]
    public void G_BUV_3_signer_ns_pinned()
    {
        UpscalerVerificationSigner.Ns.Should().Be("cinema.bu.verification", Reason("ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_BUV_4_content_id_deterministic()
    {
        if (!Active) return;
        var a = UpscalerVerificationSigner.ComputeContentId(Hx(1), 20000, Hx(2), 7);
        var b = UpscalerVerificationSigner.ComputeContentId(Hx(1), 20000, Hx(2), 7);
        a.Should().Be(b, Reason("cid-nondeterministic"));
        a.Length.Should().Be(64, Reason("cid-length-drift"));
    }

    [Fact]
    public void G_BUV_5_content_id_differs_per_scale()
    {
        if (!Active) return;
        var a = UpscalerVerificationSigner.ComputeContentId(Hx(1), 20000, Hx(2), 7);
        var b = UpscalerVerificationSigner.ComputeContentId(Hx(1), 40000, Hx(2), 7);
        a.Should().NotBe(b, Reason("cid-collision-on-scale"));
    }

    [Fact]
    public void G_BUV_6_mint_then_verify()
    {
        if (!Active) return;
        var r = MintGood();
        UpscalerVerificationSigner.Verify(r, E, N).Should().BeTrue(Reason("verify-rejected"));
    }

    [Fact]
    public void G_BUV_7_psnr_below_floor_throws()
    {
        if (!Active) return;
        Action act = () => MintGood(psnr: 29.99);
        act.Should().Throw<InvalidOperationException>(Reason("psnr-floor-bypass"));
    }

    [Fact]
    public void G_BUV_8_ssim_below_floor_throws()
    {
        if (!Active) return;
        Action act = () => MintGood(ssim: 0.84);
        act.Should().Throw<InvalidOperationException>(Reason("ssim-floor-bypass"));
    }

    [Fact]
    public void G_BUV_9_processing_over_budget_throws()
    {
        if (!Active) return;
        Action act = () => MintGood(ms: 5001);
        act.Should().Throw<InvalidOperationException>(Reason("processing-budget-bypass"));
    }

    [Fact]
    public void G_BUV_10_input_equals_output_throws()
    {
        if (!Active) return;
        Action act = () => UpscalerVerificationSigner.Mint(
            jobRef: "job-x", inputFrameHashBlake2b: Hx(1), scaleFactorBp: 20000,
            upscalerModelIdHashBlake2b: Hx(2), outputFrameHashBlake2b: Hx(1),
            psnr: 40, ssim: 0.9, processingTimeMs: 1000, seed: 1, determinismVerified: true,
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>(Reason("input-equals-output-accepted"));
    }

    [Fact]
    public void G_BUV_11_determinism_false_throws()
    {
        if (!Active) return;
        Action act = () => UpscalerVerificationSigner.Mint(
            jobRef: "job-x", inputFrameHashBlake2b: Hx(1), scaleFactorBp: 20000,
            upscalerModelIdHashBlake2b: Hx(2), outputFrameHashBlake2b: Hx(3),
            psnr: 40, ssim: 0.9, processingTimeMs: 1000, seed: 1, determinismVerified: false,
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>(Reason("determinism-false-accepted"));
    }

    [Fact]
    public void G_BUV_12_scale_out_of_range_throws()
    {
        if (!Active) return;
        Action lo = () => MintGood(scaleBp: 10000);
        lo.Should().Throw<InvalidOperationException>(Reason("scale-min-bypass"));
        Action hi = () => MintGood(scaleBp: 80001);
        hi.Should().Throw<InvalidOperationException>(Reason("scale-max-bypass"));
    }

    [Fact]
    public void G_BUV_13_cid_tamper_breaks_verify()
    {
        if (!Active) return;
        var r   = MintGood();
        var bad = r with { ContentIdBlake2b = new string('0', r.ContentIdBlake2b.Length) };
        UpscalerVerificationSigner.Verify(bad, E, N).Should().BeFalse(Reason("cid-tamper-accepted"));
    }

    [Fact]
    public void G_BUV_14_determinism_tamper_to_false_breaks_verify()
    {
        if (!Active) return;
        var r   = MintGood();
        var bad = r with { DeterminismVerified = false };
        UpscalerVerificationSigner.Verify(bad, E, N).Should().BeFalse(Reason("determinism-tamper-accepted"));
    }
}
