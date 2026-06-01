// E4.D5 — Tier-D shot assembler (KAN-248).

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
using SharedLibrary.Intelligence.Tiers.D.V1.Filler;
using SharedLibrary.Intelligence.Tiers.D.V1.Image;
using SharedLibrary.Intelligence.Tiers.D.V1.Shot;
using Xunit;

namespace IntegrationTests.Tiers.D;

[Trait("Phase", "Real-D5")]
public sealed class TierDShotReceiptTests
{
    private const int PanelCount = 3;
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierDImageReceipt SignedImage(string shotId, long seed)
    {
        var req = TierDImageRequestSigner.Sign(new TierDImageRequest(
            TierDImageRequest.SchemaTag, shotId, $"p{seed:D2}",
            $"panel-{seed}", "blurry", seed,
            "sdxl-1.0-comfy", 1024, 1024, 30, 7_500_000L, "", ""), D, E, N);
        return new FixtureTierDImageProducer().Produce(req, D, E, N).SignedReceipt;
    }

    private static ImmutableArray<TierDImageReceipt> Images(string shotId)
    {
        var b = ImmutableArray.CreateBuilder<TierDImageReceipt>(PanelCount);
        for (int i = 0; i < PanelCount; i++) b.Add(SignedImage(shotId, i + 1));
        return b.ToImmutable();
    }

    private static TierDFillerPlacementReceipt SignedPlacement(string shotId, ImmutableArray<TierDImageReceipt> imgs)
    {
        var roles = new[] { "title", "transition", "montage" };
        var pb = ImmutableArray.CreateBuilder<TierDFillerPanel>(PanelCount);
        for (int i = 0; i < PanelCount; i++)
            pb.Add(new TierDFillerPanel(i, imgs[i].ReceiptHashBlake2b, 1_000_000L + i * 100_000L, roles[i]));
        return TierDFillerPlacementReceiptSigner.Sign(
            TierDFillerPlacementReceiptSigner.Assemble(shotId, pb.ToImmutable(), imgs, E, N), D, E, N);
    }

    private static TierAVoiceReceipt SignedVoice(string shotId)
    {
        var req = TierAVoiceRequestSigner.Sign(new TierAVoiceRequest(
            TierAVoiceRequest.SchemaTag, shotId, "namaste",
            "hi-IN", "indic-tts-female", 7L, 8000, "", ""), D, E, N);
        return new FixtureTierAVoiceProducer().Produce(req, D, E, N).SignedReceipt;
    }

