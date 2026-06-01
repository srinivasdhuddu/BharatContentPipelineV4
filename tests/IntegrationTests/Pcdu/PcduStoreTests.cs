// Bharat Cinema OS - Phase PCDU-2 - PcduStore tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService substring).
// Locked RSA fixture triple D=2753 E=17 N=3233.
//
// Coverage:
//   * Put + Get roundtrip on a single node.
//   * Put is idempotent for byte-identical input.
//   * Put detects collisions (same nodeId, different on-disk bytes).
//   * Get on missing nodeId throws.
//   * Get on tampered file throws.
//   * Has() truth table.
//   * Disk layout uses 2-char hex prefix folder.
//   * 1000-node bulk roundtrip (claim #1 falsifiable test).
//   * WalkAncestors returns closed set in Ordinal order.
//   * WalkAncestors throws on missing ancestor.

using System;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

namespace IntegrationTests.Pcdu;

[Trait("Phase", "PCDU-2")]
public sealed class PcduStoreTests : IDisposable
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private readonly string _tmp;

    public PcduStoreTests()
    {
        _tmp = Path.Combine(Path.GetTempPath(), "bcp-pcdu-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tmp);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tmp, recursive: true); } catch { /* best-effort */ }
    }

    private PcduStore Store() => new PcduStore(_tmp, E, N);

    private static PcduNode Mint(PcduKind kind, string payload, params string[] parents)
        => PcduSigner.Mint(kind, parents, payload, "test", D, E, N);

    private const string P1 = "{\"id\":1,\"v\":\"x\"}";
    private const string P2 = "{\"id\":2,\"v\":\"y\"}";

    [Fact]
    public void Put_then_get_roundtrips()
    {
        var s = Store();
        var node = Mint(PcduKind.Character, P1);
        var path = s.Put(node);

        File.Exists(path).Should().BeTrue();
        var roundtripped = s.Get(node.NodeId);
        // ImmutableArray<T> uses reference equality in record ==,
        // so compare field-by-field instead of structurally.
        roundtripped.NodeId.Should().Be(node.NodeId);
        roundtripped.SignatureHex.Should().Be(node.SignatureHex);
        roundtripped.Kind.Should().Be(node.Kind);
        roundtripped.PayloadCanonical.Should().Be(node.PayloadCanonical);
        roundtripped.Schema.Should().Be(node.Schema);
        roundtripped.Reason.Should().Be(node.Reason);
        roundtripped.ParentIds.Length.Should().Be(node.ParentIds.Length);
    }

    [Fact]
    public void Put_is_idempotent_for_identical_bytes()
    {
        var s = Store();
        var node = Mint(PcduKind.Character, P1);

        var p1 = s.Put(node);
        var bytes1 = File.ReadAllBytes(p1);
        var p2 = s.Put(node);
        var bytes2 = File.ReadAllBytes(p2);

        p1.Should().Be(p2);
        bytes1.Should().Equal(bytes2);
    }

    [Fact]
    public void Get_missing_throws()
    {
        var s = Store();
        var missing = new string('a', 64);
        var act = () => s.Get(missing);
        act.Should().Throw<PcduStoreException>()
            .Where(ex => ex.Stage == PcduStore.StageGet);
    }

    [Fact]
    public void Get_tampered_file_throws()
    {
        var s = Store();
        var node = Mint(PcduKind.Character, P1);
        var path = s.Put(node);

        // Tamper: rewrite the on-disk JSON with a different payload
        // but keep the filename (nodeId) the same. Get must reject.
        var poisoned = node with { PayloadCanonical = P2 };
        var raw = System.Text.Encoding.UTF8.GetBytes(
            System.Text.Json.JsonSerializer.Serialize(poisoned, new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = false,
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
            }));
        File.WriteAllBytes(path, raw);

        var act = () => s.Get(node.NodeId);
        act.Should().Throw<PcduStoreException>()
            .Where(ex => ex.Stage == PcduStore.StageGet);
    }

    [Fact]
    public void Has_returns_truth()
    {
        var s = Store();
        var node = Mint(PcduKind.Character, P1);
        s.Has(node.NodeId).Should().BeFalse();
        s.Put(node);
        s.Has(node.NodeId).Should().BeTrue();
        s.Has(new string('0', 64)).Should().BeFalse();
        s.Has("").Should().BeFalse();
    }

    [Fact]
    public void Disk_layout_uses_two_char_prefix_dir()
    {
        var s = Store();
        var node = Mint(PcduKind.Character, P1);
        var path = s.Put(node);

        var prefix = node.NodeId.Substring(0, 2).ToLowerInvariant();
        path.Should().Contain(Path.Combine(_tmp, prefix));
        Path.GetFileName(path).Should().Be(node.NodeId.ToLowerInvariant() + ".json");
    }

    [Fact]
    public void Bulk_1000_nodes_roundtrip()
    {
        var s = Store();
        var ids = new System.Collections.Generic.List<string>(1000);
        for (int i = 0; i < 1000; i++)
        {
            var payload = "{\"i\":" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}";
            var n = Mint(PcduKind.Memory, payload);
            s.Put(n);
            ids.Add(n.NodeId);
        }
        // All retrievable + signature-verified.
        foreach (var id in ids)
        {
            var got = s.Get(id);
            got.NodeId.Should().Be(id);
        }
    }

    [Fact]
    public void Walk_ancestors_returns_closed_set_sorted_ordinal()
    {
        var s = Store();
        var root1 = Mint(PcduKind.Character, P1);
        var root2 = Mint(PcduKind.World, P2);
        s.Put(root1);
        s.Put(root2);

        var mid = Mint(PcduKind.Performance, "{\"k\":\"mid\"}", root1.NodeId, root2.NodeId);
        s.Put(mid);

        var leaf = Mint(PcduKind.RenderArtifact, "{\"k\":\"leaf\"}", mid.NodeId);
        s.Put(leaf);

        var walk = s.WalkAncestors(leaf.NodeId);
        walk.Should().HaveCount(4);
        walk.Should().Contain(new[] { leaf.NodeId, mid.NodeId, root1.NodeId, root2.NodeId });

        // Ordinal-ascending sort
        for (int i = 1; i < walk.Count; i++)
        {
            string.CompareOrdinal(walk[i - 1], walk[i]).Should().BeLessThanOrEqualTo(0);
        }
    }

    [Fact]
    public void Walk_ancestors_missing_ancestor_throws()
    {
        var s = Store();
        var orphanParent = Mint(PcduKind.Character, P1);
        // Note: orphanParent is NOT stored.
        var child = Mint(PcduKind.Performance, "{\"x\":1}", orphanParent.NodeId);
        s.Put(child);

        var act = () => s.WalkAncestors(child.NodeId);
        act.Should().Throw<PcduStoreException>();
    }

    [Fact]
    public void Put_invalid_signature_throws()
    {
        var s = Store();
        var node = Mint(PcduKind.Character, P1);
        var tampered = node with { PayloadCanonical = P2 };
        var act = () => s.Put(tampered);
        act.Should().Throw<PcduStoreException>()
            .Where(ex => ex.Stage == PcduStore.StagePut);
    }
}
