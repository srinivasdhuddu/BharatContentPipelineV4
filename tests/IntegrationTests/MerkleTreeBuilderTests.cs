using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class MerkleTreeBuilderTests
{
    private static string Sha256Hex(string s) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();

    [Fact]
    public void Build_SingleLeaf_RootEqualsLeafHash()
    {
        var r = MerkleTreeBuilder.Build(new[] { "a" });
        Assert.Equal(Sha256Hex("a"), r.Root);
        Assert.Equal(0, r.TreeHeight);
    }

    [Fact]
    public void Build_TwoLeaves_HeightOne()
    {
        var r = MerkleTreeBuilder.Build(new[] { "a", "b" });
        Assert.Equal(1, r.TreeHeight);
        Assert.Equal(2, r.LeafHashes.Count);
    }

    [Fact]
    public void Build_FourLeaves_HeightTwo()
    {
        var r = MerkleTreeBuilder.Build(new[] { "a", "b", "c", "d" });
        Assert.Equal(2, r.TreeHeight);
    }

    [Fact]
    public void Build_OddLeaves_DuplicatesLast()
    {
        // 3 leaves -> height 2 (level1 has 2 nodes after dup)
        var r = MerkleTreeBuilder.Build(new[] { "a", "b", "c" });
        Assert.Equal(2, r.TreeHeight);
        Assert.NotEmpty(r.Root);
    }

    [Fact]
    public void Build_DifferentLeavesDifferentRoots()
    {
        var r1 = MerkleTreeBuilder.Build(new[] { "a", "b" });
        var r2 = MerkleTreeBuilder.Build(new[] { "a", "c" });
        Assert.NotEqual(r1.Root, r2.Root);
    }

    [Fact]
    public void Verify_LegitimatePath_ReturnsTrue()
    {
        var r = MerkleTreeBuilder.Build(new[] { "a", "b", "c", "d" });
        // Audit path for "a": sibling=h(b) right, then sibling=h(cd) right.
        var hb = Sha256Hex("b");
        // Compute h(c||d) by hand
        var cBytes = SHA256.HashData(Encoding.UTF8.GetBytes("c"));
        var dBytes = SHA256.HashData(Encoding.UTF8.GetBytes("d"));
        var concat = new byte[cBytes.Length + dBytes.Length];
        Buffer.BlockCopy(cBytes, 0, concat, 0, cBytes.Length);
        Buffer.BlockCopy(dBytes, 0, concat, cBytes.Length, dBytes.Length);
        var hcd = Convert.ToHexString(SHA256.HashData(concat)).ToLowerInvariant();

        var path = new[]
        {
            new MerkleAuditStep(hb, true),
            new MerkleAuditStep(hcd, true),
        };

        Assert.True(MerkleTreeBuilder.Verify("a", path, r.Root));
    }

    [Fact]
    public void Verify_TamperedLeaf_ReturnsFalse()
    {
        var r = MerkleTreeBuilder.Build(new[] { "a", "b" });
        var path = new[] { new MerkleAuditStep(Sha256Hex("b"), true) };
        Assert.False(MerkleTreeBuilder.Verify("attacker", path, r.Root));
    }

    [Fact]
    public void Verify_TamperedSibling_ReturnsFalse()
    {
        var r = MerkleTreeBuilder.Build(new[] { "a", "b" });
        var path = new[] { new MerkleAuditStep(Sha256Hex("z"), true) };
        Assert.False(MerkleTreeBuilder.Verify("a", path, r.Root));
    }

    [Fact]
    public void Build_EmptyOrNull_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => MerkleTreeBuilder.Build(null!));
        Assert.Throws<ArgumentException>(() => MerkleTreeBuilder.Build(Array.Empty<string>()));
    }

    [Fact]
    public void Verify_NullArgs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() =>
            MerkleTreeBuilder.Verify(null!, new List<MerkleAuditStep>(), "root"));
        Assert.Throws<ArgumentNullException>(() =>
            MerkleTreeBuilder.Verify("a", null!, "root"));
    }
}
