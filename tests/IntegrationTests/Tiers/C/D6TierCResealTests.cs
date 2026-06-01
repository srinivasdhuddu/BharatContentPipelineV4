// E3.C6 — D6.real Tier-C reseal. Closes E3 / KAN-177.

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

[Trait("Phase", "Real-C6")]
public sealed class D6TierCResealTests
{
    private const int FrameCount = 4;
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private sealed record FrameOut(TierCFrameReceipt Receipt, ImmutableArray<byte> Bytes);

    private sealed record Bundle(
        TierCSceneRequest Scene,
        TierCRigReceipt Rig,
        ImmutableArray<FrameOut> Frames,
        TierAVoiceReceipt Voice,
        MusicCompositionReceipt Music,
        TierCShotReceipt Shot);

    private static ImmutableArray<TierCLight> DefaultLights() => ImmutableArray.Create(
        new TierCLight(0, "key",   1_000_000L, 1_500_000L,  500_000L, 65535, 60000, 50000, 1_000_000L),
        new TierCLight(1, "fill", -1_000_000L,   500_000L,  500_000L, 50000, 50000, 50000,   500_000L),
        new TierCLight(2, "rim",          0L,   500_000L, -1_000_000L, 20000, 30000, 65535,   250_000L));

    private static TierCCameraRig DefaultCamera() =>
        new(0L, 1_000_000L, 5_000_000L, 0L, 0L, 0L, 35_000_000L);

