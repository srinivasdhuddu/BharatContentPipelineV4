// Phase B substrate — CinemaOsRequest signer (charter fixture D=2753 E=17 N=3233).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using Xunit;

namespace IntegrationTests.Cinema;

[Trait("Phase", "Cinema-B-Substrate-Request")]
public sealed class CinemaOsRequestSignerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";

    private static CinemaOsRequest Build(
        OutputFormat fmt = OutputFormat.F1FullThreeDRuntime,
        StoryCategory story = StoryCategory.T2DevotionalReel,
        NativityLane lane = NativityLane.N01Telugu,
        DimensionalStyle dim = DimensionalStyle.Dim3DFull,
        long seed = 42,
        string jobId = "job_b_substrate")
        => CinemaOsRequestSigner.Assemble(jobId, story, lane, fmt, dim, seed, FixedUtcIso);

    [Fact]
    public void Assemble_Then_Sign_Verifies_With_Fixture_Triple()
    {
        var draft = Build();
        var signed = CinemaOsRequestSigner.Sign(draft, D, E, N);
        signed.RequestHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        CinemaOsRequestSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void F0_Slideshow_Forces_Slideshow_Contract_Tag()
    {
        var draft = Build(fmt: OutputFormat.F0Slideshow);
        draft.ContractTag.Should().Be(PerformanceContractTag.Slideshow);
    }

    [Fact]
    public void F1_And_Above_Force_RealPerformance_Contract_Tag()
    {
        Build(fmt: OutputFormat.F1FullThreeDRuntime).ContractTag.Should().Be(PerformanceContractTag.RealPerformance);
        Build(fmt: OutputFormat.F14HyperReality).ContractTag.Should().Be(PerformanceContractTag.RealPerformance);
        Build(fmt: OutputFormat.F30LivingMythEngine).ContractTag.Should().Be(PerformanceContractTag.RealPerformance);
    }

    [Fact]
    public void Canonical_Hash_Is_Stable_Across_Same_Inputs()
    {
        var a = CinemaOsRequestSigner.Sign(Build(), D, E, N);
        var b = CinemaOsRequestSigner.Sign(Build(), D, E, N);
        a.RequestHashBlake2b.Should().Be(b.RequestHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Different_Dial_Changes_Hash()
    {
        var a = CinemaOsRequestSigner.Sign(Build(fmt: OutputFormat.F1FullThreeDRuntime), D, E, N);
        var b = CinemaOsRequestSigner.Sign(Build(fmt: OutputFormat.F2HalfDPerformance), D, E, N);
        a.RequestHashBlake2b.Should().NotBe(b.RequestHashBlake2b);
    }

    [Fact]
    public void Different_NativityLane_Changes_Hash()
    {
        var a = CinemaOsRequestSigner.Sign(Build(lane: NativityLane.N01Telugu), D, E, N);
        var b = CinemaOsRequestSigner.Sign(Build(lane: NativityLane.N02Hindi), D, E, N);
        a.RequestHashBlake2b.Should().NotBe(b.RequestHashBlake2b);
    }

    [Fact]
    public void Tampered_Seed_Breaks_Verify()
    {
        var signed = CinemaOsRequestSigner.Sign(Build(seed: 42), D, E, N);
        CinemaOsRequestSigner.Verify(signed with { Seed = 43 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_JobId_Breaks_Verify()
    {
        var signed = CinemaOsRequestSigner.Sign(Build(), D, E, N);
        CinemaOsRequestSigner.Verify(signed with { JobId = "evil" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Refuses_Empty_JobId()
    {
        Action a = () => CinemaOsRequestSigner.Assemble(
            "", StoryCategory.T1NewsShortForm, NativityLane.N01Telugu,
            OutputFormat.F1FullThreeDRuntime, DimensionalStyle.Dim3DFull, 1, FixedUtcIso);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.os.request|job-id-empty");
    }

    [Fact]
    public void Refuses_Undefined_Enum_Value()
    {
        Action a = () => CinemaOsRequestSigner.Assemble(
            "job_x", (StoryCategory)999, NativityLane.N01Telugu,
            OutputFormat.F1FullThreeDRuntime, DimensionalStyle.Dim3DFull, 1, FixedUtcIso);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.os.request|story-undefined");
    }

    [Fact]
    public void TracePayload_Carries_Charter_Quad()
    {
        var signed = CinemaOsRequestSigner.Sign(Build(seed: 7), D, E, N);
        var trace = CinemaOsRequestSigner.TracePayload(signed, "stage-cinema-substrate", "kernel-blake2b-rsa");
        trace.Should().Be("job=job_b_substrate|stage=stage-cinema-substrate|seed=7|kernel=kernel-blake2b-rsa");
    }
}
