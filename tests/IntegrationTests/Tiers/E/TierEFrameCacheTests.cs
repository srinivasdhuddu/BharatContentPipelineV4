// E5.H2 — Hash-keyed Tier-E frame cache (KAN).

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.E.V1.Scene;
using Xunit;

namespace IntegrationTests.Tiers.E;

[Trait("Phase", "Real-H2")]
public sealed class TierEFrameCacheTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierESceneRequest SignedScene() => TierESceneRequestSigner.Sign(new TierESceneRequest(
        TierESceneRequest.SchemaTag, "e13_s01", "scene-cycles-1", 73L,
        "blender-cycles-4.x", 64, 64, 4, 24, 64, 8, "", ""), D, E, N);

    private static (TierESceneRequest scene, TierEFrameReceipt receipt, byte[] bytes) Sample(int idx, string seedTag = "a")
    {
        var scene = SignedScene();
        var bytes = Encoding.UTF8.GetBytes($"cycles-{seedTag}-{idx}");
        var r = TierEFrameReceiptSigner.Sign(
            TierEFrameReceiptSigner.Assemble(scene, idx, bytes, E, N), D, E, N);
        return (scene, r, bytes);
    }

    [Fact]
    public void Empty_Map_Has_No_Entries()
    {
        TierEFrameCache.Empty.Count.Should().Be(0);
    }

    [Fact]
    public void Store_Then_TryLookup_Returns_Entry()
    {
        var (scene, r, bytes) = Sample(1);
        var map = TierEFrameCache.Store(TierEFrameCache.Empty, scene, r, bytes, E, N);
        TierEFrameCache.TryLookup(map, scene.RequestHashBlake2b, 1, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.Should().Be(r);
    }

    [Fact]
    public void Composite_Key_Distinguishes_Frame_Index()
    {
        var (scene, r0, b0) = Sample(0);
        var (_, r1, b1) = Sample(1);
        var map = TierEFrameCache.Store(TierEFrameCache.Empty, scene, r0, b0, E, N);
        map = TierEFrameCache.Store(map, scene, r1, b1, E, N);
        map.Count.Should().Be(2);
    }

    [Fact]
    public void Store_Refuses_Unsigned_Request()
    {
        var (scene, r, bytes) = Sample(0);
        var tampered = scene with { Seed = 999L };
        Action act = () => TierEFrameCache.Store(TierEFrameCache.Empty, tampered, r, bytes, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.frame.cache|request-unsigned");
    }

    [Fact]
    public void Store_Refuses_Unsigned_Receipt()
    {
        var (scene, r, bytes) = Sample(0);
        var tampered = r with { FrameIndex = 2 };
        Action act = () => TierEFrameCache.Store(TierEFrameCache.Empty, scene, tampered, bytes, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.frame.cache|receipt-unsigned");
    }

    [Fact]
    public void Store_Refuses_Request_Receipt_Hash_Mismatch()
    {
        var (sceneA, _, _) = Sample(0, "a");
        var sceneB = TierESceneRequestSigner.Sign(new TierESceneRequest(
            TierESceneRequest.SchemaTag, "e13_OTHER", "scene-x", 11L,
            "blender-cycles-4.x", 64, 64, 4, 24, 64, 8, "", ""), D, E, N);
        var bytesB = Encoding.UTF8.GetBytes("zz");
        var rB = TierEFrameReceiptSigner.Sign(
            TierEFrameReceiptSigner.Assemble(sceneB, 0, bytesB, E, N), D, E, N);
        Action act = () => TierEFrameCache.Store(TierEFrameCache.Empty, sceneA, rB, bytesB, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.frame.cache|request-receipt-hash-mismatch");
    }

    [Fact]
    public void Store_Refuses_Bytes_Hash_Mismatch()
    {
        var (scene, r, _) = Sample(0);
        var wrong = Encoding.UTF8.GetBytes("wrong");
        Action act = () => TierEFrameCache.Store(TierEFrameCache.Empty, scene, r, wrong, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.frame.cache|bytes-hash-mismatch");
    }

    [Fact]
    public void TryLookup_Miss_Returns_False()
    {
        var scene = SignedScene();
        TierEFrameCache.TryLookup(TierEFrameCache.Empty, scene.RequestHashBlake2b, 0, E, N, out var entry).Should().BeFalse();
        entry.Should().BeNull();
    }

    [Fact]
    public void TryLookup_Rejects_Tampered_Receipt_In_Map()
    {
        var (scene, r, bytes) = Sample(0);
        var map = TierEFrameCache.Store(TierEFrameCache.Empty, scene, r, bytes, E, N);
        var key = TierEFrameCache.KeyFor(scene.RequestHashBlake2b, 0);
        var bad = map[key] with { Receipt = r with { FrameIndex = 9 } };
        var tamperedMap = map.SetItem(key, bad);
        TierEFrameCache.TryLookup(tamperedMap, scene.RequestHashBlake2b, 0, E, N, out var entry).Should().BeFalse();
    }
}
