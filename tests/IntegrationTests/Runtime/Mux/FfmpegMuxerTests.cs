// Phase A4 (REAL_CINEMA_OS_LOCK_PLAN) — mux gate.

using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Runtime.Mux.V1;
using SharedLibrary.Intelligence.Runtime.Tts.V1;
using Xunit;

namespace IntegrationTests.Runtime.MuxV1;

[Trait("Phase", "Runtime-Mux-A4")]
public sealed class FfmpegMuxerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string JobId = "job_phase_a4_mux_test";
    private const string FixedUtcIso = "2026-05-12T12:00:00Z";

    private static IReadOnlyList<byte[]> SyntheticFrames(int count, string tag)
    {
        var list = new List<byte[]>(count);
        for (int i = 0; i < count; i++)
        {
            // 8-byte deterministic blob per frame — enough to hash.
            var b = new byte[8];
            for (int k = 0; k < 8; k++) b[k] = (byte)((i * 31 + k * 7 + tag.Length) & 0xFF);
            list.Add(b);
        }
        return list;
    }

    private static byte[] SyntheticPcm(int sampleCount)
    {
        var pcm = new byte[sampleCount * 2];
        for (int i = 0; i < sampleCount; i++)
        {
            short s = (short)((i * 173) & 0xFFFF);
            pcm[i * 2] = (byte)(s & 0xFF);
            pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
        }
        return pcm;
    }

    [Fact]
    public void Mux_With_No_Ffmpeg_Falls_Back_Honestly_And_Signs()
    {
        var frames = SyntheticFrames(12, "a");
        var pcm = SyntheticPcm(22050);
        var art = FfmpegMuxer.Mux(JobId, "clip-1", frames, pcm,
            framesPerSecond: 24, frameWidth: 1280, frameHeight: 720,
            sampleRateHz: 22050, fixedUtcIso: FixedUtcIso, d: D, eExp: E, n: N);

        art.Schema.Should().Be(VideoArtifact.SchemaTag);
        art.Status.Should().Be(VideoArtifactStatus.FfmpegNotAvailableDeterministicPlaceholder);
        art.FrameCount.Should().Be(12);
        art.FrameHashesBlake2b.Length.Should().Be(12);
        art.AudioByteLength.Should().Be(22050 * 2);
        art.ContainerByteLength.Should().BeGreaterThan(0);
        art.ContainerBytesHashBlake2b.Should().HaveLength(64);
        art.ArtifactHashBlake2b.Should().HaveLength(64);
        VideoArtifactSigner.Verify(art, E, N).Should().BeTrue();
    }

    [Fact]
    public void Mux_Is_Deterministic_On_Replay()
    {
        var frames = SyntheticFrames(8, "rep");
        var pcm = SyntheticPcm(10000);
        var a = FfmpegMuxer.Mux(JobId, "clip-rep", frames, pcm, 24, 640, 480, 22050, FixedUtcIso, D, E, N);
        var b = FfmpegMuxer.Mux(JobId, "clip-rep", frames, pcm, 24, 640, 480, 22050, FixedUtcIso, D, E, N);
        a.ArtifactHashBlake2b.Should().Be(b.ArtifactHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.ContainerBytesHashBlake2b.Should().Be(b.ContainerBytesHashBlake2b);
    }

    [Fact]
    public void Different_Frames_Produce_Different_Container_Hash()
    {
        var pcm = SyntheticPcm(2000);
        var a = FfmpegMuxer.Mux(JobId, "c-a", SyntheticFrames(4, "x"), pcm, 24, 320, 240, 22050, FixedUtcIso, D, E, N);
        var b = FfmpegMuxer.Mux(JobId, "c-b", SyntheticFrames(4, "y"), pcm, 24, 320, 240, 22050, FixedUtcIso, D, E, N);
        a.ContainerBytesHashBlake2b.Should().NotBe(b.ContainerBytesHashBlake2b);
        a.ArtifactHashBlake2b.Should().NotBe(b.ArtifactHashBlake2b);
    }

    [Fact]
    public void Tampered_Frame_Hash_Breaks_Verify()
    {
        var art = FfmpegMuxer.Mux(JobId, "clip-t", SyntheticFrames(3, "t"), SyntheticPcm(1000),
            24, 320, 240, 22050, FixedUtcIso, D, E, N);
        var bad = art.FrameHashesBlake2b.SetItem(0, new string('A', 64));
        var tampered = art with { FrameHashesBlake2b = bad };
        VideoArtifactSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_Container_Hash_Breaks_Verify()
    {
        var art = FfmpegMuxer.Mux(JobId, "clip-tc", SyntheticFrames(3, "u"), SyntheticPcm(1000),
            24, 320, 240, 22050, FixedUtcIso, D, E, N);
        var tampered = art with { ContainerBytesHashBlake2b = new string('B', 64) };
        VideoArtifactSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Signer_Refuses_Frame_Count_Mismatch()
    {
        var art = FfmpegMuxer.Mux(JobId, "clip-x", SyntheticFrames(3, "u"), SyntheticPcm(1000),
            24, 320, 240, 22050, FixedUtcIso, D, E, N);
        var bad = art with { FrameCount = 99, ArtifactHashBlake2b = "", SignatureHex = "" };
        System.Action act = () => VideoArtifactSigner.Sign(bad, D, E, N);
        act.Should().Throw<System.InvalidOperationException>().WithMessage("*frame-hash-count-mismatch*");
    }

    [Fact]
    public void FfmpegProbe_Reports_Honestly_On_Missing_Binary()
    {
        FfmpegProbe.TryGetVersionLine("ffmpeg-definitely-does-not-exist-xyz").Should().BeNull();
        FfmpegProbe.IsAvailable("ffmpeg-definitely-does-not-exist-xyz").Should().BeFalse();
    }

    [Fact]
    public void Mux_Refuses_Empty_Frame_Bytes_At_Index()
    {
        var frames = new List<byte[]> { new byte[] { 1, 2 }, System.Array.Empty<byte>() };
        var pcm = SyntheticPcm(100);
        System.Action act = () => FfmpegMuxer.Mux(JobId, "clip-e", frames, pcm,
            24, 320, 240, 22050, FixedUtcIso, D, E, N);
        act.Should().Throw<System.ArgumentException>().WithMessage("*frame-empty-at:1*");
    }

    [Fact]
    public void Mux_Refuses_Odd_Pcm_Byte_Length()
    {
        var frames = SyntheticFrames(2, "o");
        var pcm = new byte[5];
        System.Action act = () => FfmpegMuxer.Mux(JobId, "clip-o", frames, pcm,
            24, 320, 240, 22050, FixedUtcIso, D, E, N);
        act.Should().Throw<System.ArgumentException>().WithMessage("*pcm-bytes-not-even*");
    }

    [Fact]
    public void DurationMillis_Matches_Frame_Math()
    {
        var art = FfmpegMuxer.Mux(JobId, "clip-d", SyntheticFrames(48, "d"), SyntheticPcm(1000),
            24, 320, 240, 22050, FixedUtcIso, D, E, N);
        art.DurationMillis.Should().Be(2000);
    }

    [Fact]
    public void End_To_End_Speech_To_Video_Pipeline_Produces_Signed_Artifact()
    {
        // Wire-through A3 → A4: synthesise speech, mux frames + PCM into video.
        var (speech, pcm) = PiperRunner.SynthesiseWithPcm(
            JobId, "speech-e2e", "Phase A four end to end.",
            "v1", "en-US", FixedUtcIso, D, E, N);
        // 24 frames for 1 second of video; PCM is longer — `-shortest` would clip in real ffmpeg.
        var frames = SyntheticFrames(24, "e2e");
        var art = FfmpegMuxer.Mux(JobId, "clip-e2e", frames, pcm,
            framesPerSecond: 24, frameWidth: 1280, frameHeight: 720,
            sampleRateHz: speech.SampleRateHz, fixedUtcIso: FixedUtcIso, d: D, eExp: E, n: N);
        art.AudioBytesHashBlake2b.Should().Be(speech.AudioBytesHashBlake2b);
        VideoArtifactSigner.Verify(art, E, N).Should().BeTrue();
    }
}
