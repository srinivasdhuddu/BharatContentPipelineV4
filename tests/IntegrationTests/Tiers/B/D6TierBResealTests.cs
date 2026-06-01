// E2.B6 — D6.real Tier-B reseal (KAN-237). Closes E2 / KAN-176.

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

[Trait("Phase", "Real-B6")]
public sealed class D6TierBResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private sealed record Bundle(
        TierBDepthRequest DepthReq,
        TierBDepthReceipt Depth,
        ImmutableArray<byte> DepthBytes,
        TierBMultiPlaneCameraReceipt Camera,
        TierAVoiceReceipt Voice,
        MusicCompositionReceipt Music,
        TierBShotReceipt Shot);

    private static ImmutableArray<TierBPlane> DefaultPlanes() => ImmutableArray.Create(
        new TierBPlane(0, 0, 21000, -800_000L),
        new TierBPlane(1, 21001, 43000, 0L),
        new TierBPlane(2, 43001, 65535, 800_000L));

    private static ImmutableArray<TierBCameraKeyframe> DefaultKeyframes() => ImmutableArray.Create(
        new TierBCameraKeyframe(0, 0, 0, 0, 0, 0, 0),
        new TierBCameraKeyframe(500, 50_000, 0, 0, 5_000, 0, 0),
        new TierBCameraKeyframe(1000, 100_000, 0, 0, 10_000, 0, 0));

    private static MusicCompositionReceipt BuildMusic(string motifId, long seed)
    {
        var motif = MotifIdentitySigner.Sign(new MotifIdentity(
            MotifIdentity.SchemaTag, motifId, "fixture",
            "yaman", "teen-taal", "devotional", "tier-b-shot",
            "owned-ip.midi.v1", "Sa|Re|Ga|Ma|Pa|Dha|Ni|Sa", "", ""), D, E, N);
        var arr = MotifArrangementSigner.Sign(
            ProceduralOrchestrator.Arrange(motif, E, N, seed, 110, 2, 4), D, E, N);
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
        long depthSeed = 41L,
        string transcript = "namaste",
        string motifId = "krishna-flute-b6",
        ImmutableArray<TierBCameraKeyframe> keyframes = default)
    {
        var depthReq = TierBDepthRequestSigner.Sign(new TierBDepthRequest(
            TierBDepthRequest.SchemaTag, "t06_s01",
            Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes($"src:{depthSeed}"), 32).Digest),
            "midas-v3.1-small", 32, 32, depthSeed, "", ""), D, E, N);
        var depthProd = new FixtureTierBDepthProducer().Produce(depthReq, D, E, N);
        var depth = depthProd.SignedReceipt;
        var bytes = depthProd.DepthBytes;

        var kf = keyframes.IsDefault ? DefaultKeyframes() : keyframes;
        var camera = TierBMultiPlaneCameraReceiptSigner.Sign(
            TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "t06_s01", DefaultPlanes(), kf, E, N),
            D, E, N);

        var voiceReq = TierAVoiceRequestSigner.Sign(new TierAVoiceRequest(
            TierAVoiceRequest.SchemaTag, "t06_s01", transcript,
            "hi-IN", "indic-tts-female", 7L, 8000, "", ""), D, E, N);
        var voiceProd = new FixtureTierAVoiceProducer().Produce(voiceReq, D, E, N);
        var voice = voiceProd.SignedReceipt;

        var music = BuildMusic(motifId, seed: 13L);

        var shot = TierBShotReceiptSigner.Sign(
            TierBShotReceiptSigner.Assemble("t06_s01", depth, camera, voice, music, E, N), D, E, N);

        return new Bundle(depthReq, depth, bytes, camera, voice, music, shot);
    }

    [Fact]
    public void Full_Chain_Verifies_End_To_End()
    {
        var b = Build();
        TierBDepthRequestSigner.Verify(b.DepthReq, E, N).Should().BeTrue();
        TierBDepthReceiptSigner.Verify(b.Depth, E, N).Should().BeTrue();
        TierBMultiPlaneCameraReceiptSigner.Verify(b.Camera, E, N).Should().BeTrue();
        TierAVoiceReceiptSigner.Verify(b.Voice, E, N).Should().BeTrue();
        MusicCompositionReceiptSigner.Verify(b.Music, E, N).Should().BeTrue();
        TierBShotReceiptSigner.Verify(b.Shot, E, N).Should().BeTrue();
        b.Camera.DepthReceiptHashBlake2b.Should().Be(b.Depth.ReceiptHashBlake2b);
        b.Shot.CameraReceiptHashBlake2b.Should().Be(b.Camera.ReceiptHashBlake2b);
    }

    [Fact]
    public void Depth_Cache_RoundTrips_Produced_Depth()
    {
        var b = Build();
        var map = TierBDepthCache.Store(TierBDepthCache.Empty, b.DepthReq, b.Depth, b.DepthBytes.ToArray(), E, N);
        TierBDepthCache.TryLookup(map, b.DepthReq.RequestHashBlake2b, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.ReceiptHashBlake2b.Should().Be(b.Depth.ReceiptHashBlake2b);
        entry.DepthBytes.Length.Should().Be(b.DepthBytes.Length);
    }

    [Fact]
    public void Determinism_Same_Inputs_Yield_Same_Shot_Receipt()
    {
        var a = Build();
        var b = Build();
        a.Shot.ReceiptHashBlake2b.Should().Be(b.Shot.ReceiptHashBlake2b);
        a.Shot.SignatureHex.Should().Be(b.Shot.SignatureHex);
    }

    [Fact]
    public void Different_Depth_Seed_Diverges_Shot()
    {
        var a = Build(depthSeed: 1L);
        var b = Build(depthSeed: 2L);
        a.Shot.ReceiptHashBlake2b.Should().NotBe(b.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Different_Camera_Keyframes_Diverges_Shot()
    {
        var altKfs = ImmutableArray.Create(
            new TierBCameraKeyframe(0, 0, 0, 0, 0, 0, 0),
            new TierBCameraKeyframe(500, 60_000, 0, 0, 5_000, 0, 0),
            new TierBCameraKeyframe(1000, 100_000, 0, 0, 10_000, 0, 0));
        var a = Build();
        var b = Build(keyframes: altKfs);
        a.Shot.ReceiptHashBlake2b.Should().NotBe(b.Shot.ReceiptHashBlake2b);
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
        var a = Build(motifId: "krishna-flute-b6");
        var b = Build(motifId: "shiva-rudra-b6");
        a.Shot.ReceiptHashBlake2b.Should().NotBe(b.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tampered_Depth_Receipt_Breaks_Camera_Chain()
    {
        var b = Build();
        var tampered = b.Depth with { ModelTag = "tampered" };
        Action act = () => TierBMultiPlaneCameraReceiptSigner.Assemble(
            tampered, "t06_s01", DefaultPlanes(), DefaultKeyframes(), E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.camera|depth-receipt-unsigned");
    }
}
