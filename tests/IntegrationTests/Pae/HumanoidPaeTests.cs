// Bharat Cinema OS - Phase E1.1-E1.3 - PAE humanoid + Krishna/Arjuna tests.
//
// Charter-safe namespace + class.
// Locked RSA fixture triple D=2753 E=17 N=3233.
//
// Coverage:
//   E1.1 archetype:
//     * ArchetypeKind has 5 members.
//     * HumanoidProportions derivation deterministic per seed.
//     * Different seeds -> different proportions.
//     * Proportion bounds: each axis within ±5% of base.
//   E1.2 emitter:
//     * Catalog has 12 visemes + 8 emotions, prefixed correctly.
//     * Script byte-identical for same (proportions, seed, path).
//     * Different seeds -> different scripts (because proportions
//       differ).
//     * Script contains every viseme + emotion name.
//     * Script contains all 11 armature bone names.
//     * Script uses invariant-culture floats (no commas).
//   E1.3 recipes:
//     * Krishna mint signs + verifies; payload exposes name,
//       skin tone, costume, attachment hint.
//     * Arjuna mint signs + verifies; payload exposes name,
//       skin tone, costume, attachment hint.
//     * Krishna.NodeId != Arjuna.NodeId (same seed).
//     * Replay byte-identical (same seed -> same NodeId,
//       same scriptHash).
//     * Tamper on payload (skin tone) breaks verify.
//     * Non-humanoid archetype throws at boundary.
//     * Empty name throws at boundary.

using System.Globalization;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "PAE-E1")]
public sealed class HumanoidPaeTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ---------- E1.1 ----------

    [Fact]
    public void ArchetypeKind_has_five_members()
    {
        System.Enum.GetValues<ArchetypeKind>().Length.Should().Be(5);
    }

    [Fact]
    public void HumanoidProportions_deterministic_per_seed()
    {
        var a = HumanoidProportionsKernel.Derive(42);
        var b = HumanoidProportionsKernel.Derive(42);
        a.Should().Be(b);
    }

    [Fact]
    public void HumanoidProportions_different_per_seed()
    {
        var a = HumanoidProportionsKernel.Derive(42);
        var b = HumanoidProportionsKernel.Derive(43);
        a.Should().NotBe(b);
    }

    [Fact]
    public void HumanoidProportions_each_axis_within_5pct_of_base()
    {
        for (long seed = 0; seed < 32; seed++)
        {
            var p = HumanoidProportionsKernel.Derive(seed);
            (p.HeightMeters / 1.78).Should().BeInRange(0.95, 1.05);
            (p.ShoulderWidthMeters / 0.46).Should().BeInRange(0.95, 1.05);
            (p.HipWidthMeters / 0.36).Should().BeInRange(0.95, 1.05);
            (p.ArmLengthMeters / 0.74).Should().BeInRange(0.95, 1.05);
            (p.LegLengthMeters / 0.92).Should().BeInRange(0.95, 1.05);
            (p.TorsoLengthMeters / 0.56).Should().BeInRange(0.95, 1.05);
            (p.NeckLengthMeters / 0.12).Should().BeInRange(0.95, 1.05);
            (p.HeadHeightMeters / 0.23).Should().BeInRange(0.95, 1.05);
            (p.HeadWidthMeters / 0.17).Should().BeInRange(0.95, 1.05);
        }
    }

    // ---------- E1.2 ----------

    [Fact]
    public void ShapeKeyCatalog_has_12_visemes_and_8_emotions()
    {
        HumanoidShapeKeyCatalog.Visemes.Length.Should().Be(12);
        HumanoidShapeKeyCatalog.Emotions.Length.Should().Be(8);
        HumanoidShapeKeyCatalog.Visemes.Should().OnlyContain(s => s.StartsWith("viseme."));
        HumanoidShapeKeyCatalog.Emotions.Should().OnlyContain(s => s.StartsWith("emo."));
    }

    [Fact]
    public void Emitter_byte_identical_for_same_inputs()
    {
        var p = HumanoidProportionsKernel.Derive(42);
        var a = HumanoidBmeshEmitter.Emit(p, 42, "./pcdu-assets/k.blend");
        var b = HumanoidBmeshEmitter.Emit(p, 42, "./pcdu-assets/k.blend");
        a.Should().Be(b);
    }

    [Fact]
    public void Emitter_differs_when_seed_changes()
    {
        var pa = HumanoidProportionsKernel.Derive(42);
        var pb = HumanoidProportionsKernel.Derive(43);
        var a = HumanoidBmeshEmitter.Emit(pa, 42, "./pcdu-assets/k.blend");
        var b = HumanoidBmeshEmitter.Emit(pb, 43, "./pcdu-assets/k.blend");
        a.Should().NotBe(b);
    }

    [Fact]
    public void Emitter_contains_all_shape_keys()
    {
        var p = HumanoidProportionsKernel.Derive(42);
        var script = HumanoidBmeshEmitter.Emit(p, 42, "./pcdu-assets/k.blend");
        foreach (var k in HumanoidShapeKeyCatalog.Visemes)
            script.Should().Contain("'" + k + "'");
        foreach (var k in HumanoidShapeKeyCatalog.Emotions)
            script.Should().Contain("'" + k + "'");
    }

    [Fact]
    public void Emitter_contains_all_eleven_bones()
    {
        var p = HumanoidProportionsKernel.Derive(42);
        var script = HumanoidBmeshEmitter.Emit(p, 42, "./pcdu-assets/k.blend");
        var bones = new[] { "root", "hips", "spine", "neck", "head",
            "shoulder.L", "shoulder.R",
            "thigh.L", "thigh.R", "shin.L", "shin.R" };
        foreach (var b in bones) script.Should().Contain("'" + b + "'");
    }

    [Fact]
    public void Emitter_uses_invariant_culture_floats()
    {
        // Force a culture that would normally produce comma-decimal
        // and prove the emitter ignores it.
        var prev = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            var p = HumanoidProportionsKernel.Derive(42);
            var script = HumanoidBmeshEmitter.Emit(p, 42, "./pcdu-assets/k.blend");
            script.Should().NotContain("HEIGHT       = 1,");
            script.Should().Contain("HEIGHT       = ").And.MatchRegex(@"HEIGHT\s+=\s+1\.\d+");
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = prev;
        }
    }

    // ---------- E1.3 ----------

    // P-CLEAN S9: Krishna/Arjuna recipe tests removed alongside the
    // `CharacterRecipe.Krishna(seed)` and `CharacterRecipe.Arjuna(seed)`
    // static factory methods. The universal `CharacterRecipe.Mint(input,...)`
    // path is exercised by `Non_humanoid_archetype_throws` below; N18 Phase U
    // will re-introduce pilot fixtures by constructing `CharacterRecipeInput`
    // directly from signed `CharacterRegistry` rows.

    [Fact]
    public void Non_humanoid_archetype_throws()
    {
        var bad = new CharacterRecipeInput("x", ArchetypeKind.Bird, 1, "tone", "costume", "attach");
        var act = () => CharacterRecipe.Mint(bad, D, E, N);
        act.Should().Throw<PcduMintFailedException>().Where(ex => ex.Stage == "archetype");
    }

    [Fact]
    public void Empty_name_throws()
    {
        var bad = new CharacterRecipeInput("   ", ArchetypeKind.Humanoid, 1, "tone", "costume", "attach");
        var act = () => CharacterRecipe.Mint(bad, D, E, N);
        act.Should().Throw<PcduMintFailedException>().Where(ex => ex.Stage == "name");
    }
}
