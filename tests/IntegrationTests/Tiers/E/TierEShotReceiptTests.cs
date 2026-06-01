// E5.H5 — Tier-E shot assembler (KAN).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Music.V1.Mix;
using SharedLibrary.Intelligence.Music.V1.Motif;
using SharedLibrary.Intelligence.Music.V1.Orchestrator;
using SharedLibrary.Intelligence.Music.V1.Receipt;
using SharedLibrary.Intelligence.Music.V1.Stem;
using SharedLibrary.Intelligence.Tiers.A.V1.Voice;
using SharedLibrary.Intelligence.Tiers.E.V1.Rig;
using SharedLibrary.Intelligence.Tiers.E.V1.Scene;
using SharedLibrary.Intelligence.Tiers.E.V1.Shot;
using Xunit;

namespace IntegrationTests.Tiers.E;

[Trait("Phase", "Real-H5")]
public sealed class TierEShotReceiptTests
{
    private const int FrameCount = 4;
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierESceneRequest SignedScene(long seed = 73L) => TierESceneRequestSigner.Sign(new TierESceneRequest(
        Schema: TierESceneRequest.SchemaTag,
        ShotId: "e13_s01", SceneId: $"scene-{seed}", Seed: seed,
        RendererTag: "blender-cycles-4.x",
        WidthPx: 64, HeightPx: 64, FrameCount: FrameCount, FrameRate: 24,
        SampleCount: 64, MaxBounces: 8,
        RequestHashBlake2b: "", SignatureHex: ""), D, E, N);

    private static ImmutableArray<TierELight> ThreeLights() => ImmutableArray.Create(
        new TierELight(0, "key",   1_000_000L, 1_500_000L,  500_000L, 65535, 60000, 50000, 1_000_000L),
        new TierELight(1, "fill", -1_000_000L,   500_000L,  500_000L, 50000, 50000, 50000,   500_000L),
        new TierELight(2, "rim",          0L,   500_000L, -1_000_000L, 20000, 30000, 65535,   250_000L));

    private static TierECameraRig Camera() =>
        new(0L, 1_000_000L, 5_000_000L, 0L, 0L, 0L, 35_000_000L);

    private static TierEHdriEnv Hdri() => new("studio_2k", 0, 0);

    private static TierERigReceipt SignedRig(TierESceneRequest scene) =>
        TierERigReceiptSigner.Sign(
            TierERigReceiptSigner.Assemble(scene, "e13_s01", ThreeLights(), Camera(), Hdri(), E, N),
            D, E, N);

    private static ImmutableArray<TierEFrameReceipt> SignedFrames(TierESceneRequest scene)
    {
        var producer = new FixtureTierEFrameProducer();
        var builder = ImmutableArray.CreateBuilder<TierEFrameReceipt>(FrameCount);
        for (int i = 0; i < FrameCount; i++)
            builder.Add(producer.Produce(scene, i, D, E, N).SignedReceipt);
        return builder.ToImmutable();
    }

    private static TierAVoiceReceipt SignedVoice()
    {
        var req = TierAVoiceRequestSigner.Sign(new TierAVoiceRequest(
            TierAVoiceRequest.SchemaTag, "e13_s01", "namaste",
            "hi-IN", "indic-tts-female", 7L, 8000, "", ""), D, E, N);
        return new FixtureTierAVoiceProducer().Produce(req, D, E, N).SignedReceipt;
    }

    private static MusicCompositionReceipt SignedMusic()
    {
        var motif = MotifIdentitySigner.Sign(new MotifIdentity(
            MotifIdentity.SchemaTag, "krishna-flute-e5", "fixture",
            "yaman", "teen-taal", "devotional", "tier-e-shot",
            "owned-ip.midi.v1", "Sa|Re|Ga|Ma|Pa|Dha|Ni|Sa", "", ""), D, E, N);
        var arr = MotifArrangementSigner.Sign(
            ProceduralOrchestrator.Arrange(motif, E, N, 13L, 110, 2, 4), D, E, N);
        var stems = StemRenderer.Render(arr, E, N, 8000);
        var stemReceipt = StemRenderReceiptSigner.Sign(StemRenderReceiptSigner.Assemble(arr, stems), D, E, N);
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
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var voice = SignedVoice();
        var music = SignedMusic();
        var shot = TierEShotReceiptSigner.Sign(
            TierEShotReceiptSigner.Assemble("e13_s01", scene, rig, frames, voice, music, E, N), D, E, N);
        TierEShotReceiptSigner.Verify(shot, E, N).Should().BeTrue();
        shot.Schema.Should().Be(TierEShotReceipt.SchemaTag);
        shot.SceneRequestHashBlake2b.Should().Be(scene.RequestHashBlake2b);
        shot.RigReceiptHashBlake2b.Should().Be(rig.ReceiptHashBlake2b);
        shot.FrameCount.Should().Be(FrameCount);
        shot.FramesMerkleHashBlake2b.Should().Be(TierEShotReceiptSigner.ComputeFramesMerkle(frames));
        shot.VoiceReceiptHashBlake2b.Should().Be(voice.ReceiptHashBlake2b);
        shot.MusicCompositionReceiptHashBlake2b.Should().Be(music.ReceiptHashBlake2b);
    }

