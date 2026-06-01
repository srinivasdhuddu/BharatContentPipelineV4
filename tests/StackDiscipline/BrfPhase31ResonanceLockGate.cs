// Bharat Cinema OS · Tier 5.7 · BRF Phase 31 lock gate.
//
// Env: RUN_BRF_PHASE31_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using Xunit;

namespace StackDiscipline.BrfPhase31LockGate;

public sealed class BrfPhase31ResonanceLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_BRF_PHASE31_LOCK") == "1";

    private static BleedAmplitudes A(double l, double r, double c, double m) => new(l, r, c, m);

    [Fact] public void Schema_Pinned()
    {
        BrfResonanceLink.SchemaTag.Should().Be("cinema.world.brf.resonance.link.v1");
        BrfGeodesicPath .SchemaTag.Should().Be("cinema.world.brf.resonance.path.v1");
        BrfResonanceLink.BleedChannelCount.Should().Be(4);
        BrfGeodesicPath .MaxHops.Should().Be(6);
    }

    [Fact] public void Namespaces_Pinned()
    {
        BrfResonanceLinkSigner.Ns.Should().Be("cinema.world.brf.resonance.link");
        GeodesicGenerator     .Ns.Should().Be("cinema.world.brf.resonance.path");
    }

    [Fact] public void BleedChannels_Are_Four()
    {
        Enum.GetValues<BleedChannel>().Select(v => (int)v).OrderBy(x => x).Should().Equal(1, 2, 3, 4);
    }

    [Fact] public void Link_Mint_RoundTrip_Verify()
    {
        if (!Active) return;
        var l = BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura, A(0.8, 0.7, 0.6, 0.9), D, E, N);
        BrfResonanceLinkSigner.Verify(l, E, N).Should().BeTrue();
        l.LinkStrength.Should().BeApproximately(Math.Pow(0.8 * 0.7 * 0.6 * 0.9, 0.25), 1e-9);
    }

    [Fact] public void Link_Self_Loop_Refused()
    {
        if (!Active) return;
        Action act = () => BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Vrindavan, A(0.8, 0.7, 0.6, 0.9), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*self-loop*");
    }

    [Fact] public void Link_Amplitude_OOR_Refused()
    {
        if (!Active) return;
        Action act = () => BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura, A(1.5, 0.7, 0.6, 0.9), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*oor*");
    }

    [Fact] public void Link_Tamper_Strength_BreaksVerify()
    {
        if (!Active) return;
        var l   = BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura, A(0.8, 0.7, 0.6, 0.9), D, E, N);
        var bad = l with { LinkStrength = 0.99 };
        BrfResonanceLinkSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Geodesic_Direct_Single_Hop()
    {
        if (!Active) return;
        var l = BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura, A(0.8, 0.8, 0.8, 0.8), D, E, N);
        var p = GeodesicGenerator.FindAndSign(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura, new[] { l }, D, E, N);
        p.Hops.Count.Should().Be(1);
        p.PathStrength.Should().BeApproximately(l.LinkStrength, 1e-9);
        GeodesicGenerator.Verify(p, E, N).Should().BeTrue();
    }

    [Fact] public void Geodesic_Prefers_Stronger_Path()
    {
        if (!Active) return;
        // Direct weak edge V->K  (strength 0.1)
        // Two-hop strong V->M->K (each 0.95)
        var direct = BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Kurukshetra, A(0.1, 0.1, 0.1, 0.1), D, E, N);
        var hop1   = BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura,     A(0.95, 0.95, 0.95, 0.95), D, E, N);
        var hop2   = BrfResonanceLinkSigner.Mint(LokaAnchorId.Mathura,   LokaAnchorId.Kurukshetra, A(0.95, 0.95, 0.95, 0.95), D, E, N);
        var p = GeodesicGenerator.FindAndSign(LokaAnchorId.Vrindavan, LokaAnchorId.Kurukshetra, new[] { direct, hop1, hop2 }, D, E, N);
        p.Hops.Count.Should().Be(2);   // strong two-hop beats weak direct
        p.PathStrength.Should().BeGreaterThan(direct.LinkStrength);
    }

    [Fact] public void Geodesic_NoPath_Refused()
    {
        if (!Active) return;
        var l = BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura, A(0.8, 0.8, 0.8, 0.8), D, E, N);
        Action act = () => GeodesicGenerator.FindAndSign(LokaAnchorId.Vrindavan, LokaAnchorId.Lanka, new[] { l }, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*no-path*");
    }

    [Fact] public void Geodesic_Replay_Deterministic()
    {
        if (!Active) return;
        var hop1 = BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura,     A(0.7, 0.8, 0.6, 0.9), D, E, N);
        var hop2 = BrfResonanceLinkSigner.Mint(LokaAnchorId.Mathura,   LokaAnchorId.Kurukshetra, A(0.9, 0.7, 0.8, 0.6), D, E, N);
        var first = GeodesicGenerator.FindAndSign(LokaAnchorId.Vrindavan, LokaAnchorId.Kurukshetra, new[] { hop1, hop2 }, D, E, N);
        for (int i = 0; i < 50; i++)
        {
            var p = GeodesicGenerator.FindAndSign(LokaAnchorId.Vrindavan, LokaAnchorId.Kurukshetra, new[] { hop1, hop2 }, D, E, N);
            p.PathHashBlake2bHex.Should().Be(first.PathHashBlake2bHex);
        }
    }

    [Fact] public void Geodesic_Tamper_Hop_BreaksVerify()
    {
        if (!Active) return;
        var hop1 = BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura,     A(0.7, 0.8, 0.6, 0.9), D, E, N);
        var hop2 = BrfResonanceLinkSigner.Mint(LokaAnchorId.Mathura,   LokaAnchorId.Kurukshetra, A(0.9, 0.7, 0.8, 0.6), D, E, N);
        var p = GeodesicGenerator.FindAndSign(LokaAnchorId.Vrindavan, LokaAnchorId.Kurukshetra, new[] { hop1, hop2 }, D, E, N);
        var badHops = p.Hops.ToList();
        badHops[0] = badHops[0] with { LinkStrength = 0.01 };
        var bad = p with { Hops = badHops };
        GeodesicGenerator.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Geodesic_Refuses_Unverified_Link()
    {
        if (!Active) return;
        var l   = BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura, A(0.8, 0.8, 0.8, 0.8), D, E, N);
        var bad = l with { LinkStrength = 0.99 };
        Action act = () => GeodesicGenerator.FindAndSign(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura, new[] { bad }, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*link-unverified*");
    }

    [Fact] public void Geodesic_Origin_Equals_Dest_Refused()
    {
        if (!Active) return;
        var l = BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan, LokaAnchorId.Mathura, A(0.8, 0.8, 0.8, 0.8), D, E, N);
        Action act = () => GeodesicGenerator.FindAndSign(LokaAnchorId.Vrindavan, LokaAnchorId.Vrindavan, new[] { l }, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*origin-equals-dest*");
    }
}
