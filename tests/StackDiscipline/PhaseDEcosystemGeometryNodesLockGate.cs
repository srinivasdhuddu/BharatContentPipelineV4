// Bharat Cinema OS - Phase D6 - Geometry-Nodes ecosystem lock gate.
//
// Pins the deterministic CONTRACT of:
//
//   - SharedLibrary.Intelligence.Pae.V1.EcosystemPatchSpec
//     (signed receipt for one ecosystem patch — schema tag,
//     hash-and-sign roundtrip, tamper refusal); and
//   - SharedLibrary.Intelligence.Pae.V1.EcosystemPatchSpecAssembler
//     (assembler+signer — kind whitelist, item-count math,
//     namespaced refusals); and
//   - SharedLibrary.Intelligence.Pae.V1.EcosystemGeometryNodesEmitter
//     (bpy script writer producing a frozen Geometry-Nodes graph
//     per kind: Forest, Water, Fire, Cloth — refusing unsigned
//     specs at the door).
//
// Falsifying tests:
//
//   - Ns + schema pinned; KnownKinds == {Cloth, Fire, Forest, Water};
//   - Assemble→Sign→Verify roundtrip; bytes ↔ spec binding;
//   - ItemCount == max(1, round(W*D*density)); ItemCount > 0 always;
//   - 6 malformed-arg refusals with namespaced reason
//     (empty kind, unknown kind, NaN/Inf/sub-min/over-max width,
//      sub-min/over-max depth, sub-min density);
//   - Tamper refusal on every signed axis;
//   - Byte-identical emitter output across calls; emitter refuses
//     unsigned spec with namespaced reason;
//   - Each of the four kinds emits a distinct script (containing
//     kind-specific GN node-types: Cone for Forest, ShadeSmooth
//     for Water, DistributePointsInVolume for Fire, Subdivision
//     Surface for Cloth);
//   - ScriptTag + reason-trace pinned in emitter output.
//
// Env flag = "RUN_PHASE_D_ECOSYSTEM_LOCK".
// Reason-trace Ns = "phase-d.gn-ecosystem.lock".

namespace StackDiscipline.PhaseD;

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

public sealed class PhaseDEcosystemGeometryNodesLockGate
{
    public const string Ns      = "phase-d.gn-ecosystem.lock";
    public const string EnvFlag = "RUN_PHASE_D_ECOSYSTEM_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // Frozen witness fixtures.
    private const string Kind     = "Forest";
    private const double Width    = 8.0;
    private const double Depth    = 6.0;
    private const double Density  = 1.5;
    private const long   Seed     = 4242L;
    private const string BlendOut = "/tmp/bcp/d6/eco.blend";
    private const string PngOut   = "/tmp/bcp/d6/eco.png";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static EcosystemPatchSpec SignedSpec(string kind = Kind)
    {
        var raw = EcosystemPatchSpecAssembler.Assemble(kind, Width, Depth, Density, Seed);
        return EcosystemPatchSpecAssembler.Sign(raw, D, E, N);
    }

    // -------------------- G-PHD6-1 : Ns + schema + kinds ----------
    [Fact]
    public void G_PHD6_1_namespaces_schema_and_kinds_pinned()
    {
        if (!Active) return;
        EcosystemPatchSpecAssembler.Ns.Should().Be("rcos.pae.gn.ecosystem");
        EcosystemGeometryNodesEmitter.Ns.Should().Be("rcos.pae.gn.ecosystem");
        EcosystemGeometryNodesEmitter.ScriptTag.Should().Be("rcos.pae.gn.ecosystem.v1");
        EcosystemPatchSpec.SchemaTag.Should().Be("rcos.pae.gn.ecosystem.v1");
        EcosystemPatchSpecAssembler.KnownKinds.Should().Equal("Cloth", "Fire", "Forest", "Water");
    }

