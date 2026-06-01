// Bharat Cinema OS · Tier 6.4-extension / VFX Discovery Loop lock gate.
// Env: RUN_TIER6_4_VFX_DISCOVERY_LOCK=1
// (Class name uses "VfxDiscovery" — no "live" substring.)

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Runtime.VfxDiscovery.V1;
using Xunit;

namespace StackDiscipline.Tier64VfxDiscoveryLockGate;

public sealed class Tier64VfxDiscoveryLockGate
{
    private const string Ns = "runtime.vfx.discovery.v1";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_4_VFX_DISCOVERY_LOCK") == "1";

    private static EnsEmotionalTensor MakeEns(string beatId,
        double tension = 0.5, double divinity = 0.5, double grief = 0.2, double intimacy = 0.4,
        double awe = 0.3, double fear = 0.2, double hope = 0.6, double warPressure = 0.3) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure), D, E, N);

    [Fact] public void Schema_Pinned() =>
        VfxDiscoveryProposal.SchemaTag.Should().Be("runtime.vfx.discovery.proposal.v1");
    [Fact] public void Ns_Pinned() =>
        VfxDiscoveryLoop.Ns.Should().Be(Ns);

    [Fact] public void Discovery_Sign_Verify_RoundTrip()
    {
        if (!Active) return;
        var t = MakeEns("b-1");
        var p = VfxDiscoveryLoop.Propose(t, NativityLane.N01Telugu, D, E, N);
        VfxDiscoveryLoop.Verify(p, E, N).Should().BeTrue();
        p.ProposalHashBlake2b.Should().NotBeNullOrEmpty();
    }

    [Fact] public void Discovery_Determinism_Replay()
    {
        if (!Active) return;
        var t = MakeEns("b-det", divinity: 0.8, awe: 0.9);
        var a = VfxDiscoveryLoop.Propose(t, NativityLane.N01Telugu, D, E, N);
        var b = VfxDiscoveryLoop.Propose(t, NativityLane.N01Telugu, D, E, N);
        a.ProposalHashBlake2b.Should().Be(b.ProposalHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Divine_Beat_Pushes_Halo_Positive()
    {
        if (!Active) return;
        var t = MakeEns("b-div", divinity: 0.95, awe: 0.95, warPressure: 0.0);
        var p = VfxDiscoveryLoop.Propose(t, NativityLane.N01Telugu, D, E, N);
        p.DeltaHalo.Should().BeGreaterThan(0.0);
    }

    [Fact] public void War_Beat_Pushes_Storm_Positive()
    {
        if (!Active) return;
        var t = MakeEns("b-war", warPressure: 0.95, tension: 0.95, intimacy: 0.0, hope: 0.0);
        var p = VfxDiscoveryLoop.Propose(t, NativityLane.N02Hindi, D, E, N);
        p.DeltaStorm.Should().BeGreaterThan(0.0);
    }

    [Fact] public void Intimate_Beat_Pushes_Storm_Negative()
    {
        if (!Active) return;
        var t = MakeEns("b-int", intimacy: 0.95, hope: 0.95, warPressure: 0.0, tension: 0.0);
        var p = VfxDiscoveryLoop.Propose(t, NativityLane.N05Malayalam, D, E, N);
        p.DeltaStorm.Should().BeLessOrEqualTo(0.0);
    }

    [Fact] public void Novelty_In_Unit_Interval()
    {
        if (!Active) return;
        var t = MakeEns("b-nov", divinity: 0.9, awe: 0.9, warPressure: 0.9, tension: 0.9, grief: 0.9);
        var p = VfxDiscoveryLoop.Propose(t, NativityLane.N01Telugu, D, E, N);
        p.NoveltyScore.Should().BeInRange(0.0, 1.0);
    }

    [Fact] public void All_17_Lanes_Propose_Without_Error()
    {
        if (!Active) return;
        var t = MakeEns("b-sweep", divinity: 0.6, awe: 0.6, grief: 0.4, fear: 0.3,
                        intimacy: 0.5, hope: 0.5, tension: 0.5, warPressure: 0.5);
        foreach (var lane in Enum.GetValues<NativityLane>())
        {
            var p = VfxDiscoveryLoop.Propose(t, lane, D, E, N);
            VfxDiscoveryLoop.Verify(p, E, N).Should().BeTrue($"lane {lane}");
        }
    }

    [Fact] public void Tamper_DeltaHalo_Breaks_Verify()
    {
        if (!Active) return;
        var t = MakeEns("b-tmp");
        var p = VfxDiscoveryLoop.Propose(t, NativityLane.N01Telugu, D, E, N);
        var bad = p with { DeltaHalo = p.DeltaHalo + 0.01 };
        VfxDiscoveryLoop.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Tamper_Novelty_Breaks_Verify()
    {
        if (!Active) return;
        var t = MakeEns("b-tmp2");
        var p = VfxDiscoveryLoop.Propose(t, NativityLane.N01Telugu, D, E, N);
        var bad = p with { NoveltyScore = Math.Min(1.0, p.NoveltyScore + 0.05) };
        VfxDiscoveryLoop.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Unsigned_Tensor_Refused()
    {
        if (!Active) return;
        var unsigned = EnsEmotionalTensorSigner.Assemble("b-u", 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3);
        var act = () => VfxDiscoveryLoop.Propose(unsigned, NativityLane.N01Telugu, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{Ns}/tensor-unsigned*");
    }
}
