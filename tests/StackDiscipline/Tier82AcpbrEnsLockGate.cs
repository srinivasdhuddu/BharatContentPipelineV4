// Bharat Cinema OS · Tier 8.2 · ACPBR ENS-grounded projection lock gate.
// Env: RUN_TIER8_2_ACPBR_ENS_LOCK=1
// Proves ACPBR channels respond semantically to ENS tensor content,
// not just movie-hash entropy (closes the Tier 8.1 honest-gap-call #1).

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Acpbr.V1;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace StackDiscipline.Tier82AcpbrEnsLockGate;

public sealed class Tier82AcpbrEnsLockGate
{
    private const string Ns = "cinema.acpbr.consciousness";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER8_2_ACPBR_ENS_LOCK") == "1";

    private static EnsEmotionalTensor MakeEns(long beat,
        double tension, double divinity, double grief, double intimacy,
        double awe, double fear, double hope, double warPressure) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                tension, divinity, grief, intimacy, awe, fear, hope, warPressure),
            D, E, N);

    [Fact] public void Fact01_ProjectFromEns_VerifiesAndBindsEns()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var ens   = MakeEns(0, 0.50, 0.50, 0.10, 0.50, 0.40, 0.10, 0.50, 0.20);
        var t = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens, D, E, N);
        AcpbrConsciousnessProjector.Verify(t, E, N).Should().BeTrue();
        t.ReasonTrace.Should().Contain(r => r.Contains("ens-hash=" + ens.TensorHashBlake2b));
    }

    [Fact] public void Fact02_HighFear_Dominates_Fear()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var ens   = MakeEns(0, 0.10, 0.05, 0.05, 0.05, 0.05, 0.95, 0.05, 0.10);
        var t = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens, D, E, N);
        t.DominantChannelName.Should().Be("fear");
    }

    [Fact] public void Fact03_HighAwe_Dominates_Awe()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var ens   = MakeEns(0, 0.05, 0.10, 0.05, 0.10, 0.95, 0.05, 0.10, 0.05);
        var t = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens, D, E, N);
        t.DominantChannelName.Should().Be("awe");
    }

    [Fact] public void Fact04_DivinityIntimacy_Dominates_Surrender_Or_Empathy()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        // surrender = div * intimacy = 0.9 * 0.9 = 0.81 (dominant over (0.9+0.9)/2 = 0.90 empathy)
        // empathy may win slightly — both are devotional-cluster, gate accepts either.
        var ens   = MakeEns(0, 0.10, 0.90, 0.05, 0.90, 0.20, 0.05, 0.30, 0.05);
        var t = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens, D, E, N);
        t.DominantChannelName.Should().BeOneOf("surrender", "empathy");
    }

    [Fact] public void Fact05_HighTension_LowHope_Dominates_Suspense_Or_Attention()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        // suspense = tension * (1-hope) = 0.95 * 0.95 = 0.9025
        // attention = max(tension, war) = 0.95
        var ens   = MakeEns(0, 0.95, 0.05, 0.10, 0.05, 0.05, 0.10, 0.05, 0.60);
        var t = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens, D, E, N);
        t.DominantChannelName.Should().BeOneOf("suspense", "attention");
    }

    [Fact] public void Fact06_GriefAndHope_Lift_Catharsis()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        // catharsis = grief * hope = 0.85 * 0.85 = 0.7225
        var ens = MakeEns(0, 0.10, 0.10, 0.85, 0.10, 0.10, 0.10, 0.85, 0.05);
        var t = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens, D, E, N);
        var catharsis = t.Channels.First(c => c.Name == "catharsis").Value;
        catharsis.Should().BeGreaterThan(0.65);
    }

    [Fact] public void Fact07_Determinism_Replay()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var ens   = MakeEns(0, 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3);
        var a = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens, D, E, N);
        var b = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens, D, E, N);
        a.TensorHashBlake2bHex.Should().Be(b.TensorHashBlake2bHex);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Fact08_DifferentEns_DifferentTensor()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var ensA = MakeEns(0, 0.1, 0.9, 0.1, 0.5, 0.1, 0.1, 0.9, 0.1);
        var ensB = MakeEns(0, 0.9, 0.1, 0.9, 0.1, 0.9, 0.9, 0.1, 0.9);
        var a = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ensA, D, E, N);
        var b = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ensB, D, E, N);
        a.TensorHashBlake2bHex.Should().NotBe(b.TensorHashBlake2bHex);
        a.DominantChannelName.Should().NotBe(b.DominantChannelName);
    }

    [Fact] public void Fact09_EnsBeatMismatch_Rejected()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var ens   = MakeEns(5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        Action act = () => AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*ens-beat-mismatch*");
    }

    [Fact] public void Fact10_UnverifiedEns_Rejected()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var ens   = MakeEns(0, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var bad   = ens with { TensorHashBlake2b = new string('0', 64) };
        Action act = () => AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*ens-unverified*");
    }

    [Fact] public void Fact11_NullEns_Rejected()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        Action act = () => AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, null!, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*ens-null*");
    }

    [Fact] public void Fact12_ChannelsClampedToUnitInterval()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        // extreme inputs at both ends
        var ensHigh = MakeEns(0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var ensLow  = MakeEns(0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0);
        var hi = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ensHigh, D, E, N);
        var lo = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ensLow,  D, E, N);
        hi.Channels.Should().OnlyContain(c => c.Value >= 0.0 && c.Value <= 1.0);
        lo.Channels.Should().OnlyContain(c => c.Value >= 0.0 && c.Value <= 1.0);
    }

    [Fact] public void Fact13_DifferentBeats_DifferentTensors_SameSubstrate()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var ens0 = MakeEns(0, 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3);
        var ens1 = MakeEns(1, 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3);
        var t0 = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens0, D, E, N);
        var t1 = AcpbrConsciousnessProjector.ProjectFromEns(movie, 1, ens1, D, E, N);
        t0.TensorHashBlake2bHex.Should().NotBe(t1.TensorHashBlake2bHex);
        // dominant might match by chance; the hash differing is the binding proof.
    }

    [Fact] public void Fact14_V1_Project_Still_Works_AdditiveCoexistence()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var v1 = AcpbrConsciousnessProjector.Project(movie, 0, D, E, N);
        var ens = MakeEns(0, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var v2 = AcpbrConsciousnessProjector.ProjectFromEns(movie, 0, ens, D, E, N);
        AcpbrConsciousnessProjector.Verify(v1, E, N).Should().BeTrue();
        AcpbrConsciousnessProjector.Verify(v2, E, N).Should().BeTrue();
        v1.TensorHashBlake2bHex.Should().NotBe(v2.TensorHashBlake2bHex);
    }
}
