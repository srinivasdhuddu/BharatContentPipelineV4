// Phase D4 - Real Blender humanoid E2E live test.
//
// Excluded from the Vow-11 charter run (FullyQualifiedName contains
// "Live"). Gated on BOTH:
//
//   RUN_REAL_BLENDER=1   - brother explicitly opted into invoking
//                          a real blender subprocess on this host
//   RUN_PHASE_D_E2E=1    - brother explicitly opted into the Phase
//                          D E2E suite specifically
//
// When either env flag is absent, the test silently skips. This is
// the honest contract from the locked plan
// (src/CompletedAlready/_moved/docs/PHASE_D_BLENDER_HUMANOID_LOCK_PLAN.md#D4):
// real Blender on a Blender-equipped box yields a signed
// RenderedArtifact with Status=RenderedByBlender45 and a PNG of the
// ARKit-keyframed PaeHead.

using System;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Runtime.Bpy.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.RenderDispatch.Live;

[Trait("Phase", "Phase-D4-RealBlender-E2E-Live")]
public sealed class PhaseDRealBlenderE2ELiveTests
{
    public const string Ns = "phase-d.real-blender-e2e.live";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string BeatId   = "beat_phd4_live";
    private const string Nativity = "N13Sanskrit";
    private const string FixedUtc = "2026-05-04T12:00:00Z";
    private const long   Seed     = 4242L;

    private static bool LiveEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable("RUN_REAL_BLENDER"),  "1", StringComparison.Ordinal)
     && string.Equals(Environment.GetEnvironmentVariable("RUN_PHASE_D_E2E"),    "1", StringComparison.Ordinal);

    private static string BlenderExe() =>
        Environment.GetEnvironmentVariable("BCP_BLENDER_EXE") ?? "blender";

    [Fact(DisplayName = Ns + " | full ARKit-keyframe driven PNG via real blender (RUN_REAL_BLENDER=1 + RUN_PHASE_D_E2E=1)")]
    public void Real_Blender_Renders_ArkitKeyframed_PaeHead_PNG()
    {
        if (!LiveEnabled()) return; // honest silent skip

        // 1) Build the D3 signed bundle from a small phoneme+emotion mix.
        var phonemes = new[]
        {
            new PhonemeOnset(   0.0, "viseme.rest"),
            new PhonemeOnset( 100.0, "viseme.ai"),
            new PhonemeOnset( 220.0, "viseme.m"),
            new PhonemeOnset( 380.0, "viseme.o"),
            new PhonemeOnset( 510.0, "viseme.i"),
            new PhonemeOnset( 700.0, "viseme.rest"),
        };
        var emotions = new[]
        {
            new EmotionOnset(   0.0, "emo.serenity"),
            new EmotionOnset( 350.0, "emo.awe"),
        };

        var bundle = ArkitBlendshapeKeyframeEmitter.Sign(
            ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, phonemes, emotions),
            D, E, N);

        // 2) Procedural humanoid proportions.
        var proportions = HumanoidProportionsKernel.Derive(Seed);

        // 3) Emit the D4 bpy script bytes.
        var workDir = Path.Combine(Path.GetTempPath(), $"bcp-phd4-live-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workDir);
        var blendPath = Path.Combine(workDir, "phd4.blend").Replace('\\', '/');
        var pngPath   = Path.Combine(workDir, "phd4.png").Replace('\\', '/');

        var scriptBytes = ArkitKeyframeBpyScriptEmitter.Emit(
            bundle, proportions, Seed, blendPath, pngPath, E, N);

        var expectedScriptHash = Convert.ToHexString(Blake2bHash.Hash(scriptBytes, 32).Digest);

        // 4) Drive real Blender (BlenderRunner falls back to placeholder
        //    if Blender is absent, but RUN_REAL_BLENDER=1 means brother
        //    promises Blender is on PATH / BCP_BLENDER_EXE).
        var artifact = BlenderRunner.Render(
            jobId: "phd4-live-" + Guid.NewGuid().ToString("N"),
            scriptBytes: scriptBytes,
            fixedUtcIso: FixedUtc,
            d: D, eExp: E, n: N,
            frameWidth: 512, frameHeight: 512,
            blenderExe: BlenderExe(),
            workDir: workDir,
            blenderTimeoutMs: 10 * 60 * 1000);

        // 5) Signed RenderedArtifact must verify under the charter triple.
        RenderedArtifactSigner.Verify(artifact, E, N).Should().BeTrue(
            Ns + "|artifact-signature-invalid");

        artifact.ScriptHashBlake2b.Should().Be(expectedScriptHash,
            Ns + "|script-hash-mismatch");

        artifact.Status.Should().Be(
            RenderedArtifactStatus.RenderedByBlender45,
            Ns + "|expected-real-blender-render|version=" + artifact.BlenderVersionLine);

        artifact.FrameByteLength.Should().BeGreaterThan(1024L,
            Ns + "|frame-too-small|bytes=" + artifact.FrameByteLength);

        // PNG magic check on the on-disk file produced by Blender via
        // BCP_OUTPUT_FRAME (BlenderRunner sinks it to out.png in workDir).
        var sunkPng = Path.Combine(workDir, "out.png");
        File.Exists(sunkPng).Should().BeTrue(Ns + "|sunk-png-missing|" + sunkPng);
        var firstBytes = new byte[8];
        using (var fs = File.OpenRead(sunkPng))
        {
            fs.Read(firstBytes, 0, 8);
        }
        firstBytes[0].Should().Be(0x89);
        firstBytes[1].Should().Be((byte)'P');
        firstBytes[2].Should().Be((byte)'N');
        firstBytes[3].Should().Be((byte)'G');
    }
}
