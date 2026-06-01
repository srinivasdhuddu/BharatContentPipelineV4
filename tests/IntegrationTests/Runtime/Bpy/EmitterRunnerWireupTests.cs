// Phase A1 — End-to-end: real KAN-351 + KAN-355 emitters → BlenderRunner.
//
// Proves the wiring closes the gap: the emitters now embed the
// BCP_OUTPUT_FRAME-aware `write_frame_if_requested()` function, and
// BlenderRunner consumes the bytes, either invoking real bpy (when
// Blender is on PATH) or honestly falling back to the deterministic
// placeholder. Either branch yields a signed RenderedArtifact whose
// ScriptHashBlake2b == the emitter's own hash — proof of byte identity.

using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.RenderPath.V1;
using SharedLibrary.Intelligence.Runtime.Bpy.V1;
using SharedLibrary.Intelligence.WorldSynthesis.V1;
using Xunit;

namespace IntegrationTests.Runtime.Bpy;

[Trait("Phase", "Runtime-Bpy-A1-Wireup")]
public sealed class EmitterRunnerWireupTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-12T12:00:00Z";

    [Fact]
    public void RenderPath_Script_Carries_BcpOutputFrame_Marker()
    {
        var bundle = RealtimeRenderPathPlanner.Plan(
            "job_wireup_renderpath", "kurukshetra", "S001",
            WorldScaleTier.Epic, "hero_arjuna", D, E, N);
        var bytes = EeveeRenderScriptEmitter.Emit(bundle);
        var py = System.Text.Encoding.UTF8.GetString(bytes);

        py.Should().Contain("BCP_OUTPUT_FRAME");
        py.Should().Contain("write_frame_if_requested()");
        py.Should().Contain("bpy.ops.render.render(write_still=True)");
        py.Should().Contain("BCP_FRAME_WIDTH");
        py.Should().Contain("BCP_FRAME_HEIGHT");
    }

    [Fact]
    public void World_Script_Carries_BcpOutputFrame_Marker()
    {
        var bundle = KurukshetraWorldSynthesizer.Synthesise("job_wireup_world", new string('1', 64), WorldScaleTier.Epic, D, E, N);
        var bytes = GeometryNodesScriptEmitter.Emit(bundle);
        var py = System.Text.Encoding.UTF8.GetString(bytes);

        py.Should().Contain("BCP_OUTPUT_FRAME");
        py.Should().Contain("write_frame_if_requested()");
        py.Should().Contain("bpy.ops.render.render(write_still=True)");
    }

    [Fact]
    public void Runner_Consumes_RenderPath_Emitter_Bytes_And_Signs()
    {
        var bundle = RealtimeRenderPathPlanner.Plan(
            "job_wireup_runner_rp", "kurukshetra", "S001",
            WorldScaleTier.Epic, "hero_arjuna", D, E, N);
        var bytes = EeveeRenderScriptEmitter.Emit(bundle);

        var artifact = BlenderRunner.Render(
            jobId: bundle.JobId,
            scriptBytes: bytes,
            fixedUtcIso: FixedUtcIso,
            d: D, eExp: E, n: N);

        // The runner's recorded script hash MUST equal the emitter's hash —
        // proves no bytes were mutated between emit and run.
        artifact.ScriptHashBlake2b.Should().Be(EeveeRenderScriptEmitter.Hash(bytes));
        RenderedArtifactSigner.Verify(artifact, E, N).Should().BeTrue();
    }

    [Fact]
    public void Runner_Consumes_World_Emitter_Bytes_And_Signs()
    {
        var bundle = KurukshetraWorldSynthesizer.Synthesise("job_wireup_runner_world", new string('2', 64), WorldScaleTier.Epic, D, E, N);
        var bytes = GeometryNodesScriptEmitter.Emit(bundle);

        var artifact = BlenderRunner.Render(
            jobId: bundle.JobId,
            scriptBytes: bytes,
            fixedUtcIso: FixedUtcIso,
            d: D, eExp: E, n: N);

        artifact.ScriptHashBlake2b.Should().Be(GeometryNodesScriptEmitter.Hash(bytes));
        RenderedArtifactSigner.Verify(artifact, E, N).Should().BeTrue();
    }
}
