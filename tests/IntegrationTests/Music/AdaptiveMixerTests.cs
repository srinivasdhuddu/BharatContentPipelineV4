// E7.M4 — AdaptiveMixer + MixPolicySigner tests (KAN-223).

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Music.V1.Mix;
using SharedLibrary.Intelligence.Music.V1.Motif;
using SharedLibrary.Intelligence.Music.V1.Orchestrator;
using SharedLibrary.Intelligence.Music.V1.Stem;
using Xunit;

namespace IntegrationTests.Music;

[Trait("Phase", "Real-M4")]
public sealed class AdaptiveMixerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const int Rate = 8000;

    private static ImmutableArray<StemBuffer> RenderStems(long seed = 1L)
    {
        var um = new MotifIdentity(
            Schema: MotifIdentity.SchemaTag,
            MotifId: "krishna-flute-v1", Name: "test", Raga: "yaman",
            Tala: "teen-taal", MoodTag: "devotional", IntentTag: "test",
            SourceFamily: "owned-ip.midi.v1",
            NotesCanonical: "Ni|Re|Ga|Ma#|Pa|Dha|Ni|Sa",
            MotifHashBlake2b: "", SignatureHex: "");
        var motif = MotifIdentitySigner.Sign(um, D, E, N);
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, seed, 120, 2, 4);
        var signedArr = MotifArrangementSigner.Sign(arr, D, E, N);
        return StemRenderer.Render(signedArr, E, N, Rate);
    }

    private static MixPolicy SignedPolicy(
        double lead = 0, double pad = -3, double perc = -6, double bass = -2,
        double master = -3)
    {
        var p = new MixPolicy(
            Schema: MixPolicy.SchemaTag,
            StemGains: ImmutableArray.Create(
                new StemGain(MotifArrangement.StemLead, lead),
                new StemGain(MotifArrangement.StemPad, pad),
                new StemGain(MotifArrangement.StemPerc, perc),
                new StemGain(MotifArrangement.StemBass, bass)),
            MasterGainDb: master,
            PolicyHashBlake2b: "",
            SignatureHex: "");
        return MixPolicySigner.Sign(p, D, E, N);
    }

    [Fact]
    public void Mix_ProducesSingleBuffer_WithMatchingRate()
    {
        var stems = RenderStems();
        var mix = AdaptiveMixer.Mix(stems, SignedPolicy(), E, N);
        mix.SampleRateHz.Should().Be(Rate);
        mix.Channels.Should().Be(1);
        mix.Samples16.Length.Should().Be(stems[0].Samples16.Length);
    }

    [Fact]
    public void Mix_IsDeterministic()
    {
        var stems = RenderStems(seed: 5L);
        var policy = SignedPolicy();
        var a = AdaptiveMixer.Mix(stems, policy, E, N);
        var b = AdaptiveMixer.Mix(stems, policy, E, N);
        a.Samples16.SequenceEqual(b.Samples16).Should().BeTrue();
    }

    [Fact]
    public void Mix_NonZeroOutput()
    {
        var mix = AdaptiveMixer.Mix(RenderStems(), SignedPolicy(), E, N);
        mix.Samples16.Any(s => s != 0).Should().BeTrue();
    }

    [Fact]
    public void Mix_ZeroMasterGain_FarBelow_ProducesNearSilence()
    {
        var mix = AdaptiveMixer.Mix(RenderStems(), SignedPolicy(master: -120), E, N);
        mix.Samples16.All(s => Math.Abs((int)s) <= 1).Should().BeTrue();
    }

    [Fact]
    public void Mix_HighMasterGain_ClipsAtInt16Boundary()
    {
        var mix = AdaptiveMixer.Mix(RenderStems(), SignedPolicy(master: 60), E, N);
        // At +60 dB master, output must hit the clamp at +/-32767 somewhere.
        mix.Samples16.Any(s => s == short.MaxValue || s == short.MinValue).Should().BeTrue();
    }

    [Fact]
    public void Mix_UnsignedPolicy_Throws()
    {
        var policy = SignedPolicy() with { SignatureHex = "" };
        FluentActions.Invoking(() => AdaptiveMixer.Mix(RenderStems(), policy, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*refuse-unsigned-policy*");
    }

    [Fact]
    public void Mix_TamperedPolicy_Throws()
    {
        var policy = SignedPolicy() with { MasterGainDb = 12 };
        FluentActions.Invoking(() => AdaptiveMixer.Mix(RenderStems(), policy, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*refuse-tampered-policy*");
    }

    [Fact]
    public void Mix_MissingStemGain_Throws()
    {
        var partial = new MixPolicy(
            Schema: MixPolicy.SchemaTag,
            StemGains: ImmutableArray.Create(
                new StemGain(MotifArrangement.StemLead, 0),
                new StemGain(MotifArrangement.StemPad, 0)),
            MasterGainDb: 0,
            PolicyHashBlake2b: "",
            SignatureHex: "");
        var signed = MixPolicySigner.Sign(partial, D, E, N);
        FluentActions.Invoking(() => AdaptiveMixer.Mix(RenderStems(), signed, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*missing-gain*");
    }

    [Fact]
    public void Mix_MismatchedSampleRates_Throws()
    {
        var stems = RenderStems().ToBuilder();
        stems[0] = stems[0] with { SampleRateHz = 16000 };
        FluentActions.Invoking(() => AdaptiveMixer.Mix(stems.ToImmutable(), SignedPolicy(), E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*mismatched-sample-rate*");
    }

    [Fact]
    public void Mix_MismatchedLengths_Throws()
    {
        var stems = RenderStems().ToBuilder();
        var trimmed = stems[0].Samples16.RemoveAt(0);
        stems[0] = stems[0] with { Samples16 = trimmed };
        FluentActions.Invoking(() => AdaptiveMixer.Mix(stems.ToImmutable(), SignedPolicy(), E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*mismatched-length*");
    }

    [Fact]
    public void Mix_NoBuffers_Throws()
    {
        FluentActions.Invoking(() => AdaptiveMixer.Mix(ImmutableArray<StemBuffer>.Empty, SignedPolicy(), E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*no-buffers*");
    }

    [Fact]
    public void Mix_NullBuffersArray_Throws()
    {
        FluentActions.Invoking(() => AdaptiveMixer.Mix(default, SignedPolicy(), E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Signer_Roundtrip()
    {
        var signed = SignedPolicy();
        MixPolicySigner.Verify(signed, E, N).Should().BeTrue();
        signed.PolicyHashBlake2b.Length.Should().Be(64);
    }

    [Fact]
    public void Signer_TamperGain_Fails()
    {
        var signed = SignedPolicy();
        var mutated = signed.StemGains.SetItem(0, signed.StemGains[0] with { GainDb = 99 });
        MixPolicySigner.Verify(signed with { StemGains = mutated }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Signer_TamperMaster_Fails()
    {
        var signed = SignedPolicy();
        MixPolicySigner.Verify(signed with { MasterGainDb = 99 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Signer_NullArg_Throws()
    {
        FluentActions.Invoking(() => MixPolicySigner.Sign(null!, D, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void DbToLinear_Math()
    {
        AdaptiveMixer.DbToLinear(0).Should().BeApproximately(1.0, 1e-9);
        AdaptiveMixer.DbToLinear(20).Should().BeApproximately(10.0, 1e-6);
        AdaptiveMixer.DbToLinear(-20).Should().BeApproximately(0.1, 1e-6);
    }

    [Fact]
    public void Reason_Helpers_PrefixNs()
    {
        AdaptiveMixer.Reason("ok").Should().Be("cinema.music.real.mix|ok");
        MixPolicySigner.Reason("ok").Should().Be("cinema.music.real.mix.sign|ok");
    }
}
