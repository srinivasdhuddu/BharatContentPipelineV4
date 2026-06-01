// Bharat Cinema OS - Phase D7 - Procedural shader VFX lock gate.
//
// Pins the deterministic CONTRACT of:
//
//   - SharedLibrary.Intelligence.Pae.V1.ShaderVfxPatchSpec
//     (signed receipt for one shader-VFX patch — schema tag,
//     hash-and-sign roundtrip, tamper refusal); and
//   - SharedLibrary.Intelligence.Pae.V1.ShaderVfxPatchSpecAssembler
//     (assembler+signer — kind whitelist, intensity+hue range,
//     namespaced refusals); and
//   - SharedLibrary.Intelligence.Pae.V1.ShaderVfxNodegroupEmitter
//     (bpy script writer producing a frozen Eevee-Next shader
//     nodegroup per kind: Aura, Caustics, Glow, Smoke — refusing
//     unsigned specs at the door).
//
// Falsifying tests:
//
//   - Ns + schema pinned; KnownKinds == {Aura, Caustics, Glow, Smoke};
//   - Assemble→Sign→Verify roundtrip; bytes ↔ spec binding;
//   - 4 malformed-arg refusals with namespaced reason
//     (empty kind, unknown kind, sub-min intensity, NaN hue);
//   - Tamper refusal on every signed axis;
//   - Byte-identical emitter output across calls; emitter refuses
//     unsigned spec with namespaced reason;
//   - Each of the four kinds emits a distinct script (containing
//     kind-specific shader node-types: Fresnel for Aura, WaveTexture
//     for Caustics, LayerWeight for Glow, Principled Volume for Smoke);
//   - ScriptTag + reason-trace pinned in emitter output.
//
// Env flag = "RUN_PHASE_D_SHADER_VFX_LOCK".
// Reason-trace Ns = "phase-d.shader-vfx.lock".

namespace StackDiscipline.PhaseD;

using System;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

public sealed class PhaseDShaderVfxLockGate
{
    public const string Ns      = "phase-d.shader-vfx.lock";
    public const string EnvFlag = "RUN_PHASE_D_SHADER_VFX_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // Frozen witness fixtures.
    private const string Kind      = "Aura";
    private const double Intensity = 2.5;
    private const double Hue       = 210.0;
    private const long   Seed      = 4242L;
    private const string BlendOut  = "/tmp/bcp/d7/vfx.blend";
    private const string PngOut    = "/tmp/bcp/d7/vfx.png";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static ShaderVfxPatchSpec SignedSpec(string kind = Kind)
    {
        var raw = ShaderVfxPatchSpecAssembler.Assemble(kind, Intensity, Hue, Seed);
        return ShaderVfxPatchSpecAssembler.Sign(raw, D, E, N);
    }

    // -------------------- G-PHD7-1 : Ns + schema + kinds ----------
    [Fact]
    public void G_PHD7_1_namespaces_schema_and_kinds_pinned()
    {
        if (!Active) return;
        ShaderVfxPatchSpecAssembler.Ns.Should().Be("rcos.pae.shader.vfx");
        ShaderVfxNodegroupEmitter.Ns.Should().Be("rcos.pae.shader.vfx");
        ShaderVfxNodegroupEmitter.ScriptTag.Should().Be("rcos.pae.shader.vfx.v1");
        ShaderVfxPatchSpec.SchemaTag.Should().Be("rcos.pae.shader.vfx.v1");
        ShaderVfxPatchSpecAssembler.KnownKinds.Should().Equal("Aura", "Caustics", "Glow", "Smoke");
    }

    // -------------------- G-PHD7-2 : sign+verify roundtrip --------
    [Fact]
    public void G_PHD7_2_sign_verify_roundtrip_holds()
    {
        if (!Active) return;
        var spec = SignedSpec();
        spec.Schema.Should().Be("rcos.pae.shader.vfx.v1");
        spec.Kind.Should().Be(Kind);
        spec.IntensityScalar.Should().Be(Intensity);
        spec.HueDegrees.Should().Be(Hue);
        spec.Seed.Should().Be(Seed);
        spec.SpecHashBlake2b.Should().NotBeNullOrEmpty();
        spec.SignatureHex.Should().NotBeNullOrEmpty();
        ShaderVfxPatchSpecAssembler.Verify(spec, E, N).Should().BeTrue();
    }

