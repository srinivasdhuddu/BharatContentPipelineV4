// Bharat Cinema OS - Phase E5.4 + E6.2 - F18/F25 interpreter tests.

using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.Pinterp.V1;
using SharedLibrary.Intelligence.Pperf.V1;
using Xunit;

namespace IntegrationTests.Pinterp;

[Trait("Phase", "PINTERP-E6")]
public sealed class F18AndF25InterpreterTests
{
    private static (HumanoidProportions cp, BattlefieldProportions ep,
                    System.Collections.Generic.IReadOnlyList<WalkCycleFrame> w,
                    System.Collections.Generic.IReadOnlyList<CameraKeyframe> c) Stuff()
    {
        var cp = HumanoidProportionsKernel.Derive(7);
        var ep = BattlefieldProportionsKernel.Derive(42);
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.6, 0.0);
        var w = WalkCycleKernel.Derive(cp, beat, 11);
        var c = CameraGrammarKernel.Derive(beat, ep);
        return (cp, ep, w, c);
    }

    [Fact]
    public void F18_emitter_byte_identical()
    {
        var (cp, ep, w, c) = Stuff();
        var a = F18ToonStylisedMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        var b = F18ToonStylisedMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        a.Should().Be(b);
    }

    [Fact]
    public void F18_uses_toon_palette_and_workbench()
    {
        var (cp, ep, w, c) = Stuff();
        var s = F18ToonStylisedMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        s.Should().Contain("BLENDER_WORKBENCH");
        s.Should().Contain("ToonCharacter");
        s.Should().Contain("ToonGround");
        s.Should().Contain("ToonHill");
        s.Should().Contain("ToonDust");
        s.Should().Contain("file_format = 'PNG'");
        s.Should().Contain("render.render(animation=True)");
    }

    [Fact]
    public void F25_emitter_byte_identical()
    {
        var (cp, ep, w, c) = Stuff();
        var a = F25ChildImaginationMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        var b = F25ChildImaginationMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        a.Should().Be(b);
    }

    [Fact]
    public void F25_uses_child_palette_and_workbench()
    {
        var (cp, ep, w, c) = Stuff();
        var s = F25ChildImaginationMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        s.Should().Contain("BLENDER_WORKBENCH");
        s.Should().Contain("ChildCharacter");
        s.Should().Contain("ChildGround");
        s.Should().Contain("ChildHill");
        s.Should().Contain("ChildDust");
        s.Should().Contain("file_format = 'PNG'");
        s.Should().Contain("render.render(animation=True)");
    }

    [Fact]
    public void All_four_formats_emit_pairwise_distinct_scripts()
    {
        var (cp, ep, w, c) = Stuff();
        var f1  = F1FullThreeDMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        var f4  = F4NprMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        var f18 = F18ToonStylisedMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        var f25 = F25ChildImaginationMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        f1.Should().NotBe(f4);
        f1.Should().NotBe(f18);
        f1.Should().NotBe(f25);
        f4.Should().NotBe(f18);
        f4.Should().NotBe(f25);
        f18.Should().NotBe(f25);
    }

    [Fact]
    public void F18_format_tag_is_F18()  => F18ToonStylisedMp4Emitter.FormatTag.Should().Be("F18");

    [Fact]
    public void F25_format_tag_is_F25() => F25ChildImaginationMp4Emitter.FormatTag.Should().Be("F25");
}
