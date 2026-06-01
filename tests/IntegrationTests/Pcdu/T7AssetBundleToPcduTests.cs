// Bharat Cinema OS - Phase PCDU-3 - T7AssetBundleToPcdu tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService substring).
// Locked RSA fixture triple D=2753 E=17 N=3233.
//
// Coverage (PCDU-3 additive bridge):
//   * Mint produces 3 signed PCDU nodes (Krishna Character,
//     Arjuna Character, Kurukshetra World).
//   * Each PCDU node references the T7AssetEntry's
//     hashBlake2b in its payload (content-bound).
//   * Replay byte-identical.
//   * Different M2 receipt -> different PCDU NodeIds (claim #11
//     content-addressing property at the asset layer).

using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Asset.V1;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

namespace IntegrationTests.Pcdu;

[Trait("Phase", "PCDU-3")]
public sealed class T7AssetBundleToPcduTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static byte[] Bytes(byte seed, int len = 64)
    {
        var b = new byte[len];
        for (int i = 0; i < len; i++) b[i] = (byte)((seed + i * 31) & 0xFF);
        return b;
    }

    private static IReadOnlyList<(string, string, byte[])> Three(byte krish, byte arj, byte kur) => new[]
    {
        (T7AssetEntry.KindKrishna,     "assets/T7_N1_F1/krishna.glb",        Bytes(krish)),
        (T7AssetEntry.KindArjuna,      "assets/T7_N1_F1/arjuna.glb",         Bytes(arj)),
        (T7AssetEntry.KindKurukshetra, "assets/T7_N1_F1/kurukshetra.blend",  Bytes(kur)),
    };

    [Fact]
    public void Mint_produces_three_signed_pcdu_citizens()
    {
        var receipt = T7AssetBundle.Bundle(Three(0x11, 0x22, 0x33), D, E, N);
        var bridge = T7AssetBundleToPcdu.Mint(receipt, D, E, N);

        bridge.Krishna.Kind.Should().Be(PcduKind.Character);
        bridge.Arjuna.Kind.Should().Be(PcduKind.Character);
        bridge.Kurukshetra.Kind.Should().Be(PcduKind.World);

        PcduSigner.Verify(bridge.Krishna, E, N).Should().BeTrue();
        PcduSigner.Verify(bridge.Arjuna, E, N).Should().BeTrue();
        PcduSigner.Verify(bridge.Kurukshetra, E, N).Should().BeTrue();

        bridge.Krishna.Reason.Should().Contain("krishna|hash=");
        bridge.Arjuna.Reason.Should().Contain("arjuna|hash=");
        bridge.Kurukshetra.Reason.Should().Contain("kurukshetra|hash=");
    }

    [Fact]
    public void Pcdu_payload_carries_entry_hash()
    {
        var receipt = T7AssetBundle.Bundle(Three(0x11, 0x22, 0x33), D, E, N);
        var bridge = T7AssetBundleToPcdu.Mint(receipt, D, E, N);

        var krishnaEntry = System.Linq.Enumerable.Single(receipt.Entries, e => e.Kind == T7AssetEntry.KindKrishna);
        bridge.Krishna.PayloadCanonical.Should().Contain(krishnaEntry.HashBlake2b);
        bridge.Krishna.PayloadCanonical.Should().Contain(T7AssetBundleToPcdu.CharacterSchema);
    }

    [Fact]
    public void Replay_byte_identical()
    {
        var r1 = T7AssetBundle.Bundle(Three(0x11, 0x22, 0x33), D, E, N);
        var r2 = T7AssetBundle.Bundle(Three(0x11, 0x22, 0x33), D, E, N);

        var b1 = T7AssetBundleToPcdu.Mint(r1, D, E, N);
        var b2 = T7AssetBundleToPcdu.Mint(r2, D, E, N);

        b1.Krishna.NodeId.Should().Be(b2.Krishna.NodeId);
        b1.Arjuna.NodeId.Should().Be(b2.Arjuna.NodeId);
        b1.Kurukshetra.NodeId.Should().Be(b2.Kurukshetra.NodeId);
    }

    [Fact]
    public void Different_bytes_change_pcdu_node_ids()
    {
        var ra = T7AssetBundle.Bundle(Three(0x11, 0x22, 0x33), D, E, N);
        var rb = T7AssetBundle.Bundle(Three(0x99, 0x22, 0x33), D, E, N);

        var ba = T7AssetBundleToPcdu.Mint(ra, D, E, N);
        var bb = T7AssetBundleToPcdu.Mint(rb, D, E, N);

        ba.Krishna.NodeId.Should().NotBe(bb.Krishna.NodeId);
        // Arjuna + Kurukshetra unchanged
        ba.Arjuna.NodeId.Should().Be(bb.Arjuna.NodeId);
        ba.Kurukshetra.NodeId.Should().Be(bb.Kurukshetra.NodeId);
    }
}
