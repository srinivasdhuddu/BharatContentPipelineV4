// E2.B5 — Tier-B shot assembler (KAN-236).

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Music.V1.Mix;
using SharedLibrary.Intelligence.Music.V1.Motif;
using SharedLibrary.Intelligence.Music.V1.Orchestrator;
using SharedLibrary.Intelligence.Music.V1.Receipt;
using SharedLibrary.Intelligence.Music.V1.Stem;
using SharedLibrary.Intelligence.Tiers.A.V1.Voice;
using SharedLibrary.Intelligence.Tiers.B.V1.Camera;
using SharedLibrary.Intelligence.Tiers.B.V1.Depth;
using SharedLibrary.Intelligence.Tiers.B.V1.Shot;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Tiers.B;

[Trait("Phase", "Real-B5")]
public sealed class TierBShotReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierBDepthReceipt SignedDepth(long seed = 41L)
    {
        var req = TierBDepthRequestSigner.Sign(new TierBDepthRequest(
            TierBDepthRequest.SchemaTag, "t05_s01",
            Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes($"src:{seed}"), 32).Digest),
            "midas-v3.1-small", 32, 32, seed, "", ""), D, E, N);
        var producer = new FixtureTierBDepthProducer();
        return producer.Produce(req, D, E, N).SignedReceipt;
    }

    private static ImmutableArray<TierBPlane> ThreePlanes() => ImmutableArray.Create(
        new TierBPlane(0, 0, 21000, -800_000L),
        new TierBPlane(1, 21001, 43000, 0L),
        new TierBPlane(2, 43001, 65535, 800_000L));

    private static ImmutableArray<TierBCameraKeyframe> Keyframes() => ImmutableArray.Create(
        new TierBCameraKeyframe(0, 0, 0, 0, 0, 0, 0),
        new TierBCameraKeyframe(500, 50_000, 0, 0, 5_000, 0, 0),
        new TierBCameraKeyframe(1000, 100_000, 0, 0, 10_000, 0, 0));

    private static TierBMultiPlaneCameraReceipt SignedCamera(TierBDepthReceipt depth, string shotId = "t05_s01")
        => TierBMultiPlaneCameraReceiptSigner.Sign(
            TierBMultiPlaneCameraReceiptSigner.Assemble(depth, shotId, ThreePlanes(), Keyframes(), E, N),
            D, E, N);

    private static TierAVoiceReceipt SignedVoice()
    {
        var req = TierAVoiceRequestSigner.Sign(new TierAVoiceRequest(
            TierAVoiceRequest.SchemaTag, "t05_s01", "namaste",
            "hi-IN", "indic-tts-female", 7L, 8000, "", ""), D, E, N);
        var prod = new FixtureTierAVoiceProducer().Produce(req, D, E, N);
        return prod.SignedReceipt;
    }

    private static MusicCompositionReceipt SignedMusic()
    {
        var motif = MotifIdentitySigner.Sign(new MotifIdentity(
            MotifIdentity.SchemaTag, "krishna-flute-b5", "fixture",
            "yaman", "teen-taal", "devotional", "tier-b-shot",
            "owned-ip.midi.v1", "Sa|Re|Ga|Ma|Pa|Dha|Ni|Sa", "", ""), D, E, N);
        var arr = MotifArrangementSigner.Sign(
            ProceduralOrchestrator.Arrange(motif, E, N, 13L, 110, 2, 4), D, E, N);
        var stems = StemRenderer.Render(arr, E, N, 8000);
        var stemReceipt = StemRenderReceiptSigner.Sign(
            StemRenderReceiptSigner.Assemble(arr, stems), D, E, N);
        var policy = MixPolicySigner.Sign(new MixPolicy(
            MixPolicy.SchemaTag,
            ImmutableArray.Create(
                new StemGain(MotifArrangement.StemLead, 0),
                new StemGain(MotifArrangement.StemPad, -3),
                new StemGain(MotifArrangement.StemPerc, -6),
                new StemGain(MotifArrangement.StemBass, -2)),
            -3, "", ""), D, E, N);
        var mixed = AdaptiveMixer.Mix(stems, policy, E, N);
        return MusicCompositionReceiptSigner.Sign(
            MusicCompositionReceiptSigner.Assemble(motif, arr, stemReceipt, policy, mixed), D, E, N);
    }

    [Fact]
    public void Assemble_Sign_Verify_RoundTrip_Echoes_All_Upstream_Hashes()
    {
        var depth = SignedDepth();
        var cam = SignedCamera(depth);
        var voice = SignedVoice();
        var music = SignedMusic();
        var shot = TierBShotReceiptSigner.Sign(
            TierBShotReceiptSigner.Assemble("t05_s01", depth, cam, voice, music, E, N), D, E, N);
        TierBShotReceiptSigner.Verify(shot, E, N).Should().BeTrue();
        shot.Schema.Should().Be(TierBShotReceipt.SchemaTag);
        shot.DepthReceiptHashBlake2b.Should().Be(depth.ReceiptHashBlake2b);
        shot.CameraReceiptHashBlake2b.Should().Be(cam.ReceiptHashBlake2b);
        shot.VoiceReceiptHashBlake2b.Should().Be(voice.ReceiptHashBlake2b);
        shot.MusicCompositionReceiptHashBlake2b.Should().Be(music.ReceiptHashBlake2b);
    }

    [Fact]
    public void Refuses_Unsigned_Depth()
    {
        var depth = SignedDepth();
        var cam = SignedCamera(depth);
        var voice = SignedVoice();
        var music = SignedMusic();
        var tamperedDepth = depth with { ModelTag = "tampered" };
        Action act = () => TierBShotReceiptSigner.Assemble("x", tamperedDepth, cam, voice, music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.shot.sign|depth-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Camera()
    {
        var depth = SignedDepth();
        var cam = SignedCamera(depth) with { ShotId = "tampered" };
        var voice = SignedVoice();
        var music = SignedMusic();
        Action act = () => TierBShotReceiptSigner.Assemble("x", depth, cam, voice, music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.shot.sign|camera-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Voice()
    {
        var depth = SignedDepth();
        var cam = SignedCamera(depth);
        var voice = SignedVoice() with { VoiceTag = "tampered" };
        var music = SignedMusic();
        Action act = () => TierBShotReceiptSigner.Assemble("x", depth, cam, voice, music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.shot.sign|voice-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Music()
    {
        var depth = SignedDepth();
        var cam = SignedCamera(depth);
        var voice = SignedVoice();
        var music = SignedMusic() with { MotifId = "tampered" };
        Action act = () => TierBShotReceiptSigner.Assemble("x", depth, cam, voice, music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.shot.sign|music-unsigned");
    }

    [Fact]
    public void Refuses_Depth_Camera_Mismatch()
    {
        var depthA = SignedDepth(seed: 1L);
        var depthB = SignedDepth(seed: 2L);
        var camForB = SignedCamera(depthB);
        var voice = SignedVoice();
        var music = SignedMusic();
        Action act = () => TierBShotReceiptSigner.Assemble("x", depthA, camForB, voice, music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.shot.sign|depth-camera-mismatch");
    }

    [Fact]
    public void Different_ShotId_Yields_Different_Receipt_Hash()
    {
        var depth = SignedDepth();
        var cam = SignedCamera(depth);
        var voice = SignedVoice();
        var music = SignedMusic();
        var a = TierBShotReceiptSigner.Sign(TierBShotReceiptSigner.Assemble("s01", depth, cam, voice, music, E, N), D, E, N);
        var b = TierBShotReceiptSigner.Sign(TierBShotReceiptSigner.Assemble("s02", depth, cam, voice, music, E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Tampered_Upstream_Hash_After_Sign_Breaks_Verify()
    {
        var depth = SignedDepth();
        var cam = SignedCamera(depth);
        var voice = SignedVoice();
        var music = SignedMusic();
        var shot = TierBShotReceiptSigner.Sign(
            TierBShotReceiptSigner.Assemble("t05_s01", depth, cam, voice, music, E, N), D, E, N);
        var tampered = shot with { CameraReceiptHashBlake2b = new string('F', 64) };
        TierBShotReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}
