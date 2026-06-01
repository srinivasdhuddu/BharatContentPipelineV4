// Phase A end-to-end smoke gate tests. Asserts DoD #2: a 5-second clip
// at >=24 fps produced from A1+A2+A3+A4+A5, byte-deterministic except
// container timestamps (which ffmpeg-fallback path eliminates entirely).

using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Runtime.Asset.V1;
using SharedLibrary.Intelligence.Runtime.Mux.V1;
using SharedLibrary.Intelligence.Runtime.Smoke.V1;
using SharedLibrary.Intelligence.Runtime.Tts.V1;
using Xunit;

namespace IntegrationTests.Runtime.SmokeV1;

[Trait("Phase", "Runtime-Smoke-A")]
public sealed class PhaseAEndToEndSmokeTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string JobId = "job_phase_a_smoke_test";
    private const string FixedUtcIso = "2026-05-12T12:00:00Z";
    private const string Text = "Brother this is the Phase A end to end smoke line.";

    [Fact]
    public void Smoke_Produces_Five_Seconds_At_TwentyFour_Fps()
    {
        var r = PhaseAEndToEndSmoke.Run(JobId, Text, FixedUtcIso, D, E, N);
        r.Bundle.DurationSeconds.Should().Be(5);
        r.Bundle.FramesPerSecond.Should().Be(24);
        r.Bundle.FrameCount.Should().Be(120);
        r.FrameBytes.Length.Should().Be(120);
        r.FrameHashes.Length.Should().Be(120);
    }

    [Fact]
    public void Bundle_Verifies_And_All_Five_Leg_Hashes_Are_Bound()
    {
        var r = PhaseAEndToEndSmoke.Run(JobId, Text, FixedUtcIso, D, E, N);
        PhaseASmokeBundleSigner.Verify(r.Bundle, E, N).Should().BeTrue();

        // A5 leg
        r.Bundle.AssetLibraryAssetCount.Should().Be(7);
        r.Bundle.AssetLibraryManifestHash.Should().Be(r.AssetManifest.ManifestHashBlake2b);
        r.Bundle.AssetLibraryMerkleRoot.Should().Be(r.AssetManifest.AssetsMerkleRootBlake2b);

        // A3 leg
        r.Bundle.SpeechClipHash.Should().Be(r.Speech.ClipHashBlake2b);
        r.Bundle.SpeechAudioBytesHash.Should().Be(r.Speech.AudioBytesHashBlake2b);
        SpeechClipSigner.Verify(r.Speech, E, N).Should().BeTrue();

        // A2 leg
        r.Bundle.LipSyncClipHash.Should().Be(r.LipSync.ClipHashBlake2b);

        // A1 leg
        var recomputed = PhaseAEndToEndSmoke.ComputeFramesMerkle(r.FrameHashes);
        r.Bundle.FramesMerkleRootBlake2b.Should().Be(recomputed);

        // A4 leg
        r.Bundle.VideoArtifactHash.Should().Be(r.Video.ArtifactHashBlake2b);
        r.Bundle.VideoContainerHash.Should().Be(r.Video.ContainerBytesHashBlake2b);
        VideoArtifactSigner.Verify(r.Video, E, N).Should().BeTrue();
    }

    [Fact]
    public void Smoke_Is_Byte_Deterministic_On_Replay()
    {
        var a = PhaseAEndToEndSmoke.Run(JobId, Text, FixedUtcIso, D, E, N);
        var b = PhaseAEndToEndSmoke.Run(JobId, Text, FixedUtcIso, D, E, N);
        a.Bundle.BundleHashBlake2b.Should().Be(b.Bundle.BundleHashBlake2b);
        a.Bundle.SignatureHex.Should().Be(b.Bundle.SignatureHex);
        a.Bundle.FramesMerkleRootBlake2b.Should().Be(b.Bundle.FramesMerkleRootBlake2b);
        a.Bundle.VideoContainerHash.Should().Be(b.Bundle.VideoContainerHash);
    }

    [Fact]
    public void Audio_Bytes_Cross_Leg_Match_Speech_To_Video()
    {
        var r = PhaseAEndToEndSmoke.Run(JobId, Text, FixedUtcIso, D, E, N);
        r.Video.AudioBytesHashBlake2b.Should().Be(r.Speech.AudioBytesHashBlake2b);
    }

    [Fact]
    public void Different_JobId_Changes_Bundle_Hash()
    {
        var a = PhaseAEndToEndSmoke.Run(JobId, Text, FixedUtcIso, D, E, N);
        var b = PhaseAEndToEndSmoke.Run("job_other", Text, FixedUtcIso, D, E, N);
        a.Bundle.BundleHashBlake2b.Should().NotBe(b.Bundle.BundleHashBlake2b);
    }

    [Fact]
    public void Tampered_Frame_Merkle_Breaks_Bundle_Verify()
    {
        var r = PhaseAEndToEndSmoke.Run(JobId, Text, FixedUtcIso, D, E, N);
        var tampered = r.Bundle with { FramesMerkleRootBlake2b = new string('0', 64) };
        PhaseASmokeBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Frame_Hashes_Are_All_Distinct()
    {
        var r = PhaseAEndToEndSmoke.Run(JobId, Text, FixedUtcIso, D, E, N);
        r.FrameHashes.Distinct().Count().Should().Be(r.FrameHashes.Length);
    }

    [Fact]
    public void Asset_Loader_Was_Exercised_For_Protagonist_And_Battlefield()
    {
        // Smoke is expected to call AssetLoader.Load for these two IDs.
        // We reassert here that they exist in the manifest the smoke produced.
        var r = PhaseAEndToEndSmoke.Run(JobId, Text, FixedUtcIso, D, E, N);
        r.AssetManifest.Assets.Select(a => a.AssetId).Should()
            .Contain(new[] { "char-protagonist", "env-battlefield" });
    }
}
