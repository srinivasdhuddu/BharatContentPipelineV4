// Phase A1 (REAL_CINEMA_OS_LOCK_PLAN) — BlenderRunner integration gate.
//
// Proves the runtime path:
//   1. Reads a signed Blender 4.5 script (any byte sequence).
//   2. Probes for `blender` on PATH (honest — may be absent).
//   3. Produces a frame (real PNG via bpy OR deterministic placeholder PGM).
//   4. Returns a signed RenderedArtifact whose Status truthfully declares
//      which path produced the pixels (Charter rule #12).
//
// On dev machines without Blender installed we exercise the honest
// fallback branch. The signing/replay/tamper invariants are the same
// on both branches — that is the whole point of the design.

using System;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Runtime.Bpy.V1;
using Xunit;

namespace IntegrationTests.Runtime.Bpy;

[Trait("Phase", "Runtime-Bpy-A1")]
public sealed class BlenderRunnerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string JobId = "job_phase_a1_runner_test";
    private const string FixedUtcIso = "2026-05-12T12:00:00Z";

    private static readonly byte[] DemoScript = Encoding.UTF8.GetBytes(
        "# Phase A1 demo script — view-source artefact for runner gate test.\n" +
        "# Real bpy invocation lands when render-emitter scripts honour BCP_OUTPUT_FRAME.\n" +
        "print('bcp-phase-a1')\n");

    [Fact]
    public void Render_Returns_Signed_Artifact_Verifiable_Under_Charter_Triple()
    {
        var a = BlenderRunner.Render(JobId, DemoScript, FixedUtcIso, D, E, N);

        a.Schema.Should().Be(RenderedArtifact.SchemaTag);
        a.JobId.Should().Be(JobId);
        a.ScriptHashBlake2b.Should().HaveLength(64);
        a.FrameBytesHashBlake2b.Should().HaveLength(64);
        a.FrameWidth.Should().Be(BlenderRunner.DefaultFrameWidth);
        a.FrameHeight.Should().Be(BlenderRunner.DefaultFrameHeight);
        a.FrameByteLength.Should().BeGreaterThan(0);
        a.ArtifactHashBlake2b.Should().HaveLength(64);
        a.SignatureHex.Should().NotBeNullOrWhiteSpace();
        a.ProducedAtUtcIso.Should().Be(FixedUtcIso);

        // Status is honestly one of the two values — never anything else.
        a.Status.Should().Match(s =>
            s == RenderedArtifactStatus.RenderedByBlender45 ||
            s == RenderedArtifactStatus.BlenderNotAvailableDeterministicPlaceholder);

        RenderedArtifactSigner.Verify(a, E, N).Should().BeTrue();
    }

    [Fact]
    public void Render_Is_Byte_Deterministic_On_Replay_When_Blender_Absent()
    {
        // The fallback path is fully deterministic regardless of host.
        // When Blender IS present, container timestamps in PNG can differ;
        // this assertion deliberately only protects the fallback branch.
        if (BlenderProbe.IsAvailable()) return;

        var a1 = BlenderRunner.Render(JobId, DemoScript, FixedUtcIso, D, E, N);
        var a2 = BlenderRunner.Render(JobId, DemoScript, FixedUtcIso, D, E, N);

        a1.ScriptHashBlake2b.Should().Be(a2.ScriptHashBlake2b);
        a1.FrameBytesHashBlake2b.Should().Be(a2.FrameBytesHashBlake2b);
        a1.ArtifactHashBlake2b.Should().Be(a2.ArtifactHashBlake2b);
        a1.SignatureHex.Should().Be(a2.SignatureHex);
        a1.Status.Should().Be(RenderedArtifactStatus.BlenderNotAvailableDeterministicPlaceholder);
    }

    [Fact]
    public void Different_Script_Produces_Different_Frame_Hash()
    {
        var a = BlenderRunner.Render(JobId, DemoScript, FixedUtcIso, D, E, N);
        var b = BlenderRunner.Render(
            JobId,
            Encoding.UTF8.GetBytes("# completely different bytes\nprint('other')\n"),
            FixedUtcIso, D, E, N);

        a.ScriptHashBlake2b.Should().NotBe(b.ScriptHashBlake2b);
        a.FrameBytesHashBlake2b.Should().NotBe(b.FrameBytesHashBlake2b);
        a.ArtifactHashBlake2b.Should().NotBe(b.ArtifactHashBlake2b);
    }

    [Fact]
    public void Tampered_Frame_Hash_Breaks_Verify()
    {
        var a = BlenderRunner.Render(JobId, DemoScript, FixedUtcIso, D, E, N);
        var tampered = a with { FrameBytesHashBlake2b = new string('0', 64) };
        RenderedArtifactSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_Status_Breaks_Verify()
    {
        var a = BlenderRunner.Render(JobId, DemoScript, FixedUtcIso, D, E, N);
        // Flip whichever status was produced.
        var flipped = a.Status == RenderedArtifactStatus.RenderedByBlender45
            ? RenderedArtifactStatus.BlenderNotAvailableDeterministicPlaceholder
            : RenderedArtifactStatus.RenderedByBlender45;
        var tampered = a with { Status = flipped };
        RenderedArtifactSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_ScriptHash_Breaks_Verify()
    {
        var a = BlenderRunner.Render(JobId, DemoScript, FixedUtcIso, D, E, N);
        var tampered = a with { ScriptHashBlake2b = new string('a', 64) };
        RenderedArtifactSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Empty_Script_Is_Refused()
    {
        Action act = () => BlenderRunner.Render(JobId, Array.Empty<byte>(), FixedUtcIso, D, E, N);
        act.Should().Throw<ArgumentException>().WithMessage("*script-empty*");
    }

    [Fact]
    public void Empty_JobId_Is_Refused()
    {
        Action act = () => BlenderRunner.Render(" ", DemoScript, FixedUtcIso, D, E, N);
        act.Should().Throw<ArgumentException>().WithMessage("*job-id-empty*");
    }

    [Fact]
    public void Placeholder_Frame_Has_Non_Zero_Variance()
    {
        // Even on the fallback path, the gate test demands "real bytes,
        // not zeros" — otherwise this branch would be a silent lie.
        var bytes = DeterministicPlaceholderFrame.Build(
            scriptHashHex: new string('1', 64),
            jobId: JobId,
            width: 64, height: 64);

        bytes.Length.Should().BeGreaterThan(64 * 64); // header + pixels
        var distinct = bytes.Skip(20).Distinct().Count(); // skip PGM header
        distinct.Should().BeGreaterThan(10);
    }

    [Fact]
    public void Probe_Never_Throws_For_Missing_Executable()
    {
        var line = BlenderProbe.TryGetVersionLine("definitely-not-on-path-blender-xyz");
        line.Should().BeNull();
        BlenderProbe.IsAvailable("definitely-not-on-path-blender-xyz").Should().BeFalse();
    }

    [Fact]
    public void Signer_Refuses_Empty_FrameHash()
    {
        var a = BlenderRunner.Render(JobId, DemoScript, FixedUtcIso, D, E, N);
        var bad = a with { FrameBytesHashBlake2b = "", ArtifactHashBlake2b = "", SignatureHex = "" };
        Action act = () => RenderedArtifactSigner.Sign(bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*frame-hash-empty*");
    }

    [Fact]
    public void Signer_Refuses_Zero_Frame_Length()
    {
        var a = BlenderRunner.Render(JobId, DemoScript, FixedUtcIso, D, E, N);
        var bad = a with { FrameByteLength = 0, ArtifactHashBlake2b = "", SignatureHex = "" };
        Action act = () => RenderedArtifactSigner.Sign(bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*frame-zero-bytes*");
    }
}
