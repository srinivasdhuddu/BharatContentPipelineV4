// Bharat Cinema OS - Phase E2.1-E2.3 - Kurukshetra kernel tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService).
// Locked RSA fixture triple D=2753 E=17 N=3233.

using System.Globalization;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.Penv.V1;
using Xunit;

namespace IntegrationTests.Penv;

[Trait("Phase", "PENV-E2")]
public sealed class KurukshetraKernelTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    [Fact]
    public void EnvironmentArchetype_has_five_members()
    {
        System.Enum.GetValues<EnvironmentArchetype>().Length.Should().Be(5);
    }

    [Fact]
    public void BattlefieldProportions_deterministic_per_seed()
    {
        BattlefieldProportionsKernel.Derive(42).Should().Be(BattlefieldProportionsKernel.Derive(42));
    }

    [Fact]
    public void BattlefieldProportions_diverges_per_seed()
    {
        BattlefieldProportionsKernel.Derive(42).Should().NotBe(BattlefieldProportionsKernel.Derive(43));
    }

    [Fact]
    public void BattlefieldProportions_axes_within_5pct_of_base()
    {
        for (long s = 0; s < 32; s++)
        {
            var p = BattlefieldProportionsKernel.Derive(s);
            (p.GroundRadiusMeters / 80.0).Should().BeInRange(0.95, 1.05);
            (p.HorizonRingRadius / 120.0).Should().BeInRange(0.95, 1.05);
            (p.HorizonRingHeight / 18.0).Should().BeInRange(0.95, 1.05);
            (p.SkyDomeRadius / 180.0).Should().BeInRange(0.95, 1.05);
            (p.DustClumpRadiusBase / 2.4).Should().BeInRange(0.95, 1.05);
            p.HillSegments.Should().BeInRange(12, 20);
            p.DustClumpCount.Should().BeInRange(18, 32);
        }
    }

    [Fact]
    public void Emitter_byte_identical_for_same_inputs()
    {
        var p = BattlefieldProportionsKernel.Derive(42);
        var a = BattlefieldBpyEmitter.Emit(p, 42, "./pcdu-assets/kuru.blend");
        var b = BattlefieldBpyEmitter.Emit(p, 42, "./pcdu-assets/kuru.blend");
        a.Should().Be(b);
    }

    [Fact]
    public void Emitter_differs_when_seed_changes()
    {
        var pa = BattlefieldProportionsKernel.Derive(42);
        var pb = BattlefieldProportionsKernel.Derive(43);
        BattlefieldBpyEmitter.Emit(pa, 42, "./pcdu-assets/k.blend")
            .Should().NotBe(BattlefieldBpyEmitter.Emit(pb, 43, "./pcdu-assets/k.blend"));
    }

    [Fact]
    public void Emitter_contains_required_construct_calls()
    {
        var p = BattlefieldProportionsKernel.Derive(42);
        var script = BattlefieldBpyEmitter.Emit(p, 42, "./pcdu-assets/k.blend");
        script.Should().Contain("create_grid(bm");
        script.Should().Contain("create_cone(hb");
        script.Should().Contain("create_uvsphere(sb");
        script.Should().Contain("create_cone(db");
        script.Should().Contain("save_as_mainfile");
    }

    [Fact]
    public void Emitter_uses_invariant_culture_floats()
    {
        var prev = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            var p = BattlefieldProportionsKernel.Derive(42);
            var script = BattlefieldBpyEmitter.Emit(p, 42, "./pcdu-assets/k.blend");
            script.Should().MatchRegex(@"GROUND_R\s+=\s+\d+\.\d+");
            script.Should().NotMatchRegex(@"GROUND_R\s+=\s+\d+,\d+");
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = prev;
        }
    }

    [Fact]
    public void Kurukshetra_recipe_signs_and_verifies()
    {
        var (node, _) = KurukshetraRecipe.Mint(42, D, E, N);
        PcduSigner.Verify(node, E, N).Should().BeTrue();
        node.Kind.Should().Be(PcduKind.World);
        node.PayloadCanonical.Should().Contain("\"name\":\"kurukshetra\"");
        node.PayloadCanonical.Should().Contain("\"archetype\":\"OpenBattlefield\"");
        node.PayloadCanonical.Should().Contain("\"seed\":42");
    }

    [Fact]
    public void Kurukshetra_recipe_replay_byte_identical()
    {
        var (a, sa) = KurukshetraRecipe.Mint(42, D, E, N);
        var (b, sb) = KurukshetraRecipe.Mint(42, D, E, N);
        a.NodeId.Should().Be(b.NodeId);
        a.SignatureHex.Should().Be(b.SignatureHex);
        sa.Should().Be(sb);
    }

    [Fact]
    public void Kurukshetra_recipe_differs_per_seed()
    {
        var (a, _) = KurukshetraRecipe.Mint(42, D, E, N);
        var (b, _) = KurukshetraRecipe.Mint(43, D, E, N);
        a.NodeId.Should().NotBe(b.NodeId);
    }

    [Fact]
    public void Tamper_on_recipe_payload_breaks_verify()
    {
        var (node, _) = KurukshetraRecipe.Mint(42, D, E, N);
        var tampered = node with { PayloadCanonical = node.PayloadCanonical.Replace("\"seed\":42", "\"seed\":99") };
        PcduSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}
