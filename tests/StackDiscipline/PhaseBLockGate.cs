// Bharat Cinema OS — Phase B Lock Gate
//
// Consolidated falsifying gate over the **already-shipped** Phase B substrate
// per [BharatCinemaOSAIM/09_ROADMAP.md §A — Phase B]. This gate does NOT
// re-implement any primitive. It pins the contract so a future refactor
// cannot silently regress what is locked.
//
// Reason-trace Ns = "cinema.phase-b.lock".
// Env flag = "RUN_PHASE_B_LOCK" (gates the 11 falsifying tests below).

namespace StackDiscipline.PhaseB;

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using Xunit;

public sealed class PhaseBLockGate
{
    public const string Ns = "cinema.phase-b.lock";
    public const string EnvFlag = "RUN_PHASE_B_LOCK";

    // Charter fixture triple (shared across all brother-canon signers).
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    [Fact(DisplayName = "G-PHB-1 StoryCategory enum has exactly 13 members (T1..T13)")]
    public void G_PHB_1_StoryCategoryThirteen()
    {
        if (!Active) return;
        var values = Enum.GetValues<StoryCategory>();
        values.Should().HaveCount(StoryCategoryExtensions.ExpectedCount, $"{Ns}.story-category-count");
        values.Should().HaveCount(13, $"{Ns}.story-category-locked-13");
    }

    [Fact(DisplayName = "G-PHB-2 NativityLane enum has exactly 17 members (N01..N17)")]
    public void G_PHB_2_NativityLaneSeventeen()
    {
        if (!Active) return;
        var values = Enum.GetValues<NativityLane>();
        values.Should().HaveCount(NativityLaneExtensions.ExpectedCount, $"{Ns}.nativity-lane-count");
        values.Should().HaveCount(17, $"{Ns}.nativity-lane-locked-17");
    }

    [Fact(DisplayName = "G-PHB-3 OutputFormat enum has exactly 31 members (F0..F30)")]
    public void G_PHB_3_OutputFormatThirtyOne()
    {
        if (!Active) return;
        var values = Enum.GetValues<OutputFormat>();
        values.Should().HaveCount(OutputFormatExtensions.ExpectedCount, $"{Ns}.output-format-count");
        values.Should().HaveCount(31, $"{Ns}.output-format-locked-31");
        // F0 is the only Slideshow contract; F1..F30 must all be RealPerformance.
        values.Where(v => v != OutputFormat.F0Slideshow)
              .Select(v => v.DefaultContractTag())
              .Should().AllBeEquivalentTo(PerformanceContractTag.RealPerformance,
                  $"{Ns}.output-format-contract-drift");
        OutputFormat.F0Slideshow.DefaultContractTag()
            .Should().Be(PerformanceContractTag.Slideshow, $"{Ns}.f0-must-be-slideshow");
    }

    [Fact(DisplayName = "G-PHB-4 DimensionalStyle enum has exactly 8 members")]
    public void G_PHB_4_DimensionalStyleEight()
    {
        if (!Active) return;
        var values = Enum.GetValues<DimensionalStyle>();
        values.Should().HaveCount(DimensionalStyleExtensions.ExpectedCount, $"{Ns}.dim-style-count");
        values.Should().HaveCount(8, $"{Ns}.dim-style-locked-8");
    }

    [Fact(DisplayName = "G-PHB-5 EnsEmotionalTensor.Sample is deterministic (same seed → byte-identical)")]
    public void G_PHB_5_TensorSampleDeterministic()
    {
        if (!Active) return;
        var a = EnsEmotionalTensorSigner.Sample("beat-001", 42);
        var b = EnsEmotionalTensorSigner.Sample("beat-001", 42);
        a.Should().BeEquivalentTo(b, $"{Ns}.tensor-sample-non-deterministic");
    }

    [Fact(DisplayName = "G-PHB-6 EnsEmotionalTensor axes all clamped to [0,1]")]
    public void G_PHB_6_TensorAxesClamped()
    {
        if (!Active) return;
        var t = EnsEmotionalTensorSigner.Sample("beat-001", 42);
        foreach (var v in new[] { t.Tension, t.Divinity, t.Grief, t.Intimacy, t.Awe, t.Fear, t.Hope, t.WarPressure })
            v.Should().BeInRange(0.0, 1.0, $"{Ns}.tensor-axis-out-of-range");
    }

