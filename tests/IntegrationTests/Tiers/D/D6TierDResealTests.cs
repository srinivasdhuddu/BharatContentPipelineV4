// E4.D6 — Tier-D end-to-end reseal (KAN-249).

using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Music.V1.Mix;
using SharedLibrary.Intelligence.Music.V1.Motif;
using SharedLibrary.Intelligence.Music.V1.Orchestrator;
using SharedLibrary.Intelligence.Music.V1.Receipt;
using SharedLibrary.Intelligence.Music.V1.Stem;
using SharedLibrary.Intelligence.Tiers.A.V1.Voice;
using SharedLibrary.Intelligence.Tiers.D.V1.Filler;
using SharedLibrary.Intelligence.Tiers.D.V1.Image;
using SharedLibrary.Intelligence.Tiers.D.V1.Shot;
using System;
using Xunit;

namespace IntegrationTests.Tiers.D;

[Trait("Phase", "Real-D6")]
public sealed class D6TierDResealTests
{
    private const int PanelCount = 3;
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private sealed record DBundle(
        ImmutableArray<TierDImageRequest> SignedRequests,
        ImmutableArray<TierDImageReceipt> SignedImages,
        ImmutableArray<byte[]> ImageBytes,
        TierDFillerPlacementReceipt Placement,
        TierAVoiceReceipt Voice,
        MusicCompositionReceipt Music,
        TierDShotReceipt Shot);

    private static DBundle Build(string shotId, long baseSeed = 1L)
    {
        var producer = new FixtureTierDImageProducer();
        var reqB = ImmutableArray.CreateBuilder<TierDImageRequest>(PanelCount);
        var imgB = ImmutableArray.CreateBuilder<TierDImageReceipt>(PanelCount);
        var bytesB = ImmutableArray.CreateBuilder<byte[]>(PanelCount);
        for (int i = 0; i < PanelCount; i++)
        {
            var req = TierDImageRequestSigner.Sign(new TierDImageRequest(
                TierDImageRequest.SchemaTag, shotId, $"p{i:D2}",
                $"panel-{baseSeed + i}", "blurry", baseSeed + i,
                "sdxl-1.0-comfy", 1024, 1024, 30, 7_500_000L, "", ""), D, E, N);
            var prod = producer.Produce(req, D, E, N);
            reqB.Add(req);
            imgB.Add(prod.SignedReceipt);
            bytesB.Add(prod.ImageBytes.ToArray());
        }
        var imgs = imgB.ToImmutable();
        var bytes = bytesB.ToImmutable();
        var roles = new[] { "title", "transition", "montage" };
        var pb = ImmutableArray.CreateBuilder<TierDFillerPanel>(PanelCount);
        for (int i = 0; i < PanelCount; i++)
            pb.Add(new TierDFillerPanel(i, imgs[i].ReceiptHashBlake2b, 1_000_000L + i * 100_000L, roles[i]));
        var placement = TierDFillerPlacementReceiptSigner.Sign(
            TierDFillerPlacementReceiptSigner.Assemble(shotId, pb.ToImmutable(), imgs, E, N), D, E, N);
        var voiceReq = TierAVoiceRequestSigner.Sign(new TierAVoiceRequest(
            TierAVoiceRequest.SchemaTag, shotId, "namaste",
            "hi-IN", "indic-tts-female", 7L, 8000, "", ""), D, E, N);
        var voice = new FixtureTierAVoiceProducer().Produce(voiceReq, D, E, N).SignedReceipt;
        var music = BuildMusic("krishna-flute-d6");
        var shot = TierDShotReceiptSigner.Sign(
            TierDShotReceiptSigner.Assemble(shotId, placement, imgs, voice, music, E, N), D, E, N);
        return new DBundle(reqB.ToImmutable(), imgs, bytes, placement, voice, music, shot);
    }

