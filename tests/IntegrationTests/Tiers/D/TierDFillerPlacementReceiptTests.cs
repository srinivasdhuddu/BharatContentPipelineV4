// E4.D4 — Tier-D filler placement receipt (KAN-247).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.D.V1.Filler;
using SharedLibrary.Intelligence.Tiers.D.V1.Image;
using Xunit;

namespace IntegrationTests.Tiers.D;

[Trait("Phase", "Real-D4")]
public sealed class TierDFillerPlacementReceiptTests
{
    private const int PanelCount = 3;
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierDImageReceipt SignedImage(long seed)
    {
        var req = TierDImageRequestSigner.Sign(new TierDImageRequest(
            TierDImageRequest.SchemaTag, "t11_s01", $"p{seed:D2}",
            $"panel-{seed}", "blurry", seed,
            "sdxl-1.0-comfy", 1024, 1024, 30, 7_500_000L, "", ""), D, E, N);
        return new FixtureTierDImageProducer().Produce(req, D, E, N).SignedReceipt;
    }

    private static (ImmutableArray<TierDFillerPanel> panels, ImmutableArray<TierDImageReceipt> images) Default()
    {
        var imgs = ImmutableArray.Create(SignedImage(1), SignedImage(2), SignedImage(3));
        var roles = new[] { "title", "transition", "montage" };
        var b = ImmutableArray.CreateBuilder<TierDFillerPanel>(PanelCount);
        for (int i = 0; i < PanelCount; i++)
            b.Add(new TierDFillerPanel(i, imgs[i].ReceiptHashBlake2b, 1_000_000L + i * 100_000L, roles[i]));
        return (b.ToImmutable(), imgs);
    }

    [Fact]
    public void Assemble_Sign_Verify_RoundTrip()
    {
        var (panels, imgs) = Default();
        var receipt = TierDFillerPlacementReceiptSigner.Sign(
            TierDFillerPlacementReceiptSigner.Assemble("t11_s01", panels, imgs, E, N), D, E, N);
        TierDFillerPlacementReceiptSigner.Verify(receipt, E, N).Should().BeTrue();
        receipt.Schema.Should().Be(TierDFillerPlacementReceipt.SchemaTag);
        receipt.Panels.Length.Should().Be(PanelCount);
    }

    [Fact]
    public void Refuses_Default_And_Empty_Panels()
    {
        var (_, imgs) = Default();
        Action def = () => TierDFillerPlacementReceiptSigner.Assemble("x", default, imgs, E, N);
        def.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.filler|panels-default");
        Action empty = () => TierDFillerPlacementReceiptSigner.Assemble("x", ImmutableArray<TierDFillerPanel>.Empty, imgs, E, N);
        empty.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.filler|panels-empty");
    }

    [Fact]
    public void Refuses_Default_And_Empty_Images()
    {
        var (panels, _) = Default();
        Action def = () => TierDFillerPlacementReceiptSigner.Assemble("x", panels, default, E, N);
        def.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.filler|images-default");
        Action empty = () => TierDFillerPlacementReceiptSigner.Assemble("x", panels, ImmutableArray<TierDImageReceipt>.Empty, E, N);
        empty.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.filler|images-empty");
    }

    [Fact]
    public void Refuses_Length_Mismatch()
    {
        var (panels, imgs) = Default();
        var fewer = imgs.RemoveAt(2);
        Action act = () => TierDFillerPlacementReceiptSigner.Assemble("x", panels, fewer, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.filler|length-mismatch");
    }

    [Fact]
    public void Refuses_Unsigned_Image()
    {
        var (panels, imgs) = Default();
        var tampered = imgs.SetItem(1, imgs[1] with { ModelTag = "tampered" });
        Action act = () => TierDFillerPlacementReceiptSigner.Assemble("x", panels, tampered, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.filler|image-unsigned");
    }

    [Fact]
    public void Refuses_Panel_Image_Hash_Mismatch()
    {
        var (panels, imgs) = Default();
        var swapped = panels.SetItem(1, panels[1] with { ImageReceiptHashBlake2b = imgs[0].ReceiptHashBlake2b });
        Action act = () => TierDFillerPlacementReceiptSigner.Assemble("x", swapped, imgs, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.filler|panel-image-hash-mismatch");
    }

    [Fact]
    public void Refuses_Panel_Index_Non_Sequential()
    {
        var (panels, imgs) = Default();
        var bad = panels.SetItem(1, panels[1] with { Index = 5 });
        Action act = () => TierDFillerPlacementReceiptSigner.Assemble("x", bad, imgs, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.filler|panel-index-non-sequential");
    }

    [Fact]
    public void Refuses_Duration_Non_Positive()
    {
        var (panels, imgs) = Default();
        var bad = panels.SetItem(0, panels[0] with { DurationMicroSec = 0 });
        Action act = () => TierDFillerPlacementReceiptSigner.Assemble("x", bad, imgs, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.filler|duration-non-positive");
    }

    [Fact]
    public void Refuses_Empty_Role()
    {
        var (panels, imgs) = Default();
        var bad = panels.SetItem(2, panels[2] with { RoleTag = "" });
        Action act = () => TierDFillerPlacementReceiptSigner.Assemble("x", bad, imgs, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.d.real.filler|role-empty");
    }

    [Fact]
    public void Different_ShotId_Yields_Different_Receipt_Hash()
    {
        var (panels, imgs) = Default();
        var a = TierDFillerPlacementReceiptSigner.Sign(
            TierDFillerPlacementReceiptSigner.Assemble("s01", panels, imgs, E, N), D, E, N);
        var b = TierDFillerPlacementReceiptSigner.Sign(
            TierDFillerPlacementReceiptSigner.Assemble("s02", panels, imgs, E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tampered_Receipt_Field_After_Sign_Breaks_Verify()
    {
        var (panels, imgs) = Default();
        var receipt = TierDFillerPlacementReceiptSigner.Sign(
            TierDFillerPlacementReceiptSigner.Assemble("t11_s01", panels, imgs, E, N), D, E, N);
        var tampered = receipt with { ShotId = "tampered" };
        TierDFillerPlacementReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Rejects_Default_Panels()
    {
        var (panels, imgs) = Default();
        var receipt = TierDFillerPlacementReceiptSigner.Sign(
            TierDFillerPlacementReceiptSigner.Assemble("t11_s01", panels, imgs, E, N), D, E, N);
        var tampered = receipt with { Panels = default };
        TierDFillerPlacementReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}
