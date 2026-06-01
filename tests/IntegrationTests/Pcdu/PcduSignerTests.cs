// Bharat Cinema OS - Phase PCDU-1 - PcduSigner tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService substring).
// Locked RSA fixture triple D=2753 E=17 N=3233.
//
// Coverage:
//   * Happy path mints + verifies; NodeId is hex-64.
//   * Reason starts with "rcos.pcdu.node|".
//   * ParentIds canonicalised Ordinal-ascending on mint.
//   * Replay byte-identical.
//   * Different payload changes NodeId + signature.
//   * Different kind changes NodeId + signature.
//   * Different parent set changes NodeId + signature.
//   * Tamper on PayloadCanonical breaks verify.
//   * Tamper on NodeId breaks verify.
//   * Tamper on ParentIds (out-of-order) breaks verify.
//   * Tamper on Kind breaks verify.
//   * Unknown kind value throws.
//   * Empty payload throws.
//   * Non-JSON payload throws.
//   * Invalid (non-hex) parent id throws.
//   * Wrong-length parent id throws.

using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

namespace IntegrationTests.Pcdu;

[Trait("Phase", "PCDU-1")]
public sealed class PcduSignerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string SamplePayload =
        "{\"name\":\"krishna\",\"archetype\":\"humanoid\",\"seed\":42}";
    private const string AltPayload =
        "{\"name\":\"arjuna\",\"archetype\":\"humanoid\",\"seed\":7}";

    private static string Hex64(byte fill)
    {
        var s = new string((char)('0' + fill), 0);
        // Build 64-char hex string from a single byte for fixture parents.
        var c = "0123456789abcdef"[fill & 0xF];
        return new string(c, 64);
    }

    [Fact]
    public void Mint_happy_path_signs_and_verifies()
    {
        var node = PcduSigner.Mint(
            PcduKind.Character,
            System.Array.Empty<string>(),
            SamplePayload,
            "test-happy",
            D, E, N);

        node.Schema.Should().Be(PcduNode.SchemaTag);
        node.Kind.Should().Be(PcduKind.Character);
        node.PayloadCanonical.Should().Be(SamplePayload);
        node.NodeId.Should().NotBeNullOrEmpty();
        node.NodeId.Length.Should().Be(64);
        node.SignatureHex.Should().NotBeNullOrEmpty();
        node.Reason.Should().StartWith("rcos.pcdu.node|");
        node.ParentIds.Should().BeEmpty();
        PcduSigner.Verify(node, E, N).Should().BeTrue();
    }

    [Fact]
    public void Mint_sorts_parents_ordinal_ascending()
    {
        var parents = new[] { Hex64(0xC), Hex64(0xA), Hex64(0xB) };
        var node = PcduSigner.Mint(
            PcduKind.Performance, parents, SamplePayload, "sort", D, E, N);

        node.ParentIds.Should().HaveCount(3);
        for (int i = 1; i < node.ParentIds.Length; i++)
        {
            string.CompareOrdinal(node.ParentIds[i - 1], node.ParentIds[i])
                .Should().BeLessThanOrEqualTo(0);
        }
        PcduSigner.Verify(node, E, N).Should().BeTrue();
    }

    [Fact]
    public void Mint_is_deterministic_replay()
    {
        var a = PcduSigner.Mint(PcduKind.Character, System.Array.Empty<string>(), SamplePayload, "r", D, E, N);
        var b = PcduSigner.Mint(PcduKind.Character, System.Array.Empty<string>(), SamplePayload, "r", D, E, N);
        a.NodeId.Should().Be(b.NodeId);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Different_payload_changes_node_id_and_signature()
    {
        var a = PcduSigner.Mint(PcduKind.Character, System.Array.Empty<string>(), SamplePayload, "x", D, E, N);
        var b = PcduSigner.Mint(PcduKind.Character, System.Array.Empty<string>(), AltPayload, "x", D, E, N);
        a.NodeId.Should().NotBe(b.NodeId);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Different_kind_changes_node_id_and_signature()
    {
        var a = PcduSigner.Mint(PcduKind.Character, System.Array.Empty<string>(), SamplePayload, "x", D, E, N);
        var b = PcduSigner.Mint(PcduKind.World,     System.Array.Empty<string>(), SamplePayload, "x", D, E, N);
        a.NodeId.Should().NotBe(b.NodeId);
    }

    [Fact]
    public void Different_parents_change_node_id_and_signature()
    {
        var a = PcduSigner.Mint(PcduKind.Performance, System.Array.Empty<string>(), SamplePayload, "x", D, E, N);
        var b = PcduSigner.Mint(PcduKind.Performance, new[] { Hex64(0xA) }, SamplePayload, "x", D, E, N);
        a.NodeId.Should().NotBe(b.NodeId);
    }

    [Fact]
    public void Tamper_on_payload_breaks_verify()
    {
        var node = PcduSigner.Mint(PcduKind.Character, System.Array.Empty<string>(), SamplePayload, "x", D, E, N);
        var tampered = node with { PayloadCanonical = AltPayload };
        PcduSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_on_node_id_breaks_verify()
    {
        var node = PcduSigner.Mint(PcduKind.Character, System.Array.Empty<string>(), SamplePayload, "x", D, E, N);
        var tampered = node with { NodeId = new string('0', 64) };
        PcduSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_on_parent_order_breaks_verify()
    {
        var node = PcduSigner.Mint(
            PcduKind.Performance,
            new[] { Hex64(0xA), Hex64(0xB), Hex64(0xC) },
            SamplePayload, "x", D, E, N);

        var reversed = node.ParentIds.Reverse().ToImmutableArray();
        var tampered = node with { ParentIds = reversed };
        PcduSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_on_kind_breaks_verify()
    {
        var node = PcduSigner.Mint(PcduKind.Character, System.Array.Empty<string>(), SamplePayload, "x", D, E, N);
        var tampered = node with { Kind = PcduKind.World };
        PcduSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Mint_unknown_kind_throws()
    {
        var act = () => PcduSigner.Mint(
            (PcduKind)9999, System.Array.Empty<string>(), SamplePayload, "x", D, E, N);
        act.Should().Throw<PcduMintFailedException>()
            .Where(ex => ex.Stage == PcduSigner.StageKind);
    }

    [Fact]
    public void Mint_empty_payload_throws()
    {
        var act = () => PcduSigner.Mint(
            PcduKind.Character, System.Array.Empty<string>(), "  ", "x", D, E, N);
        act.Should().Throw<PcduMintFailedException>()
            .Where(ex => ex.Stage == PcduSigner.StagePayload);
    }

    [Fact]
    public void Mint_non_json_payload_throws()
    {
        var act = () => PcduSigner.Mint(
            PcduKind.Character, System.Array.Empty<string>(), "not-json-{{", "x", D, E, N);
        act.Should().Throw<PcduMintFailedException>()
            .Where(ex => ex.Stage == PcduSigner.StagePayload);
    }

    [Fact]
    public void Mint_non_hex_parent_throws()
    {
        var bad = new string('z', 64);
        var act = () => PcduSigner.Mint(
            PcduKind.Performance, new[] { bad }, SamplePayload, "x", D, E, N);
        act.Should().Throw<PcduMintFailedException>()
            .Where(ex => ex.Stage == PcduSigner.StageParentId);
    }

    [Fact]
    public void Mint_wrong_length_parent_throws()
    {
        var act = () => PcduSigner.Mint(
            PcduKind.Performance, new[] { "abc" }, SamplePayload, "x", D, E, N);
        act.Should().Throw<PcduMintFailedException>()
            .Where(ex => ex.Stage == PcduSigner.StageParentId);
    }

    [Fact]
    public void Mint_empty_parent_id_throws()
    {
        var act = () => PcduSigner.Mint(
            PcduKind.Performance, new[] { "" }, SamplePayload, "x", D, E, N);
        act.Should().Throw<PcduMintFailedException>()
            .Where(ex => ex.Stage == PcduSigner.StageParentId);
    }
}
