// E3.C5 — Tier-C shot assembler (KAN-242).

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
using SharedLibrary.Intelligence.Tiers.C.V1.Rig;
using SharedLibrary.Intelligence.Tiers.C.V1.Scene;
using SharedLibrary.Intelligence.Tiers.C.V1.Shot;
using Xunit;

namespace IntegrationTests.Tiers.C;

[Trait("Phase", "Real-C5")]
public sealed class TierCShotReceiptTests
{
    private const int FrameCount = 4;
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierCSceneRequest SignedScene(long seed = 73L) => TierCSceneRequestSigner.Sign(new TierCSceneRequest(
        Schema: TierCSceneRequest.SchemaTag,
        ShotId: "t07_s01", SceneId: $"scene-{seed}", Seed: seed,
        RendererTag: "blender-eevee-4.x",
        WidthPx: 64, HeightPx: 64, FrameCount: FrameCount, FrameRate: 24,
        RequestHashBlake2b: "", SignatureHex: ""), D, E, N);

    private static ImmutableArray<TierCLight> ThreeLights() => ImmutableArray.Create(
        new TierCLight(0, "key",   1_000_000L, 1_500_000L,  500_000L, 65535, 60000, 50000, 1_000_000L),
        new TierCLight(1, "fill", -1_000_000L,   500_000L,  500_000L, 50000, 50000, 50000,   500_000L),
        new TierCLight(2, "rim",          0L,   500_000L, -1_000_000L, 20000, 30000, 65535,   250_000L));

    private static TierCCameraRig Camera() =>
        new(0L, 1_000_000L, 5_000_000L, 0L, 0L, 0L, 35_000_000L);

    private static TierCRigReceipt SignedRig(TierCSceneRequest scene) =>
        TierCRigReceiptSigner.Sign(
            TierCRigReceiptSigner.Assemble(scene, "t07_s01", ThreeLights(), Camera(), E, N),
            D, E, N);

    private static ImmutableArray<TierCFrameReceipt> SignedFrames(TierCSceneRequest scene)
    {
        var producer = new FixtureTierCFrameProducer();
        var builder = ImmutableArray.CreateBuilder<TierCFrameReceipt>(FrameCount);
        for (int i = 0; i < FrameCount; i++)
            builder.Add(producer.Produce(scene, i, D, E, N).SignedReceipt);
        return builder.ToImmutable();
    }

    private static TierAVoiceReceipt SignedVoice()
    {
        var req = TierAVoiceRequestSigner.Sign(new TierAVoiceRequest(
            TierAVoiceRequest.SchemaTag, "t07_s01", "namaste",
            "hi-IN", "indic-tts-female", 7L, 8000, "", ""), D, E, N);
        return new FixtureTierAVoiceProducer().Produce(req, D, E, N).SignedReceipt;
    }

