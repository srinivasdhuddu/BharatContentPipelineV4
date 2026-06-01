// Bharat Cinema OS · Tier 8.3 · ACPBR Physics-Beyond-Realism lock gate.
// Env: RUN_TIER8_3_ACPBR_PHYSICS_LOCK=1
// Proves cinematic-physics modulators respond semantically to consciousness state.

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Acpbr.V1;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace StackDiscipline.Tier83AcpbrPhysicsLockGate;

public sealed class Tier83AcpbrPhysicsLockGate
{
    private const string Ns = "cinema.acpbr.physics";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER8_3_ACPBR_PHYSICS_LOCK") == "1";

    private static EnsEmotionalTensor MakeEns(long beat,
        double tension, double divinity, double grief, double intimacy,
        double awe, double fear, double hope, double warPressure) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                tension, divinity, grief, intimacy, awe, fear, hope, warPressure),
            D, E, N);

    private static AcpbrAudienceConsciousnessTensor MakeConsciousness(long beat, EnsEmotionalTensor ens)
    {
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        return AcpbrConsciousnessProjector.ProjectFromEns(movie, beat, ens, D, E, N);
    }

    [Fact] public void Fact01_Project_And_Verify_Roundtrip()
    {
        if (!Active) return;
        var c = MakeConsciousness(0, MakeEns(0, 0.5, 0.5, 0.3, 0.4, 0.5, 0.3, 0.5, 0.3));
        var f = AcpbrPhysicsBeyondRealismProjector.Project(c, 0, D, E, N);
        AcpbrPhysicsBeyondRealismProjector.Verify(f, E, N).Should().BeTrue();
        f.Fields.Should().HaveCount(6);
        f.ReasonTrace.Should().Contain(r => r.Contains("consciousness-hash=" + c.TensorHashBlake2bHex));
    }

    [Fact] public void Fact02_HighAwe_SlowsTime()
    {
        if (!Active) return;
        var c = MakeConsciousness(0, MakeEns(0, 0.05, 0.10, 0.05, 0.10, 0.95, 0.05, 0.10, 0.05));
        var f = AcpbrPhysicsBeyondRealismProjector.Project(c, 0, D, E, N);
        var td = f.Fields.First(x => x.Name == "time-dilation").Value;
        td.Should().BeGreaterThan(1.0); // slow-mo
    }

    [Fact] public void Fact03_HighFearSuspense_SpeedsTime()
    {
        if (!Active) return;
        // tension+low-hope → suspense high; fear high.
        var c = MakeConsciousness(0, MakeEns(0, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.60));
        var f = AcpbrPhysicsBeyondRealismProjector.Project(c, 0, D, E, N);
        var td = f.Fields.First(x => x.Name == "time-dilation").Value;
        td.Should().BeLessThan(1.0); // fast-fwd
    }

    [Fact] public void Fact04_HighDevotion_LiftsMassCoupling_And_LightSanctity()
    {
        if (!Active) return;
        // high divinity + intimacy + awe → surrender, empathy, awe all elevated.
        var c = MakeConsciousness(0, MakeEns(0, 0.10, 0.90, 0.05, 0.90, 0.85, 0.05, 0.30, 0.05));
        var f = AcpbrPhysicsBeyondRealismProjector.Project(c, 0, D, E, N);
        var mass = f.Fields.First(x => x.Name == "mass-emotion-coupling").Value;
        var sanc = f.Fields.First(x => x.Name == "light-sanctity").Value;
        mass.Should().BeGreaterThan(0.45);
        sanc.Should().BeGreaterThan(0.45);
    }

    [Fact] public void Fact05_HighJoyEmpathy_PositiveCurvature()
    {
        if (!Active) return;
        var c = MakeConsciousness(0, MakeEns(0, 0.05, 0.60, 0.05, 0.80, 0.20, 0.05, 0.90, 0.05));
        var f = AcpbrPhysicsBeyondRealismProjector.Project(c, 0, D, E, N);
        var cur = f.Fields.First(x => x.Name == "space-curvature").Value;
        cur.Should().BeGreaterThan(0.0); // open/warm
    }

    [Fact] public void Fact06_HighFearSuspense_NegativeCurvature()
    {
        if (!Active) return;
        var c = MakeConsciousness(0, MakeEns(0, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.60));
        var f = AcpbrPhysicsBeyondRealismProjector.Project(c, 0, D, E, N);
        var cur = f.Fields.First(x => x.Name == "space-curvature").Value;
        cur.Should().BeLessThan(0.0); // closed/dark
    }

    [Fact] public void Fact07_ChaosOrderTracksFearSuspense()
    {
        if (!Active) return;
        var calm  = MakeConsciousness(0, MakeEns(0, 0.05, 0.50, 0.05, 0.50, 0.50, 0.05, 0.70, 0.05));
        var storm = MakeConsciousness(0, MakeEns(0, 0.95, 0.05, 0.05, 0.05, 0.05, 0.95, 0.05, 0.70));
        var fc = AcpbrPhysicsBeyondRealismProjector.Project(calm,  0, D, E, N);
        var fs = AcpbrPhysicsBeyondRealismProjector.Project(storm, 0, D, E, N);
        var calmChaos  = fc.Fields.First(x => x.Name == "chaos-order-balance").Value;
        var stormChaos = fs.Fields.First(x => x.Name == "chaos-order-balance").Value;
        stormChaos.Should().BeGreaterThan(calmChaos);
    }

    [Fact] public void Fact08_HighAttention_LowJoy_LiftsGravityBend()
    {
        if (!Active) return;
        // high tension+war-pressure with low joy → attention high, joy low → gravity-bend high.
        var c = MakeConsciousness(0, MakeEns(0, 0.95, 0.10, 0.30, 0.10, 0.10, 0.50, 0.10, 0.90));
        var f = AcpbrPhysicsBeyondRealismProjector.Project(c, 0, D, E, N);
        var gb = f.Fields.First(x => x.Name == "gravity-bend").Value;
        gb.Should().BeGreaterThan(0.5);
    }

    [Fact] public void Fact09_Determinism_Replay()
    {
        if (!Active) return;
        var c = MakeConsciousness(0, MakeEns(0, 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3));
        var a = AcpbrPhysicsBeyondRealismProjector.Project(c, 0, D, E, N);
        var b = AcpbrPhysicsBeyondRealismProjector.Project(c, 0, D, E, N);
        a.FieldHashBlake2bHex.Should().Be(b.FieldHashBlake2bHex);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Fact10_DifferentConsciousness_DifferentField()
    {
        if (!Active) return;
        var cA = MakeConsciousness(0, MakeEns(0, 0.10, 0.90, 0.05, 0.80, 0.85, 0.05, 0.80, 0.05));
        var cB = MakeConsciousness(0, MakeEns(0, 0.95, 0.05, 0.80, 0.05, 0.05, 0.95, 0.05, 0.90));
        var fa = AcpbrPhysicsBeyondRealismProjector.Project(cA, 0, D, E, N);
        var fb = AcpbrPhysicsBeyondRealismProjector.Project(cB, 0, D, E, N);
        fa.FieldHashBlake2bHex.Should().NotBe(fb.FieldHashBlake2bHex);
    }

    [Fact] public void Fact11_NullConsciousness_Rejected()
    {
        if (!Active) return;
        Action act = () => AcpbrPhysicsBeyondRealismProjector.Project(null!, 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*consciousness-null*");
    }

    [Fact] public void Fact12_UnverifiedConsciousness_Rejected()
    {
        if (!Active) return;
        var c = MakeConsciousness(0, MakeEns(0, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5));
        var bad = c with { TensorHashBlake2bHex = new string('0', 64) };
        Action act = () => AcpbrPhysicsBeyondRealismProjector.Project(bad, 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*consciousness-unverified*");
    }

    [Fact] public void Fact13_ConsciousnessBeatMismatch_Rejected()
    {
        if (!Active) return;
        var c = MakeConsciousness(0, MakeEns(0, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5));
        Action act = () => AcpbrPhysicsBeyondRealismProjector.Project(c, 1, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*consciousness-beat-mismatch*");
    }

    [Fact] public void Fact14_AllFields_WithinDeclaredRanges_AtExtremes()
    {
        if (!Active) return;
        var cHi = MakeConsciousness(0, MakeEns(0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0));
        var cLo = MakeConsciousness(0, MakeEns(0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0));
        var fHi = AcpbrPhysicsBeyondRealismProjector.Project(cHi, 0, D, E, N);
        var fLo = AcpbrPhysicsBeyondRealismProjector.Project(cLo, 0, D, E, N);
        foreach (var f in new[] { fHi, fLo })
        {
            foreach (var fld in f.Fields)
            {
                var (lo, hi) = AcpbrPhysicsBeyondRealismField.RangeOf(fld.Name);
                fld.Value.Should().BeGreaterThanOrEqualTo(lo);
                fld.Value.Should().BeLessThanOrEqualTo(hi);
            }
        }
    }

    [Fact] public void Fact15_DifferentBeats_DifferentFields_FromSameTrajectory()
    {
        if (!Active) return;
        var c0 = MakeConsciousness(0, MakeEns(0, 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3));
        var c1 = MakeConsciousness(1, MakeEns(1, 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3));
        var f0 = AcpbrPhysicsBeyondRealismProjector.Project(c0, 0, D, E, N);
        var f1 = AcpbrPhysicsBeyondRealismProjector.Project(c1, 1, D, E, N);
        f0.FieldHashBlake2bHex.Should().NotBe(f1.FieldHashBlake2bHex);
    }
}
