// Bharat Cinema OS · Tier 2.21 · Poc30s completion lock gate.
//
// Pins: duration window 30..30 inclusive, render-cost ceilings, all-5
// innovation axes, brother-verdict not Pending, content-id determinism,
// tamper rejection.
//
// 14 facts. 3 ungated + 11 env-gated under RUN_POC30S_COMPLETION_LOCK=1.

namespace StackDiscipline.Poc30sCompletionLock;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Poc30s.V1;
using SharedLibrary.Intelligence.Poc30s.V1.Completion;
using Xunit;

public sealed class Poc30sCompletionLockGate
{
    public const string Ns      = "cinema.poc30s.completion.lock";
    public const string EnvFlag = "RUN_POC30S_COMPLETION_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string Hx(byte t) => new string((char)('a' + (t % 6)), 64);

    private static Poc30sReceipt MakeSourceReceipt(
        int duration = 30,
        long wallclock = 600_000,
        long gpuMs1000 = 100_000_000,
        long vramMb = 4096,
        string verdict = Poc30sReceipt.VerdictAccepted,
        bool allFive = true)
    {
        var r = new Poc30sReceipt(
            Schema:                     Poc30sReceipt.SchemaTag,
            PocId:                      "poc-30s-1",
            PerformancePlanHashBlake2b: Hx(1),
            FrameBundleHashBlake2b:     Hx(2),
            BgmWavHashBlake2b:          Hx(3),
            VoiceWavHashBlake2b:        Hx(4),
            FinalMp4HashBlake2b:        Hx(5),
            FrameCount:                 30 * 24,
            DurationSeconds:            duration,
            Width:                      1920,
            Height:                     1080,
            Fps:                        24,
            I1_SceneComposition:        allFive,
            I2_RigAndLipsync:           allFive,
            I3_AdaptiveBgm:             allFive,
            I4_WorldReactivity:         allFive,
            I5_IdentityHashStable:      allFive,
            RenderWallclockMs:          wallclock,
            GpuSecondsThousandths:      gpuMs1000,
            PeakVramMb:                 vramMb,
            BrotherVerdict:             verdict,
            BrotherVerdictReason:       verdict == Poc30sReceipt.VerdictNotAccepted ? "needs-retake" : "",
            ReceiptHashBlake2b:         "",
            SignatureHex:               "");
        return Poc30sReceiptSigner.Sign(r, D, N);
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_PCC_1_schema_tag_pinned()
    {
        Poc30sCompletionReceipt.SchemaTag.Should().Be("cinema.poc30s.completion.v1", Reason("schema-drift"));
    }

    [Fact]
    public void G_PCC_2_budget_ceilings_pinned()
    {
        Poc30sCompletionReceipt.DurationFloorSeconds    .Should().Be(30, Reason("duration-floor-drift"));
        Poc30sCompletionReceipt.DurationCeilSeconds     .Should().Be(31, Reason("duration-ceil-drift"));
        Poc30sCompletionReceipt.RenderWallclockMsMax    .Should().Be(1_800_000, Reason("wallclock-budget-drift"));
        Poc30sCompletionReceipt.GpuSecondsThousandthsMax.Should().Be(180_000_000, Reason("gpu-seconds-budget-drift"));
        Poc30sCompletionReceipt.PeakVramMbMax           .Should().Be(8192, Reason("vram-budget-drift"));
    }

    [Fact]
    public void G_PCC_3_signer_ns_pinned()
    {
        Poc30sCompletionSigner.Ns.Should().Be("cinema.poc30s.completion", Reason("ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_PCC_4_content_id_deterministic()
    {
        if (!Active) return;
        var a = Poc30sCompletionSigner.ComputeContentId(Hx(1), Hx(2), Hx(3), Hx(4), 24, 30);
        var b = Poc30sCompletionSigner.ComputeContentId(Hx(1), Hx(2), Hx(3), Hx(4), 24, 30);
        a.Should().Be(b, Reason("cid-nondeterministic"));
        a.Length.Should().Be(64, Reason("cid-length-drift"));
    }

    [Fact]
    public void G_PCC_5_content_id_differs_per_fps()
    {
        if (!Active) return;
        var a = Poc30sCompletionSigner.ComputeContentId(Hx(1), Hx(2), Hx(3), Hx(4), 24, 30);
        var b = Poc30sCompletionSigner.ComputeContentId(Hx(1), Hx(2), Hx(3), Hx(4), 60, 30);
        a.Should().NotBe(b, Reason("cid-collision-on-fps"));
    }

    [Fact]
    public void G_PCC_6_mint_then_verify()
    {
        if (!Active) return;
        var src = MakeSourceReceipt();
        var c   = Poc30sCompletionSigner.Mint(src, D, E, N);
        Poc30sCompletionSigner.Verify(c, E, N).Should().BeTrue(Reason("verify-rejected"));
        c.SourceReceiptHashBlake2b.Should().Be(src.ReceiptHashBlake2b, Reason("source-binding-drift"));
    }

    [Fact]
    public void G_PCC_7_wallclock_over_budget_throws()
    {
        if (!Active) return;
        var src = MakeSourceReceipt(wallclock: 1_800_001);
        Action act = () => Poc30sCompletionSigner.Mint(src, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("wallclock-budget-bypass"));
    }

    [Fact]
    public void G_PCC_8_gpu_seconds_over_budget_throws()
    {
        if (!Active) return;
        var src = MakeSourceReceipt(gpuMs1000: 180_000_001);
        Action act = () => Poc30sCompletionSigner.Mint(src, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("gpu-seconds-budget-bypass"));
    }

    [Fact]
    public void G_PCC_9_vram_over_budget_throws()
    {
        if (!Active) return;
        var src = MakeSourceReceipt(vramMb: 8193);
        Action act = () => Poc30sCompletionSigner.Mint(src, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("vram-budget-bypass"));
    }

    [Fact]
    public void G_PCC_10_innovations_missing_throws()
    {
        if (!Active) return;
        var src = MakeSourceReceipt(allFive: false);
        Action act = () => Poc30sCompletionSigner.Mint(src, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("innovations-missing-bypass"));
    }

    [Fact]
    public void G_PCC_11_pending_verdict_throws()
    {
        if (!Active) return;
        var src = MakeSourceReceipt(verdict: Poc30sReceipt.VerdictPending);
        Action act = () => Poc30sCompletionSigner.Mint(src, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("pending-verdict-accepted"));
    }

    [Fact]
    public void G_PCC_12_duration_out_of_window_throws()
    {
        if (!Active) return;
        // duration=29 may be rejected by the Stage-1 Poc30sReceiptSigner (which
        // pins DurationSeconds >= 30); wrap the whole pipeline so either layer
        // can surface the refusal — both are charter-honest rejections.
        Action a1 = () => Poc30sCompletionSigner.Mint(MakeSourceReceipt(duration: 29), D, E, N);
        a1.Should().Throw<InvalidOperationException>(Reason("duration-floor-bypass"));
        Action a2 = () => Poc30sCompletionSigner.Mint(MakeSourceReceipt(duration: 31), D, E, N);
        a2.Should().Throw<InvalidOperationException>(Reason("duration-ceil-bypass"));
    }

    [Fact]
    public void G_PCC_13_cid_tamper_breaks_verify()
    {
        if (!Active) return;
        var src = MakeSourceReceipt();
        var c   = Poc30sCompletionSigner.Mint(src, D, E, N);
        var bad = c with { ContentIdBlake2b = new string('0', c.ContentIdBlake2b.Length) };
        Poc30sCompletionSigner.Verify(bad, E, N).Should().BeFalse(Reason("cid-tamper-accepted"));
    }

    [Fact]
    public void G_PCC_14_innovations_tamper_breaks_verify()
    {
        if (!Active) return;
        var src = MakeSourceReceipt();
        var c   = Poc30sCompletionSigner.Mint(src, D, E, N);
        var bad = c with { AllInnovationsWitnessed = false };
        Poc30sCompletionSigner.Verify(bad, E, N).Should().BeFalse(Reason("innovations-tamper-accepted"));
    }
}