    private static MusicCompositionReceipt BuildMusic(string motifId)
    {
        var motif = MotifIdentitySigner.Sign(new MotifIdentity(
            MotifIdentity.SchemaTag, motifId, "fixture",
            "yaman", "teen-taal", "devotional", "tier-d-shot",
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
    public void Full_Tier_D_Bundle_Verifies()
    {
        var b = Build("d06_s01");
        foreach (var img in b.SignedImages) TierDImageReceiptSigner.Verify(img, E, N).Should().BeTrue();
        TierDFillerPlacementReceiptSigner.Verify(b.Placement, E, N).Should().BeTrue();
        TierDShotReceiptSigner.Verify(b.Shot, E, N).Should().BeTrue();
    }

    [Fact]
    public void Image_Cache_Roundtrip_Returns_Same_Bytes()
    {
        var b = Build("d06_s01");
        var map = TierDImageCache.Empty;
        for (int i = 0; i < PanelCount; i++)
            map = TierDImageCache.Store(map, b.SignedRequests[i], b.SignedImages[i], b.ImageBytes[i], E, N);
        for (int i = 0; i < PanelCount; i++)
        {
            TierDImageCache.TryLookup(map, b.SignedImages[i].RequestHashBlake2b, E, N, out var entry).Should().BeTrue();
            entry!.ImageBytes.ToArray().Should().Equal(b.ImageBytes[i]);
        }
    }

    [Fact]
    public void Determinism_Twin_Builds_Yield_Same_Shot_Hash()
    {
        Build("d06_det").Shot.ReceiptHashBlake2b
            .Should().Be(Build("d06_det").Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_On_Image_Seed()
    {
        Build("d06_s01", 1L).Shot.ReceiptHashBlake2b
            .Should().NotBe(Build("d06_s01", 9L).Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_On_Placement_Role()
    {
        var a = Build("d06_s01");
        var roles = new[] { "title", "montage", "transition" }; // swapped order
        var imgs = a.SignedImages;
        var pb = ImmutableArray.CreateBuilder<TierDFillerPanel>(PanelCount);
        for (int i = 0; i < PanelCount; i++)
            pb.Add(new TierDFillerPanel(i, imgs[i].ReceiptHashBlake2b, 1_000_000L + i * 100_000L, roles[i]));
        var swapped = TierDFillerPlacementReceiptSigner.Sign(
            TierDFillerPlacementReceiptSigner.Assemble("d06_s01", pb.ToImmutable(), imgs, E, N), D, E, N);
        var swapShot = TierDShotReceiptSigner.Sign(
            TierDShotReceiptSigner.Assemble("d06_s01", swapped, imgs, a.Voice, a.Music, E, N), D, E, N);
        swapShot.ReceiptHashBlake2b.Should().NotBe(a.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_On_Voice_Transcript()
    {
        var a = Build("d06_s01");
        var voiceReq = TierAVoiceRequestSigner.Sign(new TierAVoiceRequest(
            TierAVoiceRequest.SchemaTag, "d06_s01", "om",
            "hi-IN", "indic-tts-female", 7L, 8000, "", ""), D, E, N);
        var altVoice = new FixtureTierAVoiceProducer().Produce(voiceReq, D, E, N).SignedReceipt;
        var altShot = TierDShotReceiptSigner.Sign(
            TierDShotReceiptSigner.Assemble("d06_s01", a.Placement, a.SignedImages, altVoice, a.Music, E, N), D, E, N);
        altShot.ReceiptHashBlake2b.Should().NotBe(a.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_On_Music_Motif()
    {
        var a = Build("d06_s01");
        var altMusic = BuildMusic("krishna-flute-d6-alt");
        var altShot = TierDShotReceiptSigner.Sign(
            TierDShotReceiptSigner.Assemble("d06_s01", a.Placement, a.SignedImages, a.Voice, altMusic, E, N), D, E, N);
        altShot.ReceiptHashBlake2b.Should().NotBe(a.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tampered_Placement_Breaks_Shot_Assembly()
    {
        var a = Build("d06_s01");
        var tampered = a.Placement with { ShotId = "tampered" };
        Action act = () => TierDShotReceiptSigner.Assemble("d06_s01", tampered, a.SignedImages, a.Voice, a.Music, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|placement-unsigned");
    }

    [Fact]
    public void Tampered_Image_Breaks_Shot_Assembly()
    {
        var a = Build("d06_s01");
        var tampered = a.SignedImages.SetItem(0, a.SignedImages[0] with { ModelTag = "tampered" });
        Action act = () => TierDShotReceiptSigner.Assemble("d06_s01", a.Placement, tampered, a.Voice, a.Music, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|image-unsigned");
    }
}
