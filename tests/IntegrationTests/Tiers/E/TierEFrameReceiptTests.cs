// E5.H1 — Tier-E scene request + frame receipt v1 (KAN-250).

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.E.V1.Scene;
using Xunit;

namespace IntegrationTests.Tiers.E;

[Trait("Phase", "Real-H1")]
public sealed class TierEFrameReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierESceneRequest Default() => new(
        TierESceneRequest.SchemaTag, "e13_s01", "scene-cycles-1", 73L,
        "blender-cycles-4.x", 256, 256, 4, 24, 64, 8, "", "");

    private static TierESceneRequest Signed(TierESceneRequest? r = null) =>
        TierESceneRequestSigner.Sign(r ?? Default(), D, E, N);

    private static byte[] Bytes(string s) => Encoding.UTF8.GetBytes(s);

    [Fact]
    public void Scene_Request_Sign_Verify_RoundTrip()
    {
        var s = Signed();
        TierESceneRequestSigner.Verify(s, E, N).Should().BeTrue();
        s.Schema.Should().Be(TierESceneRequest.SchemaTag);
        s.RendererTag.Should().Be("blender-cycles-4.x");
    }

    [Fact]
    public void Scene_Request_Tamper_Breaks_Verify()
    {
        var s = Signed();
        var t = s with { SampleCount = 128 };
        TierESceneRequestSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact]
    public void Scene_Request_Different_Seed_Different_Hash()
    {
        var a = Signed();
        var b = Signed(Default() with { Seed = 99L });
        a.RequestHashBlake2b.Should().NotBe(b.RequestHashBlake2b);
    }

    [Fact]
    public void Scene_Request_Different_SampleCount_Different_Hash()
    {
        var a = Signed();
        var b = Signed(Default() with { SampleCount = 256 });
        a.RequestHashBlake2b.Should().NotBe(b.RequestHashBlake2b);
    }

    [Fact]
    public void Scene_Request_Different_MaxBounces_Different_Hash()
    {
        var a = Signed();
        var b = Signed(Default() with { MaxBounces = 16 });
        a.RequestHashBlake2b.Should().NotBe(b.RequestHashBlake2b);
    }

    [Fact]
    public void Frame_Receipt_Assemble_Sign_Verify_RoundTrip_Echoes_Request_Hash()
    {
        var scene = Signed();
        var r = TierEFrameReceiptSigner.Sign(
            TierEFrameReceiptSigner.Assemble(scene, 2, Bytes("hero"), E, N), D, E, N);
        TierEFrameReceiptSigner.Verify(r, E, N).Should().BeTrue();
        r.RequestHashBlake2b.Should().Be(scene.RequestHashBlake2b);
        r.FrameIndex.Should().Be(2);
        r.MimeType.Should().Be("image/png");
        r.RendererTag.Should().Be("blender-cycles-4.x");
        r.WidthPx.Should().Be(256);
        r.HeightPx.Should().Be(256);
    }

    [Fact]
    public void Frame_Receipt_Assemble_Refuses_Unsigned_Scene()
    {
        var scene = Signed();
        var tampered = scene with { Seed = 999L };
        Action act = () => TierEFrameReceiptSigner.Assemble(tampered, 0, Bytes("x"), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.frame.receipt.sign|request-unsigned");
    }

    [Fact]
    public void Frame_Receipt_Refuses_Negative_Index()
    {
        var scene = Signed();
        Action act = () => TierEFrameReceiptSigner.Assemble(scene, -1, Bytes("x"), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.frame.receipt.sign|frame-index-out-of-range");
    }

    [Fact]
    public void Frame_Receipt_Refuses_Index_Equal_To_FrameCount()
    {
        var scene = Signed();
        Action act = () => TierEFrameReceiptSigner.Assemble(scene, scene.FrameCount, Bytes("x"), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.frame.receipt.sign|frame-index-out-of-range");
    }

    [Fact]
    public void Frame_Receipt_Tamper_Breaks_Verify()
    {
        var scene = Signed();
        var r = TierEFrameReceiptSigner.Sign(
            TierEFrameReceiptSigner.Assemble(scene, 0, Bytes("hero"), E, N), D, E, N);
        TierEFrameReceiptSigner.Verify(r with { FrameIndex = 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Frame_Receipt_Different_Bytes_Different_Hash()
    {
        var scene = Signed();
        var a = TierEFrameReceiptSigner.Sign(
            TierEFrameReceiptSigner.Assemble(scene, 0, Bytes("a"), E, N), D, E, N);
        var b = TierEFrameReceiptSigner.Sign(
            TierEFrameReceiptSigner.Assemble(scene, 0, Bytes("b"), E, N), D, E, N);
        a.FrameBytesHashBlake2b.Should().NotBe(b.FrameBytesHashBlake2b);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }
}