    [Fact]
    public void Refuses_Unsigned_Scene_Request()
    {
        var scene = SignedScene() with { SceneId = "tampered" };
        var rig = SignedRig(SignedScene());
        var frames = SignedFrames(SignedScene());
        Action act = () => TierEShotReceiptSigner.Assemble("x", scene, rig, frames, SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.e.real.shot.sign|scene-request-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Rig()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene) with { ShotId = "tampered" };
        Action act = () => TierEShotReceiptSigner.Assemble("x", scene, rig, SignedFrames(scene), SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.e.real.shot.sign|rig-unsigned");
    }

    [Fact]
    public void Refuses_Scene_Rig_Mismatch()
    {
        var sceneA = SignedScene(seed: 1L);
        var sceneB = SignedScene(seed: 2L);
        var rigForB = SignedRig(sceneB);
        Action act = () => TierEShotReceiptSigner.Assemble("x", sceneA, rigForB, SignedFrames(sceneA), SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.e.real.shot.sign|scene-rig-mismatch");
    }

    [Fact]
    public void Refuses_Default_Or_Empty_Or_Mismatch_Frames_Count()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        Action def = () => TierEShotReceiptSigner.Assemble("x", scene, rig, default, SignedVoice(), SignedMusic(), E, N);
        def.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.shot.sign|frames-default");
        Action empty = () => TierEShotReceiptSigner.Assemble("x", scene, rig, ImmutableArray<TierEFrameReceipt>.Empty, SignedVoice(), SignedMusic(), E, N);
        empty.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.shot.sign|frames-empty");
        var oneFrame = ImmutableArray.Create(SignedFrames(scene)[0]);
        Action count = () => TierEShotReceiptSigner.Assemble("x", scene, rig, oneFrame, SignedVoice(), SignedMusic(), E, N);
        count.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.shot.sign|frames-count-mismatch");
    }

    [Fact]
    public void Refuses_Unsigned_Frame()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var tampered = frames.SetItem(2, frames[2] with { RendererTag = "tampered" });
        Action act = () => TierEShotReceiptSigner.Assemble("x", scene, rig, tampered, SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.shot.sign|frame-unsigned");
    }

    [Fact]
    public void Refuses_Frame_Scene_Mismatch()
    {
        var sceneA = SignedScene(seed: 1L);
        var sceneB = SignedScene(seed: 2L);
        var rigA = SignedRig(sceneA);
        var framesB = SignedFrames(sceneB);
        Action act = () => TierEShotReceiptSigner.Assemble("x", sceneA, rigA, framesB, SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.shot.sign|frame-scene-mismatch");
    }

    [Fact]
    public void Refuses_Frame_Index_Non_Sequential()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var reordered = frames.SetItem(1, frames[2]).SetItem(2, frames[1]);
        Action act = () => TierEShotReceiptSigner.Assemble("x", scene, rig, reordered, SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.shot.sign|frame-index-non-sequential");
    }

    [Fact]
    public void Refuses_Unsigned_Voice()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var voice = SignedVoice() with { VoiceTag = "tampered" };
        Action act = () => TierEShotReceiptSigner.Assemble("x", scene, rig, frames, voice, SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.shot.sign|voice-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Music()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var music = SignedMusic() with { MotifId = "tampered" };
        Action act = () => TierEShotReceiptSigner.Assemble("x", scene, rig, frames, SignedVoice(), music, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.shot.sign|music-unsigned");
    }

    [Fact]
    public void Different_ShotId_Yields_Different_Receipt_Hash()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var voice = SignedVoice();
        var music = SignedMusic();
        var a = TierEShotReceiptSigner.Sign(TierEShotReceiptSigner.Assemble("s01", scene, rig, frames, voice, music, E, N), D, E, N);
        var b = TierEShotReceiptSigner.Sign(TierEShotReceiptSigner.Assemble("s02", scene, rig, frames, voice, music, E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }
}
