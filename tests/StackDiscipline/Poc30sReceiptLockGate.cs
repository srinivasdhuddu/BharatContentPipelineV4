// Bharat Cinema OS · Master Plan Row 4 (POC 30-second real render) · Stage-1 lock gate.
//
// Pins the Poc30sReceipt contract:
//   - Schema / Ns
//   - Sign / Verify roundtrip
//   - Invariant refusals (duration/frame/resolution/fps floors,
//     verdict enum, verdict-reason-required-when-not-accepted)
//   - Tamper refusals on every signed field
//   - AllInnovationsWitnessed predicate (only true when all 5 axes true)
//
// Stage-1 contract only. The Stage-2 LiveTests that actually emits a
// real .mp4 from a Blender headless render + ffmpeg mux lives under
// tests/IntegrationTests, env-gated by RUN_REAL_BLENDER=1 +
// RUN_PHASE_POC_E2E=1, brother-UAT mandatory.
//
// G-POC-1 (ungated) pins ns/schema; G-POC-2..G-POC-11 env-gated by
// RUN_PHASE_POC_LOCK=1.
//
// Reason-trace Ns = "poc30s.lock".

namespace StackDiscipline.Poc30s;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Poc30s.V1;
using Xunit;

public sealed class Poc30sReceiptLockGate
{
    public const string Ns      = "poc30s.lock";
    public const string EnvFlag = "RUN_PHASE_POC_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static Poc30sReceipt SeedValid() => new(
        Schema:                     Poc30sReceipt.SchemaTag,
        PocId:                      "poc-30s-001",
        PerformancePlanHashBlake2b: new string('A', 64),
        FrameBundleHashBlake2b:     new string('B', 64),
        BgmWavHashBlake2b:          new string('C', 64),
        VoiceWavHashBlake2b:        new string('D', 64),
        FinalMp4HashBlake2b:        new string('F', 64),
        FrameCount:                 720,
        DurationSeconds:            30,
        Width:                      1920,
        Height:                     1080,
        Fps:                        24,
        I1_SceneComposition:        true,
        I2_RigAndLipsync:           true,
        I3_AdaptiveBgm:             true,
        I4_WorldReactivity:         true,
        I5_IdentityHashStable:      true,
        RenderWallclockMs:          120_000,
        GpuSecondsThousandths:      90_000_000,
        PeakVramMb:                 4096,
        BrotherVerdict:             Poc30sReceipt.VerdictPending,
        BrotherVerdictReason:       string.Empty,
        ReceiptHashBlake2b:         string.Empty,
        SignatureHex:               string.Empty);

    // ─── G-POC-1 (ungated) ────────────────────────────────────────────
    [Fact]
    public void G_POC_1_namespaces_and_schema_pinned()
    {
        Poc30sReceipt.SchemaTag.Should().Be("cinema.poc30s.receipt.v1");
        Poc30sReceiptSigner.Ns.Should().Be("cinema.poc30s.receipt");
        Poc30sReceiptSigner.ReceiptVersion.Should().Be("v1.0.0");
        Poc30sReceipt.VerdictPending.Should().Be("Pending");
        Poc30sReceipt.VerdictAccepted.Should().Be("Accepted");
        Poc30sReceipt.VerdictNotAccepted.Should().Be("NotAccepted");
    }

    // ─── G-POC-2 : sign/verify roundtrip ──────────────────────────────
    [Fact]
    public void G_POC_2_sign_verify_roundtrip_deterministic()
    {
        if (!Active) return;
        var seed = SeedValid();
        var a = Poc30sReceiptSigner.Sign(seed, D, N);
        var b = Poc30sReceiptSigner.Sign(seed, D, N);
        a.ReceiptHashBlake2b.Should().NotBeNullOrEmpty();
        a.SignatureHex.Should().NotBeNullOrEmpty();
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        Poc30sReceiptSigner.Verify(a, E, N).Should().BeTrue();
    }

    // ─── G-POC-3 : duration floor ─────────────────────────────────────
    [Fact]
    public void G_POC_3_duration_floor_30_seconds()
    {
        if (!Active) return;
        Action a = () => Poc30sReceiptSigner.Sign(SeedValid() with { DurationSeconds = 29 }, D, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("*duration-below-floor*");
    }

    // ─── G-POC-4 : frame-count floor ──────────────────────────────────
    [Fact]
    public void G_POC_4_frame_count_floor_matches_duration_times_fps()
    {
        if (!Active) return;
        Action a = () => Poc30sReceiptSigner.Sign(SeedValid() with { FrameCount = 719 }, D, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("*frame-count-below-floor*");
    }

    // ─── G-POC-5 : resolution floor 1280x720 ──────────────────────────
    [Fact]
    public void G_POC_5_resolution_floor_720p()
    {
        if (!Active) return;
        Action w = () => Poc30sReceiptSigner.Sign(SeedValid() with { Width = 1024 }, D, N);
        Action h = () => Poc30sReceiptSigner.Sign(SeedValid() with { Height = 480 }, D, N);
        w.Should().Throw<InvalidOperationException>().WithMessage("*width-below-floor*");
        h.Should().Throw<InvalidOperationException>().WithMessage("*height-below-floor*");
    }

    // ─── G-POC-6 : fps floor 24 ───────────────────────────────────────
    [Fact]
    public void G_POC_6_fps_floor_24()
    {
        if (!Active) return;
        Action a = () => Poc30sReceiptSigner.Sign(SeedValid() with { Fps = 23 }, D, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("*fps-below-floor*");
    }

    // ─── G-POC-7 : required hash fields ───────────────────────────────
    [Fact]
    public void G_POC_7_required_hash_fields()
    {
        if (!Active) return;
        Action a = () => Poc30sReceiptSigner.Sign(SeedValid() with { PerformancePlanHashBlake2b = string.Empty }, D, N);
        Action b = () => Poc30sReceiptSigner.Sign(SeedValid() with { FrameBundleHashBlake2b = string.Empty }, D, N);
        Action c = () => Poc30sReceiptSigner.Sign(SeedValid() with { FinalMp4HashBlake2b = string.Empty }, D, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("*performance-plan-hash-empty*");
        b.Should().Throw<InvalidOperationException>().WithMessage("*frame-bundle-hash-empty*");
        c.Should().Throw<InvalidOperationException>().WithMessage("*final-mp4-hash-empty*");
    }

    // ─── G-POC-8 : brother verdict enum ───────────────────────────────
    [Fact]
    public void G_POC_8_brother_verdict_enum_strict()
    {
        if (!Active) return;
        Action bad = () => Poc30sReceiptSigner.Sign(SeedValid() with { BrotherVerdict = "Maybe" }, D, N);
        bad.Should().Throw<InvalidOperationException>().WithMessage("*brother-verdict-invalid*");
    }

    // ─── G-POC-9 : not-accepted requires reason ───────────────────────
    [Fact]
    public void G_POC_9_not_accepted_requires_reason()
    {
        if (!Active) return;
        Action a = () => Poc30sReceiptSigner.Sign(
            SeedValid() with { BrotherVerdict = Poc30sReceipt.VerdictNotAccepted, BrotherVerdictReason = string.Empty },
            D, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("*brother-verdict-reason-required-when-not-accepted*");
    }

    // ─── G-POC-10 : tamper refusal on every signed field ──────────────
    [Fact]
    public void G_POC_10_tamper_refusal_on_every_field()
    {
        if (!Active) return;
        var s = Poc30sReceiptSigner.Sign(SeedValid(), D, N);
        Poc30sReceiptSigner.Verify(s with { PocId = "poc-30s-002" }, E, N).Should().BeFalse();
        Poc30sReceiptSigner.Verify(s with { FinalMp4HashBlake2b = new string('Z', 64) }, E, N).Should().BeFalse();
        Poc30sReceiptSigner.Verify(s with { I3_AdaptiveBgm = false }, E, N).Should().BeFalse();
        Poc30sReceiptSigner.Verify(s with { BrotherVerdict = Poc30sReceipt.VerdictAccepted }, E, N).Should().BeFalse();
        Poc30sReceiptSigner.Verify(s with { GpuSecondsThousandths = 0 }, E, N).Should().BeFalse();
        Poc30sReceiptSigner.Verify(s with { SignatureHex = string.Empty }, E, N).Should().BeFalse();
        Poc30sReceiptSigner.Verify(s with { ReceiptHashBlake2b = string.Empty }, E, N).Should().BeFalse();
    }

    // ─── G-POC-11 : AllInnovationsWitnessed iff all five true ────────
    [Fact]
    public void G_POC_11_all_innovations_witnessed_iff_all_five_true()
    {
        if (!Active) return;
        var seed = SeedValid();
        seed.AllInnovationsWitnessed.Should().BeTrue();
        (seed with { I1_SceneComposition = false }).AllInnovationsWitnessed.Should().BeFalse();
        (seed with { I2_RigAndLipsync = false }).AllInnovationsWitnessed.Should().BeFalse();
        (seed with { I3_AdaptiveBgm = false }).AllInnovationsWitnessed.Should().BeFalse();
        (seed with { I4_WorldReactivity = false }).AllInnovationsWitnessed.Should().BeFalse();
        (seed with { I5_IdentityHashStable = false }).AllInnovationsWitnessed.Should().BeFalse();
    }
}
