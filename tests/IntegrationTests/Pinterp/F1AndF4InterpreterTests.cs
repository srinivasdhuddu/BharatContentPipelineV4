// Bharat Cinema OS - Phase E5.1 + E5.2 - Interpreter emitter tests.

using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.Pinterp.V1;
using SharedLibrary.Intelligence.Pperf.V1;
using Xunit;

namespace IntegrationTests.Pinterp;

[Trait("Phase", "PINTERP-E5")]
public sealed class F1AndF4InterpreterTests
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
    public void F1_emitter_byte_identical()
    {
        var (cp, ep, w, c) = Stuff();
        var a = F1FullThreeDMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        var b = F1FullThreeDMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        a.Should().Be(b);
    }

    [Fact]
    public void F1_emitter_contains_png_sequence_markers()
    {
        var (cp, ep, w, c) = Stuff();
        var s = F1FullThreeDMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        s.Should().Contain("file_format = 'PNG'");
        s.Should().Contain("frame_start");
        s.Should().Contain("frame_end");
        s.Should().Contain("render.render(animation=True)");
        s.Should().Contain("BLENDER_EEVEE");
        s.Should().Contain("frame_");
    }

    [Fact]
    public void F4_emitter_byte_identical()
    {
        var (cp, ep, w, c) = Stuff();
        var a = F4NprMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        var b = F4NprMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        a.Should().Be(b);
    }

    [Fact]
    public void F4_emitter_uses_workbench_engine_and_material_assignment()
    {
        var (cp, ep, w, c) = Stuff();
        var s = F4NprMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        s.Should().Contain("BLENDER_WORKBENCH");
        s.Should().Contain("NprCharacter");
        s.Should().Contain("NprGround");
        s.Should().Contain("NprHill");
        s.Should().Contain("NprDust");
        s.Should().Contain("file_format = 'PNG'");
        s.Should().Contain("render.render(animation=True)");
    }

    [Fact]
    public void F1_and_F4_emit_different_scripts_from_same_inputs()
    {
        var (cp, ep, w, c) = Stuff();
        var f1 = F1FullThreeDMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        var f4 = F4NprMp4Emitter.Emit(cp, 7, ep, 42, w, c, "./x.blend", "./seq");
        f1.Should().NotBe(f4);
    }

    [Fact]
    public void F1_format_tag_is_F1()
    {
        F1FullThreeDMp4Emitter.FormatTag.Should().Be("F1");
    }

    [Fact]
    public void F4_format_tag_is_F4()
    {
        F4NprMp4Emitter.FormatTag.Should().Be("F4");
    }
}