    private static MusicCompositionReceipt SignedMusic()
    {
        var motif = MotifIdentitySigner.Sign(new MotifIdentity(
            MotifIdentity.SchemaTag, "krishna-flute-c5", "fixture",
            "yaman", "teen-taal", "devotional", "tier-c-shot",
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
        var shot = TierCShotReceiptSigner.Sign(
            TierCShotReceiptSigner.Assemble("t07_s01", scene, rig, frames, voice, music, E, N), D, E, N);
        TierCShotReceiptSigner.Verify(shot, E, N).Should().BeTrue();
        shot.Schema.Should().Be(TierCShotReceipt.SchemaTag);
        shot.SceneRequestHashBlake2b.Should().Be(scene.RequestHashBlake2b);
        shot.RigReceiptHashBlake2b.Should().Be(rig.ReceiptHashBlake2b);
        shot.FrameCount.Should().Be(FrameCount);
        shot.FramesMerkleHashBlake2b.Should().Be(TierCShotReceiptSigner.ComputeFramesMerkle(frames));
        shot.VoiceReceiptHashBlake2b.Should().Be(voice.ReceiptHashBlake2b);
        shot.MusicCompositionReceiptHashBlake2b.Should().Be(music.ReceiptHashBlake2b);
    }

    [Fact]
    public void Refuses_Unsigned_Scene_Request()
    {
        var scene = SignedScene() with { SceneId = "tampered" };
        var rig = SignedRig(SignedScene());
        var frames = SignedFrames(SignedScene());
        Action act = () => TierCShotReceiptSigner.Assemble("x", scene, rig, frames, SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.shot.sign|scene-request-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Rig()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene) with { ShotId = "tampered" };
        Action act = () => TierCShotReceiptSigner.Assemble("x", scene, rig, SignedFrames(scene), SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.shot.sign|rig-unsigned");
    }

    [Fact]
    public void Refuses_Scene_Rig_Mismatch()
    {
        var sceneA = SignedScene(seed: 1L);
        var sceneB = SignedScene(seed: 2L);
        var rigForB = SignedRig(sceneB);
        Action act = () => TierCShotReceiptSigner.Assemble("x", sceneA, rigForB, SignedFrames(sceneA), SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.shot.sign|scene-rig-mismatch");
    }

    [Fact]
    public void Refuses_Default_Or_Empty_Or_Mismatch_Frames_Count()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        Action def = () => TierCShotReceiptSigner.Assemble("x", scene, rig, default, SignedVoice(), SignedMusic(), E, N);
        def.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.shot.sign|frames-default");
        Action empty = () => TierCShotReceiptSigner.Assemble("x", scene, rig, ImmutableArray<TierCFrameReceipt>.Empty, SignedVoice(), SignedMusic(), E, N);
        empty.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.shot.sign|frames-empty");
        var oneFrame = ImmutableArray.Create(SignedFrames(scene)[0]);
        Action count = () => TierCShotReceiptSigner.Assemble("x", scene, rig, oneFrame, SignedVoice(), SignedMusic(), E, N);
        count.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.shot.sign|frames-count-mismatch");
    }

    [Fact]
    public void Refuses_Unsigned_Frame()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var tampered = frames.SetItem(2, frames[2] with { RendererTag = "tampered" });
        Action act = () => TierCShotReceiptSigner.Assemble("x", scene, rig, tampered, SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.shot.sign|frame-unsigned");
    }

    [Fact]
    public void Refuses_Frame_Scene_Mismatch()
    {
        var sceneA = SignedScene(seed: 1L);
        var sceneB = SignedScene(seed: 2L);
        var rigA = SignedRig(sceneA);
        var framesB = SignedFrames(sceneB);
        Action act = () => TierCShotReceiptSigner.Assemble("x", sceneA, rigA, framesB, SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.shot.sign|frame-scene-mismatch");
    }

    [Fact]
    public void Refuses_Frame_Index_Non_Sequential()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        // Swap frames 1 and 2 → indices break ordering.
        var reordered = frames.SetItem(1, frames[2]).SetItem(2, frames[1]);
        Action act = () => TierCShotReceiptSigner.Assemble("x", scene, rig, reordered, SignedVoice(), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.shot.sign|frame-index-non-sequential");
    }

    [Fact]
    public void Refuses_Unsigned_Voice()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var voice = SignedVoice() with { VoiceTag = "tampered" };
        Action act = () => TierCShotReceiptSigner.Assemble("x", scene, rig, frames, voice, SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.shot.sign|voice-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Music()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var music = SignedMusic() with { MotifId = "tampered" };
        Action act = () => TierCShotReceiptSigner.Assemble("x", scene, rig, frames, SignedVoice(), music, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.shot.sign|music-unsigned");
    }

    [Fact]
    public void Different_ShotId_Yields_Different_Receipt_Hash()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var voice = SignedVoice();
        var music = SignedMusic();
        var a = TierCShotReceiptSigner.Sign(TierCShotReceiptSigner.Assemble("s01", scene, rig, frames, voice, music, E, N), D, E, N);
        var b = TierCShotReceiptSigner.Sign(TierCShotReceiptSigner.Assemble("s02", scene, rig, frames, voice, music, E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Tampered_Upstream_Hash_After_Sign_Breaks_Verify()
    {
        var scene = SignedScene();
        var rig = SignedRig(scene);
        var frames = SignedFrames(scene);
        var shot = TierCShotReceiptSigner.Sign(
            TierCShotReceiptSigner.Assemble("t07_s01", scene, rig, frames, SignedVoice(), SignedMusic(), E, N), D, E, N);
        var tampered = shot with { RigReceiptHashBlake2b = new string('F', 64) };
        TierCShotReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}