    // -------------------- G-PHD6-2 : ItemCount math + sign+verify -
    [Fact]
    public void G_PHD6_2_item_count_math_and_sign_verify_roundtrip()
    {
        if (!Active) return;
        var spec = SignedSpec();
        int expected = Math.Max(1, (int)Math.Round(Width * Depth * Density, MidpointRounding.AwayFromZero));
        spec.ItemCount.Should().Be(expected);
        spec.ItemCount.Should().BeGreaterThan(0);
        spec.SpecHashBlake2b.Should().NotBeNullOrEmpty();
        spec.SignatureHex.Should().NotBeNullOrEmpty();
        EcosystemPatchSpecAssembler.Verify(spec, E, N).Should().BeTrue();
    }

    // -------------------- G-PHD6-3 : byte-identical assemble ------
    [Fact]
    public void G_PHD6_3_assemble_is_byte_identical_for_same_inputs()
    {
        if (!Active) return;
        var a = SignedSpec();
        var b = SignedSpec();
        a.Should().Be(b);
        a.SpecHashBlake2b.Should().Be(b.SpecHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    // -------------------- G-PHD6-4 : malformed args refused -------
    [Fact]
    public void G_PHD6_4_malformed_arguments_refused_with_namespaced_reason()
    {
        if (!Active) return;
        Action emptyKind = () => EcosystemPatchSpecAssembler.Assemble("",         Width, Depth, Density, Seed);
        Action unknown   = () => EcosystemPatchSpecAssembler.Assemble("Plasma",   Width, Depth, Density, Seed);
        Action wZero     = () => EcosystemPatchSpecAssembler.Assemble(Kind,       0.0,   Depth, Density, Seed);
        Action wNaN      = () => EcosystemPatchSpecAssembler.Assemble(Kind, double.NaN,  Depth, Density, Seed);
        Action dHuge     = () => EcosystemPatchSpecAssembler.Assemble(Kind, Width, 1e9,  Density, Seed);
        Action density0  = () => EcosystemPatchSpecAssembler.Assemble(Kind, Width, Depth, 0.0,    Seed);

        emptyKind.Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.gn.ecosystem*kind-tag-empty*");
        unknown  .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.gn.ecosystem*unknown-kind*Plasma*");
        wZero    .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.gn.ecosystem*area-width-out-of-range*");
        wNaN     .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.gn.ecosystem*area-width-out-of-range*");
        dHuge    .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.gn.ecosystem*area-depth-out-of-range*");
        density0 .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.gn.ecosystem*density-out-of-range*");
    }

    // -------------------- G-PHD6-5 : tamper refusal ---------------
    [Fact]
    public void G_PHD6_5_tamper_refusal_on_every_signed_axis()
    {
        if (!Active) return;
        var s = SignedSpec();
        EcosystemPatchSpecAssembler.Verify(s with { Kind              = "Water"      }, E, N).Should().BeFalse();
        EcosystemPatchSpecAssembler.Verify(s with { AreaWidthMeters   = Width + 0.001}, E, N).Should().BeFalse();
        EcosystemPatchSpecAssembler.Verify(s with { AreaDepthMeters   = Depth + 0.001}, E, N).Should().BeFalse();
        EcosystemPatchSpecAssembler.Verify(s with { DensityPerSqMeter = Density + 0.001}, E, N).Should().BeFalse();
        EcosystemPatchSpecAssembler.Verify(s with { Seed              = Seed + 1     }, E, N).Should().BeFalse();
        EcosystemPatchSpecAssembler.Verify(s with { ItemCount         = s.ItemCount + 1}, E, N).Should().BeFalse();
        EcosystemPatchSpecAssembler.Verify(s with { Schema            = "rcos.pae.gn.ecosystem.v2"}, E, N).Should().BeFalse();
        EcosystemPatchSpecAssembler.Verify(s with { SignatureHex      = ""           }, E, N).Should().BeFalse();
    }

    // -------------------- G-PHD6-6 : emitter refuses unsigned -----
    [Fact]
    public void G_PHD6_6_emitter_refuses_unsigned_spec_with_namespaced_reason()
    {
        if (!Active) return;
        var unsigned = EcosystemPatchSpecAssembler.Assemble(Kind, Width, Depth, Density, Seed);
        Action act = () => EcosystemGeometryNodesEmitter.Emit(unsigned, BlendOut, PngOut, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage($"*{EcosystemGeometryNodesEmitter.Ns}*spec-signature-invalid*");
    }

    // -------------------- G-PHD6-7 : emitter byte-identical -------
    [Fact]
    public void G_PHD6_7_emitter_produces_byte_identical_script_across_calls()
    {
        if (!Active) return;
        var s = SignedSpec();
        var a = EcosystemGeometryNodesEmitter.Emit(s, BlendOut, PngOut, E, N);
        var b = EcosystemGeometryNodesEmitter.Emit(s, BlendOut, PngOut, E, N);
        a.Should().Equal(b);
        a.Length.Should().BeGreaterThan(0);
    }

    // -------------------- G-PHD6-8 : 4 kinds emit distinct graphs -
    [Fact]
    public void G_PHD6_8_each_kind_emits_a_distinct_geometry_nodes_graph()
    {
        if (!Active) return;
        var forest = Encoding.UTF8.GetString(EcosystemGeometryNodesEmitter.Emit(SignedSpec("Forest"), BlendOut, PngOut, E, N));
        var water  = Encoding.UTF8.GetString(EcosystemGeometryNodesEmitter.Emit(SignedSpec("Water"),  BlendOut, PngOut, E, N));
        var fire   = Encoding.UTF8.GetString(EcosystemGeometryNodesEmitter.Emit(SignedSpec("Fire"),   BlendOut, PngOut, E, N));
        var cloth  = Encoding.UTF8.GetString(EcosystemGeometryNodesEmitter.Emit(SignedSpec("Cloth"),  BlendOut, PngOut, E, N));

        forest.Should().Contain("BCP_GN_Forest").And.Contain("GeometryNodeMeshCone").And.Contain("GeometryNodeInstanceOnPoints");
        water .Should().Contain("BCP_GN_Water").And.Contain("GeometryNodeSetShadeSmooth").And.Contain("GeometryNodeSetPosition");
        fire  .Should().Contain("BCP_GN_Fire").And.Contain("GeometryNodeDistributePointsInVolume");
        cloth .Should().Contain("BCP_GN_Cloth").And.Contain("GeometryNodeSubdivisionSurface");

        new[] { forest, water, fire, cloth }.Distinct().Count().Should().Be(4);
    }

    // -------------------- G-PHD6-9 : ScriptTag + Ns echoed --------
    [Fact]
    public void G_PHD6_9_emitter_output_echoes_ScriptTag_and_Ns_in_header()
    {
        if (!Active) return;
        var s = SignedSpec();
        var script = Encoding.UTF8.GetString(EcosystemGeometryNodesEmitter.Emit(s, BlendOut, PngOut, E, N));
        script.Should().Contain("# Ns: rcos.pae.gn.ecosystem");
        script.Should().Contain("# ScriptTag: rcos.pae.gn.ecosystem.v1");
        script.Should().Contain("# SpecSchema: rcos.pae.gn.ecosystem.v1");
        script.Should().Contain("# Kind: Forest");
        script.Should().Contain("# Seed: 4242");
        script.Should().Contain("BLENDER_EEVEE_NEXT");
        script.Should().Contain("bpy.ops.render.render(write_still=True)");
    }

    // -------------------- G-PHD6-10 : emitter malformed-arg gate --
    [Fact]
    public void G_PHD6_10_emitter_refuses_malformed_arguments_with_namespaced_reason()
    {
        if (!Active) return;
        var s = SignedSpec();
        Action emptyBlend = () => EcosystemGeometryNodesEmitter.Emit(s, "",      PngOut, E, N);
        Action emptyPng   = () => EcosystemGeometryNodesEmitter.Emit(s, BlendOut, "",    E, N);
        Action zeroRes    = () => EcosystemGeometryNodesEmitter.Emit(s, BlendOut, PngOut, E, N, resW: 0);
        Action badFps     = () => EcosystemGeometryNodesEmitter.Emit(s, BlendOut, PngOut, E, N, fps: 999);

        emptyBlend.Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.gn.ecosystem*blend-path-empty*");
        emptyPng  .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.gn.ecosystem*png-path-empty*");
        zeroRes   .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.gn.ecosystem*resolution-non-positive*");
        badFps    .Should().Throw<InvalidOperationException>().WithMessage("*rcos.pae.gn.ecosystem*fps-out-of-range*");
    }
}
