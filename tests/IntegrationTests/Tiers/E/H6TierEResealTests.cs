// E5.H6 — Tier-E end-to-end reseal (KAN-255).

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

[Trait("Phase", "Real-H6")]
public sealed class H6TierEResealTests
{
    private const int FrameCount = 4;
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private sealed record EBundle(
        TierESceneRequest Scene,
        ImmutableArray<TierEFrameReceipt> Frames,
        ImmutableArray<byte[]> FrameBytes,
        TierERigReceipt Rig,
        TierAVoiceReceipt Voice,
        MusicCompositionReceipt Music,
        TierEShotReceipt Shot);

    private static EBundle Build(string shotId, long seed = 73L, string hdriTag = "studio_2k")
    {
        var scene = TierESceneRequestSigner.Sign(new TierESceneRequest(
            TierESceneRequest.SchemaTag, shotId, $"scene-{seed}", seed,
            "blender-cycles-4.x", 64, 64, FrameCount, 24, 64, 8, "", ""), D, E, N);
        var producer = new FixtureTierEFrameProducer();
        var fb = ImmutableArray.CreateBuilder<TierEFrameReceipt>(FrameCount);
        var bb = ImmutableArray.CreateBuilder<byte[]>(FrameCount);
        for (int i = 0; i < FrameCount; i++)
        {
            var p = producer.Produce(scene, i, D, E, N);
            fb.Add(p.SignedReceipt);
            bb.Add(p.FrameBytes.ToArray());
        }
        var frames = fb.ToImmutable();
        var lights = ImmutableArray.Create(
            new TierELight(0, "key",   1_000_000L, 1_500_000L,  500_000L, 65535, 60000, 50000, 1_000_000L),
            new TierELight(1, "fill", -1_000_000L,   500_000L,  500_000L, 50000, 50000, 50000,   500_000L));
        var cam = new TierECameraRig(0L, 1_000_000L, 5_000_000L, 0L, 0L, 0L, 35_000_000L);
        var rig = TierERigReceiptSigner.Sign(
            TierERigReceiptSigner.Assemble(scene, shotId, lights, cam, new TierEHdriEnv(hdriTag, 0, 0), E, N),
            D, E, N);
        var voiceReq = TierAVoiceRequestSigner.Sign(new TierAVoiceRequest(
            TierAVoiceRequest.SchemaTag, shotId, "namaste",
            "hi-IN", "indic-tts-female", 7L, 8000, "", ""), D, E, N);
        var voice = new FixtureTierAVoiceProducer().Produce(voiceReq, D, E, N).SignedReceipt;
        var music = BuildMusic("krishna-flute-h6");
        var shot = TierEShotReceiptSigner.Sign(
            TierEShotReceiptSigner.Assemble(shotId, scene, rig, frames, voice, music, E, N), D, E, N);
        return new EBundle(scene, frames, bb.ToImmutable(), rig, voice, music, shot);
    }

    private static MusicCompositionReceipt BuildMusic(string motifId)
    {
        var motif = MotifIdentitySigner.Sign(new MotifIdentity(
            MotifIdentity.SchemaTag, motifId, "fixture",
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
    public void Full_Tier_E_Bundle_Verifies()
    {
        var b = Build("e13_s01");
        TierESceneRequestSigner.Verify(b.Scene, E, N).Should().BeTrue();
        foreach (var f in b.Frames) TierEFrameReceiptSigner.Verify(f, E, N).Should().BeTrue();
        TierERigReceiptSigner.Verify(b.Rig, E, N).Should().BeTrue();
        TierEShotReceiptSigner.Verify(b.Shot, E, N).Should().BeTrue();
    }

    [Fact]
    public void Frame_Cache_Roundtrip_Returns_Same_Bytes()
    {
        var b = Build("e13_s01");
        var map = TierEFrameCache.Empty;
        for (int i = 0; i < FrameCount; i++)
            map = TierEFrameCache.Store(map, b.Scene, b.Frames[i], b.FrameBytes[i], E, N);
        for (int i = 0; i < FrameCount; i++)
        {
            TierEFrameCache.TryLookup(map, b.Scene.RequestHashBlake2b, i, E, N, out var entry).Should().BeTrue();
            entry!.FrameBytes.ToArray().Should().Equal(b.FrameBytes[i]);
        }
    }

    [Fact]
    public void Determinism_Twin_Builds_Yield_Same_Shot_Hash()
    {
        Build("e13_det").Shot.ReceiptHashBlake2b
            .Should().Be(Build("e13_det").Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_On_Frame_Seed()
    {
        Build("e13_s01", 1L).Shot.ReceiptHashBlake2b
            .Should().NotBe(Build("e13_s01", 9L).Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_On_Rig_Hdri()
    {
        Build("e13_s01", 73L, "studio_2k").Shot.ReceiptHashBlake2b
            .Should().NotBe(Build("e13_s01", 73L, "sunset_4k").Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_On_Voice_Transcript()
    {
        var a = Build("e13_s01");
        var voiceReq = TierAVoiceRequestSigner.Sign(new TierAVoiceRequest(
            TierAVoiceRequest.SchemaTag, "e13_s01", "om",
            "hi-IN", "indic-tts-female", 7L, 8000, "", ""), D, E, N);
        var altVoice = new FixtureTierAVoiceProducer().Produce(voiceReq, D, E, N).SignedReceipt;
        var altShot = TierEShotReceiptSigner.Sign(
            TierEShotReceiptSigner.Assemble("e13_s01", a.Scene, a.Rig, a.Frames, altVoice, a.Music, E, N), D, E, N);
        altShot.ReceiptHashBlake2b.Should().NotBe(a.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_On_Music_Motif()
    {
        var a = Build("e13_s01");
        var altMusic = BuildMusic("krishna-flute-h6-alt");
        var altShot = TierEShotReceiptSigner.Sign(
            TierEShotReceiptSigner.Assemble("e13_s01", a.Scene, a.Rig, a.Frames, a.Voice, altMusic, E, N), D, E, N);
        altShot.ReceiptHashBlake2b.Should().NotBe(a.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tampered_Rig_Breaks_Shot_Assembly()
    {
        var a = Build("e13_s01");
        var tampered = a.Rig with { ShotId = "tampered" };
        Action act = () => TierEShotReceiptSigner.Assemble("e13_s01", a.Scene, tampered, a.Frames, a.Voice, a.Music, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.shot.sign|rig-unsigned");
    }

    [Fact]
    public void Tampered_Frame_Breaks_Shot_Assembly()
    {
        var a = Build("e13_s01");
        var tampered = a.Frames.SetItem(0, a.Frames[0] with { RendererTag = "tampered" });
        Action act = () => TierEShotReceiptSigner.Assemble("e13_s01", a.Scene, a.Rig, tampered, a.Voice, a.Music, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.shot.sign|frame-unsigned");
    }
}
