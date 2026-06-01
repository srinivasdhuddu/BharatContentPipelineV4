// Bharat Cinema OS - Phase E3 - Pperf kernel tests (charter-safe).
//
// Pure-static determinism + sign+verify + tamper coverage.

using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.Pperf.V1;
using Xunit;

namespace IntegrationTests.Pperf;

[Trait("Phase", "PPERF-E3")]
public sealed class PerformanceKernelTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static (PcduNode krishna, HumanoidProportions cp,
                    PcduNode kuru,    BattlefieldProportions ep) Fixtures()
    {
        var (k, _) = CharacterRecipe.Mint(CharacterRecipe.Krishna(7), D, E, N);
        var cp = HumanoidProportionsKernel.Derive(7);
        var (kr, _) = KurukshetraRecipe.Mint(42, D, E, N);
        var ep = BattlefieldProportionsKernel.Derive(42);
        return (k, cp, kr, ep);
    }

    [Fact]
    public void BeatTensor_canonical_json_uses_invariant_culture()
    {
        var prev = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            var b = new BeatTensor(BeatIntent.WalkToward, 0.5, 0.25);
            var json = b.ToCanonicalJson();
            json.Should().Contain("\"intensity\":0.5");
            json.Should().NotContain("0,5");
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = prev;
        }
    }

    [Fact]
    public void WalkCycle_deterministic_per_inputs()
    {
        var (_, cp, _, _) = Fixtures();
        var b = new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0);
        var a = WalkCycleKernel.Derive(cp, b, 11);
        var c = WalkCycleKernel.Derive(cp, b, 11);
        WalkCycleKernel.CanonicalJson(a).Should().Be(WalkCycleKernel.CanonicalJson(c));
    }

    [Fact]
    public void WalkCycle_stand_witness_has_zero_root_advancement()
    {
        var (_, cp, _, _) = Fixtures();
        var b = new BeatTensor(BeatIntent.StandWitness, 0.5, 0.0);
        var frames = WalkCycleKernel.Derive(cp, b, 11);
        frames.Select(f => f.RootY).Should().AllSatisfy(y => y.Should().Be(0.0));
    }

    [Fact]
    public void WalkCycle_walk_toward_advances_root_y()
    {
        var (_, cp, _, _) = Fixtures();
        var b = new BeatTensor(BeatIntent.WalkToward, 1.0, 0.0);
        var frames = WalkCycleKernel.Derive(cp, b, 11);
        frames[^1].RootY.Should().BeGreaterThan(frames[0].RootY);
    }

    [Fact]
    public void WalkCycle_thighs_are_phase_opposed()
    {
        var (_, cp, _, _) = Fixtures();
        var b = new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0);
        var frames = WalkCycleKernel.Derive(cp, b, 11);
        foreach (var f in frames)
            (f.LeftThighRotX + f.RightThighRotX).Should().BeApproximately(0.0, 1e-9);
    }

    [Fact]
    public void CameraGrammar_stand_witness_is_static()
    {
        var (_, _, _, ep) = Fixtures();
        var b = new BeatTensor(BeatIntent.StandWitness, 0.4, 0.0);
        var keys = CameraGrammarKernel.Derive(b, ep);
        keys.Select(k => k.X).Distinct().Should().HaveCount(1);
        keys.Select(k => k.Y).Distinct().Should().HaveCount(1);
    }

    [Fact]
    public void CameraGrammar_walk_toward_dollies_forward()
    {
        var (_, _, _, ep) = Fixtures();
        var b = new BeatTensor(BeatIntent.WalkToward, 0.6, 0.0);
        var keys = CameraGrammarKernel.Derive(b, ep);
        keys[^1].Y.Should().BeGreaterThan(keys[0].Y);
    }

    [Fact]
    public void CameraGrammar_fight_stance_orbits()
    {
        var (_, _, _, ep) = Fixtures();
        var b = new BeatTensor(BeatIntent.FightStance, 0.8, 0.0);
        var keys = CameraGrammarKernel.Derive(b, ep);
        keys.Select(k => k.X).Distinct().Should().HaveCountGreaterThan(1);
    }

    [Fact]
    public void CameraGrammar_different_intents_yield_different_paths()
    {
        var (_, _, _, ep) = Fixtures();
        var a = CameraGrammarKernel.Derive(new BeatTensor(BeatIntent.StandWitness, 0.5, 0.0), ep);
        var c = CameraGrammarKernel.Derive(new BeatTensor(BeatIntent.WalkToward,   0.5, 0.0), ep);
        CameraGrammarKernel.CanonicalJson(a).Should().NotBe(CameraGrammarKernel.CanonicalJson(c));
    }

    [Fact]
    public void PerformancePlan_mint_signs_and_verifies()
    {
        var (k, cp, kr, ep) = Fixtures();
        var (node, _, _) = PerformancePlan.Mint(k, cp, kr, ep,
            new BeatTensor(BeatIntent.WalkToward, 0.6, 0.1), 99, D, E, N);
        PcduSigner.Verify(node, E, N).Should().BeTrue();
        node.Kind.Should().Be(PcduKind.Performance);
        node.ParentIds.Length.Should().Be(2);
        node.ParentIds.Should().Contain(k.NodeId);
        node.ParentIds.Should().Contain(kr.NodeId);
        node.PayloadCanonical.Should().Contain(PerformancePlan.SchemaTag);
        node.PayloadCanonical.Should().Contain("\"intent\":\"WalkToward\"");
    }

    [Fact]
    public void PerformancePlan_replay_byte_identical()
    {
        var (k, cp, kr, ep) = Fixtures();
        var beat = new BeatTensor(BeatIntent.FightStance, 0.7, 0.3);
        var (a, _, _) = PerformancePlan.Mint(k, cp, kr, ep, beat, 99, D, E, N);
        var (b, _, _) = PerformancePlan.Mint(k, cp, kr, ep, beat, 99, D, E, N);
        a.NodeId.Should().Be(b.NodeId);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void PerformancePlan_differs_per_beat()
    {
        var (k, cp, kr, ep) = Fixtures();
        var (a, _, _) = PerformancePlan.Mint(k, cp, kr, ep,
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0), 99, D, E, N);
        var (b, _, _) = PerformancePlan.Mint(k, cp, kr, ep,
            new BeatTensor(BeatIntent.FightStance, 0.5, 0.0), 99, D, E, N);
        a.NodeId.Should().NotBe(b.NodeId);
    }

    [Fact]
    public void PerformancePlan_rejects_wrong_parent_kinds()
    {
        var (k, cp, kr, ep) = Fixtures();
        // Swap: kr (World) as character parent.
        System.Action act = () => PerformancePlan.Mint(kr, cp, kr, ep,
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0), 99, D, E, N);
        act.Should().Throw<System.ArgumentException>();
    }

    [Fact]
    public void Tamper_on_performance_payload_breaks_verify()
    {
        var (k, cp, kr, ep) = Fixtures();
        var (node, _, _) = PerformancePlan.Mint(k, cp, kr, ep,
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0), 99, D, E, N);
        var tampered = node with { PayloadCanonical = node.PayloadCanonical.Replace("WalkToward", "FightStance") };
        PcduSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void KurukshetraScene_emitter_byte_identical()
    {
        var (_, cp, _, ep) = Fixtures();
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.6, 0.0);
        var walk = WalkCycleKernel.Derive(cp, beat, 11);
        var cam = CameraGrammarKernel.Derive(beat, ep);
        var a = KurukshetraSceneEmitter.Emit(cp, 7, ep, 42, walk, cam, "./x.blend", "./x.png");
        var b = KurukshetraSceneEmitter.Emit(cp, 7, ep, 42, walk, cam, "./x.blend", "./x.png");
        a.Should().Be(b);
    }

    [Fact]
    public void KurukshetraScene_emitter_contains_environment_and_character_marks()
    {
        var (_, cp, _, ep) = Fixtures();
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.6, 0.0);
        var walk = WalkCycleKernel.Derive(cp, beat, 11);
        var cam = CameraGrammarKernel.Derive(beat, ep);
        var s = KurukshetraSceneEmitter.Emit(cp, 7, ep, 42, walk, cam, "./x.blend", "./x.png");
        s.Should().Contain("create_grid(bm");          // env
        s.Should().Contain("HumanoidMesh");            // character
        s.Should().Contain("Humanoid_Armature");       // character armature
        s.Should().Contain("PerfCam");                 // camera
        s.Should().Contain("hide_render = True");      // sky dome hidden
        s.Should().Contain("render.render");           // render call
    }
}