    // -------------------- G-PHD7-3 : byte-identical assemble ------
    [Fact]
    public void G_PHD7_3_assemble_is_byte_identical_for_same_inputs()
    {
        if (!Active) return;
        var a = SignedSpec();
        var b = SignedSpec();
        a.Should().Be(b);
        a.SpecHashBlake2b.Should().Be(b.SpecHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    // -------------------- G-PHD7-4 : malformed args refused -------
    [Fact]
    public void G_PHD7_4_malformed_arguments_refused_with_namespaced_reason()
    {
        if (!Active) return;
        Action emptyKind = () => ShaderVfxPatchSpecAssembler.Assemble("",        Intensity, Hue, Seed);
        Action unknown   = () => ShaderVfxPatchSpecAssembler.Assemble("Plasma",  Intensity, Hue, Seed);
        Action intZero   = () => ShaderVfxPatchSpecAssembler.Assemble(Kind,      0.0,       Hue, Seed);
        Action intHuge   = () => ShaderVfxPatchSpecAssembler.Assemble(Kind,      1000.0,    Hue, Seed);
        Action hueNaN    = () => ShaderVfxPatchSpecAssembler.Assemble(Kind,      Intensity, double.NaN, Seed);
        Action hueOver   = () => ShaderVfxPatchSpecAssembler.Assemble(Kind,      Intensity, 360.0,      Seed);

        emptyKind.Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.shader.vfx*kind-tag-empty*");
        unknown  .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.shader.vfx*unknown-kind*Plasma*");
        intZero  .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.shader.vfx*intensity-out-of-range*");
        intHuge  .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.shader.vfx*intensity-out-of-range*");
        hueNaN   .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.shader.vfx*hue-out-of-range*");
        hueOver  .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.shader.vfx*hue-out-of-range*");
    }

    // -------------------- G-PHD7-5 : tamper refusal ---------------
    [Fact]
    public void G_PHD7_5_tamper_refusal_on_every_signed_axis()
    {
        if (!Active) return;
        var s = SignedSpec();
        ShaderVfxPatchSpecAssembler.Verify(s with { Kind            = "Glow"        }, E, N).Should().BeFalse();
        ShaderVfxPatchSpecAssembler.Verify(s with { IntensityScalar = Intensity + 0.001 }, E, N).Should().BeFalse();
        ShaderVfxPatchSpecAssembler.Verify(s with { HueDegrees      = Hue + 0.001   }, E, N).Should().BeFalse();
        ShaderVfxPatchSpecAssembler.Verify(s with { Seed            = Seed + 1      }, E, N).Should().BeFalse();
        ShaderVfxPatchSpecAssembler.Verify(s with { Schema          = "rcos.pae.shader.vfx.v2" }, E, N).Should().BeFalse();
        ShaderVfxPatchSpecAssembler.Verify(s with { SignatureHex    = ""            }, E, N).Should().BeFalse();
        ShaderVfxPatchSpecAssembler.Verify(s with { SpecHashBlake2b = ""            }, E, N).Should().BeFalse();
    }

    // -------------------- G-PHD7-6 : emitter refuses unsigned -----
    [Fact]
    public void G_PHD7_6_emitter_refuses_unsigned_spec_with_namespaced_reason()
    {
        if (!Active) return;
        var unsigned = ShaderVfxPatchSpecAssembler.Assemble(Kind, Intensity, Hue, Seed);
        Action act = () => ShaderVfxNodegroupEmitter.Emit(unsigned, BlendOut, PngOut, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage($"*{ShaderVfxNodegroupEmitter.Ns}*spec-signature-invalid*");
    }

    // -------------------- G-PHD7-7 : emitter byte-identical -------
    [Fact]
    public void G_PHD7_7_emitter_produces_byte_identical_script_across_calls()
    {
        if (!Active) return;
        var s = SignedSpec();
        var a = ShaderVfxNodegroupEmitter.Emit(s, BlendOut, PngOut, E, N);
        var b = ShaderVfxNodegroupEmitter.Emit(s, BlendOut, PngOut, E, N);
        a.Should().Equal(b);
        a.Length.Should().BeGreaterThan(0);
    }

    // -------------------- G-PHD7-8 : 4 kinds emit distinct graphs -
    [Fact]
    public void G_PHD7_8_each_kind_emits_a_distinct_shader_graph()
    {
        if (!Active) return;
        var aura     = Encoding.UTF8.GetString(ShaderVfxNodegroupEmitter.Emit(SignedSpec("Aura"),     BlendOut, PngOut, E, N));
        var caustics = Encoding.UTF8.GetString(ShaderVfxNodegroupEmitter.Emit(SignedSpec("Caustics"), BlendOut, PngOut, E, N));
        var glow     = Encoding.UTF8.GetString(ShaderVfxNodegroupEmitter.Emit(SignedSpec("Glow"),     BlendOut, PngOut, E, N));
        var smoke    = Encoding.UTF8.GetString(ShaderVfxNodegroupEmitter.Emit(SignedSpec("Smoke"),    BlendOut, PngOut, E, N));

        aura    .Should().Contain("BCP_VFX_Aura")    .And.Contain("ShaderNodeFresnel")        .And.Contain("ShaderNodeEmission");
        caustics.Should().Contain("BCP_VFX_Caustics").And.Contain("ShaderNodeTexWave")        .And.Contain("ShaderNodeEmission");
        glow    .Should().Contain("BCP_VFX_Glow")    .And.Contain("ShaderNodeLayerWeight")    .And.Contain("ShaderNodeEmission");
        smoke   .Should().Contain("BCP_VFX_Smoke")   .And.Contain("ShaderNodePrincipledVolume").And.Contain("ShaderNodeTexNoise");

        new[] { aura, caustics, glow, smoke }.Distinct().Count().Should().Be(4);
    }

    // -------------------- G-PHD7-9 : ScriptTag + Ns echoed --------
    [Fact]
    public void G_PHD7_9_emitter_output_echoes_ScriptTag_and_Ns_in_header()
    {
        if (!Active) return;
        var s = SignedSpec();
        var script = Encoding.UTF8.GetString(ShaderVfxNodegroupEmitter.Emit(s, BlendOut, PngOut, E, N));
        script.Should().Contain("# Ns: rcos.pae.shader.vfx");
        script.Should().Contain("# ScriptTag: rcos.pae.shader.vfx.v1");
        script.Should().Contain("# SpecSchema: rcos.pae.shader.vfx.v1");
        script.Should().Contain("# Kind: Aura");
        script.Should().Contain("# Seed: 4242");
        script.Should().Contain("BLENDER_EEVEE_NEXT");
        script.Should().Contain("bpy.ops.render.render(write_still=True)");
    }

    // -------------------- G-PHD7-10 : emitter malformed-arg gate --
    [Fact]
    public void G_PHD7_10_emitter_refuses_malformed_arguments_with_namespaced_reason()
    {
        if (!Active) return;
        var s = SignedSpec();
        Action emptyBlend = () => ShaderVfxNodegroupEmitter.Emit(s, "",       PngOut, E, N);
        Action emptyPng   = () => ShaderVfxNodegroupEmitter.Emit(s, BlendOut, "",     E, N);
        Action zeroRes    = () => ShaderVfxNodegroupEmitter.Emit(s, BlendOut, PngOut, E, N, resW: 0);
        Action badFps     = () => ShaderVfxNodegroupEmitter.Emit(s, BlendOut, PngOut, E, N, fps: 999);

        emptyBlend.Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.shader.vfx*blend-path-empty*");
        emptyPng  .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.shader.vfx*png-path-empty*");
        zeroRes   .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.shader.vfx*resolution-non-positive*");
        badFps    .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.shader.vfx*fps-out-of-range*");
    }
}