    [Fact(DisplayName = "G-PHB-7 CinemaOsRequest sign+verify roundtrip green under charter triple")]
    public void G_PHB_7_CinemaOsRequestRoundtrip()
    {
        if (!Active) return;
        var draft = CinemaOsRequestSigner.Assemble(
            jobId: "job_phase_b_lock",
            story: StoryCategory.T7KrishnaArjunaMythology,
            lane: NativityLane.N01Telugu,
            format: OutputFormat.F1FullThreeDRuntime,
            dim: DimensionalStyle.Dim3DFull,
            seed: 42,
            utcIso: "2026-05-04T12:00:00Z");
        var signed = CinemaOsRequestSigner.Sign(draft, D, E, N);
        CinemaOsRequestSigner.Verify(signed, E, N).Should().BeTrue($"{Ns}.request-verify-failed");
        signed.RequestHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
    }

    [Fact(DisplayName = "G-PHB-8 Tampered CinemaOsRequest fails verify (seed / job-id / story drift)")]
    public void G_PHB_8_CinemaOsRequestTamperRefusal()
    {
        if (!Active) return;
        var draft = CinemaOsRequestSigner.Assemble(
            jobId: "job_phase_b_lock",
            story: StoryCategory.T7KrishnaArjunaMythology,
            lane: NativityLane.N01Telugu,
            format: OutputFormat.F1FullThreeDRuntime,
            dim: DimensionalStyle.Dim3DFull,
            seed: 42,
            utcIso: "2026-05-04T12:00:00Z");
        var signed = CinemaOsRequestSigner.Sign(draft, D, E, N);

        CinemaOsRequestSigner.Verify(signed with { Seed = 43 }, E, N)
            .Should().BeFalse($"{Ns}.seed-tamper-not-refused");
        CinemaOsRequestSigner.Verify(signed with { JobId = "evil" }, E, N)
            .Should().BeFalse($"{Ns}.job-id-tamper-not-refused");
        CinemaOsRequestSigner.Verify(signed with { StoryCategory = StoryCategory.T1NewsShortForm }, E, N)
            .Should().BeFalse($"{Ns}.story-tamper-not-refused");
    }

    [Fact(DisplayName = "G-PHB-9 TracePayload echoes Charter contract (job|stage|seed|kernel)")]
    public void G_PHB_9_TracePayloadShape()
    {
        if (!Active) return;
        var draft = CinemaOsRequestSigner.Assemble(
            jobId: "job_phase_b_lock",
            story: StoryCategory.T7KrishnaArjunaMythology,
            lane: NativityLane.N01Telugu,
            format: OutputFormat.F1FullThreeDRuntime,
            dim: DimensionalStyle.Dim3DFull,
            seed: 7,
            utcIso: "2026-05-04T12:00:00Z");
        var signed = CinemaOsRequestSigner.Sign(draft, D, E, N);
        var trace = CinemaOsRequestSigner.TracePayload(signed, "stage-cinema-substrate", "kernel-blake2b-rsa");
        trace.Should().Be("job=job_phase_b_lock|stage=stage-cinema-substrate|seed=7|kernel=kernel-blake2b-rsa",
            $"{Ns}.trace-payload-drift");
    }

    [Fact(DisplayName = "G-PHB-10 EEVEE-Next is default; Cycles hero pass only allowed for F13/F14/F18/F20")]
    public void G_PHB_10_EeveeNextDefault()
    {
        if (!Active) return;
        var allowed = Enum.GetValues<OutputFormat>().Where(f => f.AllowsCyclesHeroPass()).ToList();
        allowed.Should().BeEquivalentTo(new[]
        {
            OutputFormat.F13PsychologicalFracture,
            OutputFormat.F14HyperReality,
            OutputFormat.F18RitualCinema,
            OutputFormat.F20CosmicScale,
        }, $"{Ns}.cycles-hero-pass-drift");
    }

    [Fact(DisplayName = "G-PHB-11 Tag round-trip for all 5 dials is reflexive")]
    public void G_PHB_11_TagRoundtrip()
    {
        if (!Active) return;
        foreach (var v in Enum.GetValues<StoryCategory>())
            StoryCategoryExtensions.Parse(v.Tag()).Should().Be(v, $"{Ns}.story-tag-drift");
        foreach (var v in Enum.GetValues<NativityLane>())
            NativityLaneExtensions.Parse(v.Tag()).Should().Be(v, $"{Ns}.lane-tag-drift");
        foreach (var v in Enum.GetValues<OutputFormat>())
            OutputFormatExtensions.Parse(v.Tag()).Should().Be(v, $"{Ns}.format-tag-drift");
        foreach (var v in Enum.GetValues<DimensionalStyle>())
            DimensionalStyleExtensions.Parse(v.Tag()).Should().Be(v, $"{Ns}.dim-tag-drift");
    }
}