    private static MusicCompositionReceipt SignedMusic()
    {
        var motif = MotifIdentitySigner.Sign(new MotifIdentity(
            MotifIdentity.SchemaTag, "krishna-flute-d5", "fixture",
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
    public void Assemble_Sign_Verify_RoundTrip_Echoes_All_Upstream_Hashes()
    {
        var imgs = Images("d05_s01");
        var place = SignedPlacement("d05_s01", imgs);
        var voice = SignedVoice("d05_s01");
        var music = SignedMusic();
        var shot = TierDShotReceiptSigner.Sign(
            TierDShotReceiptSigner.Assemble("d05_s01", place, imgs, voice, music, E, N), D, E, N);
        TierDShotReceiptSigner.Verify(shot, E, N).Should().BeTrue();
        shot.Schema.Should().Be(TierDShotReceipt.SchemaTag);
        shot.PlacementReceiptHashBlake2b.Should().Be(place.ReceiptHashBlake2b);
        shot.VoiceReceiptHashBlake2b.Should().Be(voice.ReceiptHashBlake2b);
        shot.MusicCompositionReceiptHashBlake2b.Should().Be(music.ReceiptHashBlake2b);
        shot.ImageCount.Should().Be(PanelCount);
    }

    [Fact]
    public void Refuses_Unsigned_Placement()
    {
        var imgs = Images("d05_s01");
        var place = SignedPlacement("d05_s01", imgs);
        var tampered = place with { ShotId = "tampered" };
        Action act = () => TierDShotReceiptSigner.Assemble("d05_s01", tampered, imgs, SignedVoice("d05_s01"), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|placement-unsigned");
    }

    [Fact]
    public void Refuses_Placement_Shot_Mismatch()
    {
        var imgs = Images("d05_s01");
        var place = SignedPlacement("d05_s01", imgs);
        Action act = () => TierDShotReceiptSigner.Assemble("d05_OTHER", place, imgs, SignedVoice("d05_s01"), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|placement-shot-mismatch");
    }

    [Fact]
    public void Refuses_Default_And_Empty_Images()
    {
        var imgs = Images("d05_s01");
        var place = SignedPlacement("d05_s01", imgs);
        var v = SignedVoice("d05_s01"); var m = SignedMusic();
        Action def = () => TierDShotReceiptSigner.Assemble("d05_s01", place, default, v, m, E, N);
        def.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|images-default");
        Action emp = () => TierDShotReceiptSigner.Assemble("d05_s01", place, ImmutableArray<TierDImageReceipt>.Empty, v, m, E, N);
        emp.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|images-empty");
    }

    [Fact]
    public void Refuses_Images_Placement_Count_Mismatch()
    {
        var imgs = Images("d05_s01");
        var place = SignedPlacement("d05_s01", imgs);
        Action act = () => TierDShotReceiptSigner.Assemble("d05_s01", place, imgs.RemoveAt(2), SignedVoice("d05_s01"), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|images-placement-count-mismatch");
    }

    [Fact]
    public void Refuses_Image_Unsigned()
    {
        var imgs = Images("d05_s01");
        var place = SignedPlacement("d05_s01", imgs);
        var tampered = imgs.SetItem(1, imgs[1] with { ModelTag = "tampered" });
        Action act = () => TierDShotReceiptSigner.Assemble("d05_s01", place, tampered, SignedVoice("d05_s01"), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|image-unsigned");
    }

    [Fact]
    public void Refuses_Placement_Image_Hash_Mismatch()
    {
        var imgs = Images("d05_s01");
        var place = SignedPlacement("d05_s01", imgs);
        var other = Images("d05_OTHER"); // re-shuffles hashes deterministically by shotId
        Action act = () => TierDShotReceiptSigner.Assemble("d05_s01", place, other, SignedVoice("d05_s01"), SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|placement-image-hash-mismatch");
    }

    [Fact]
    public void Refuses_Unsigned_Voice()
    {
        var imgs = Images("d05_s01");
        var place = SignedPlacement("d05_s01", imgs);
        var voice = SignedVoice("d05_s01") with { VoiceTag = "tampered" };
        Action act = () => TierDShotReceiptSigner.Assemble("d05_s01", place, imgs, voice, SignedMusic(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|voice-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Music()
    {
        var imgs = Images("d05_s01");
        var place = SignedPlacement("d05_s01", imgs);
        var music = SignedMusic();
        var tampered = music with { MotifId = "tampered" };
        Action act = () => TierDShotReceiptSigner.Assemble("d05_s01", place, imgs, SignedVoice("d05_s01"), tampered, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.shot.sign|music-unsigned");
    }

    [Fact]
    public void Different_ShotId_Yields_Different_Receipt_Hash()
    {
        var imgs1 = Images("d05_s01");
        var place1 = SignedPlacement("d05_s01", imgs1);
        var imgs2 = Images("d05_s02");
        var place2 = SignedPlacement("d05_s02", imgs2);
        var v = SignedVoice("d05_s01"); var m = SignedMusic();
        var a = TierDShotReceiptSigner.Sign(
            TierDShotReceiptSigner.Assemble("d05_s01", place1, imgs1, v, m, E, N), D, E, N);
        var b = TierDShotReceiptSigner.Sign(
            TierDShotReceiptSigner.Assemble("d05_s02", place2, imgs2, SignedVoice("d05_s02"), m, E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tampered_Receipt_Field_After_Sign_Breaks_Verify()
    {
        var imgs = Images("d05_s01");
        var place = SignedPlacement("d05_s01", imgs);
        var shot = TierDShotReceiptSigner.Sign(
            TierDShotReceiptSigner.Assemble("d05_s01", place, imgs, SignedVoice("d05_s01"), SignedMusic(), E, N), D, E, N);
        TierDShotReceiptSigner.Verify(shot with { ShotId = "tampered" }, E, N).Should().BeFalse();
    }
}