    private static MusicCompositionReceipt BuildMusic(string motifId)
    {
        var motif = MotifIdentitySigner.Sign(new MotifIdentity(
            MotifIdentity.SchemaTag, motifId, "fixture",
            "yaman", "teen-taal", "devotional", "tier-c-shot",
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

    private static Bundle Build(
        long sceneSeed = 73L,
        TierCCameraRig? camera = null,
        string transcript = "namaste",
        string motifId = "krishna-flute-c6")
    {
        var scene = TierCSceneRequestSigner.Sign(new TierCSceneRequest(
            Schema: TierCSceneRequest.SchemaTag,
            ShotId: "t08_s01", SceneId: $"scene-{sceneSeed}", Seed: sceneSeed,
            RendererTag: "blender-eevee-4.x",
            WidthPx: 64, HeightPx: 64, FrameCount: FrameCount, FrameRate: 24,
            RequestHashBlake2b: "", SignatureHex: ""), D, E, N);

        var rig = TierCRigReceiptSigner.Sign(
            TierCRigReceiptSigner.Assemble(scene, "t08_s01", DefaultLights(), camera ?? DefaultCamera(), E, N),
            D, E, N);

        var producer = new FixtureTierCFrameProducer();
        var framesB = ImmutableArray.CreateBuilder<FrameOut>(FrameCount);
        for (int i = 0; i < FrameCount; i++)
        {
            var p = producer.Produce(scene, i, D, E, N);
            framesB.Add(new FrameOut(p.SignedReceipt, p.FrameBytes));
        }
        var frames = framesB.ToImmutable();

        var voiceReq = TierAVoiceRequestSigner.Sign(new TierAVoiceRequest(
            TierAVoiceRequest.SchemaTag, "t08_s01", transcript,
            "hi-IN", "indic-tts-female", 7L, 8000, "", ""), D, E, N);
        var voice = new FixtureTierAVoiceProducer().Produce(voiceReq, D, E, N).SignedReceipt;

        var music = BuildMusic(motifId);

        var frameReceipts = ImmutableArray.CreateRange(frames, fo => fo.Receipt);
        var shot = TierCShotReceiptSigner.Sign(
            TierCShotReceiptSigner.Assemble("t08_s01", scene, rig, frameReceipts, voice, music, E, N),
            D, E, N);

        return new Bundle(scene, rig, frames, voice, music, shot);
    }

    [Fact]
    public void Full_Chain_Verifies_End_To_End()
    {
        var b = Build();
        TierCSceneRequestSigner.Verify(b.Scene, E, N).Should().BeTrue();
        TierCRigReceiptSigner.Verify(b.Rig, E, N).Should().BeTrue();
        foreach (var f in b.Frames)
            TierCFrameReceiptSigner.Verify(f.Receipt, E, N).Should().BeTrue();
        TierAVoiceReceiptSigner.Verify(b.Voice, E, N).Should().BeTrue();
        MusicCompositionReceiptSigner.Verify(b.Music, E, N).Should().BeTrue();
        TierCShotReceiptSigner.Verify(b.Shot, E, N).Should().BeTrue();
        b.Rig.SceneRequestHashBlake2b.Should().Be(b.Scene.RequestHashBlake2b);
        b.Shot.RigReceiptHashBlake2b.Should().Be(b.Rig.ReceiptHashBlake2b);
        b.Shot.FrameCount.Should().Be(FrameCount);
    }

    [Fact]
    public void Frame_Cache_RoundTrips_Produced_Frame()
    {
        var b = Build();
        var f0 = b.Frames[0];
        var map = TierCFrameCache.Store(TierCFrameCache.Empty, b.Scene, f0.Receipt, f0.Bytes.ToArray(), E, N);
        TierCFrameCache.TryLookup(map, b.Scene.RequestHashBlake2b, 0, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.ReceiptHashBlake2b.Should().Be(f0.Receipt.ReceiptHashBlake2b);
        entry.FrameBytes.Length.Should().Be(f0.Bytes.Length);
    }

    [Fact]
    public void Determinism_Same_Inputs_Yield_Same_Shot_Receipt()
    {
        var a = Build();
        var b = Build();
        a.Shot.ReceiptHashBlake2b.Should().Be(b.Shot.ReceiptHashBlake2b);
        a.Shot.SignatureHex.Should().Be(b.Shot.SignatureHex);
        a.Shot.FramesMerkleHashBlake2b.Should().Be(b.Shot.FramesMerkleHashBlake2b);
    }

    [Fact]
    public void Different_Scene_Seed_Diverges_Shot()
    {
        var a = Build(sceneSeed: 1L);
        var b = Build(sceneSeed: 2L);
        a.Shot.ReceiptHashBlake2b.Should().NotBe(b.Shot.ReceiptHashBlake2b);
        a.Shot.FramesMerkleHashBlake2b.Should().NotBe(b.Shot.FramesMerkleHashBlake2b);
    }

    [Fact]
    public void Different_Rig_Camera_Diverges_Shot()
    {
        var alt = new TierCCameraRig(0L, 1_000_000L, 5_000_000L, 0L, 0L, 0L, 50_000_000L);
        var a = Build();
        var b = Build(camera: alt);
        a.Shot.ReceiptHashBlake2b.Should().NotBe(b.Shot.ReceiptHashBlake2b);
        a.Shot.RigReceiptHashBlake2b.Should().NotBe(b.Shot.RigReceiptHashBlake2b);
    }

    [Fact]
    public void Different_Voice_Transcript_Diverges_Shot()
    {
        var a = Build(transcript: "namaste");
        var b = Build(transcript: "ॐ");
        a.Shot.ReceiptHashBlake2b.Should().NotBe(b.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Different_Music_Motif_Diverges_Shot()
    {
        var a = Build(motifId: "krishna-flute-c6");
        var b = Build(motifId: "shiva-rudra-c6");
        a.Shot.ReceiptHashBlake2b.Should().NotBe(b.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tampered_Rig_Receipt_Breaks_Shot_Assembly()
    {
        var b = Build();
        var tamperedRig = b.Rig with { ShotId = "tampered" };
        var frameReceipts = ImmutableArray.CreateRange(b.Frames, fo => fo.Receipt);
        Action act = () => TierCShotReceiptSigner.Assemble(
            "t08_s01", b.Scene, tamperedRig, frameReceipts, b.Voice, b.Music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.shot.sign|rig-unsigned");
    }

    [Fact]
    public void Tampered_Scene_Request_Breaks_Shot_Assembly()
    {
        var b = Build();
        var tamperedScene = b.Scene with { SceneId = "tampered" };
        var frameReceipts = ImmutableArray.CreateRange(b.Frames, fo => fo.Receipt);
        Action act = () => TierCShotReceiptSigner.Assemble(
            "t08_s01", tamperedScene, b.Rig, frameReceipts, b.Voice, b.Music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.shot.sign|scene-request-unsigned");
    }
}
