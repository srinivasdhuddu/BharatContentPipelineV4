// E6.A2 — Asset hash-keyed reuse closer (KAN-214).
//
// Charter:
//   §5 reason-trace echoes Ns; §6 sealed records (AssetDedupVerdict);
//   §7 pure-static (hash, key, auditor); §12 honest scope (no
//   registry mutation — pure functions over an immutable snapshot).

using System;
using System.Collections.Immutable;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Dedup;
using Xunit;

namespace IntegrationTests.AssetLibrary;

[Trait("Phase", "Real-A2")]
public class AssetDedupTests
{
    // ── AssetContentHash ─────────────────────────────────────────────────

    [Fact]
    public void ContentHash_EmptyBytes_KnownSha()
    {
        var hex = AssetContentHash.ComputeSha256Hex(Array.Empty<byte>());
        hex.Should().Be("E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855");
    }

    [Fact]
    public void ContentHash_IsDeterministic_AndUpperHex64()
    {
        var bytes = new byte[] { 1, 2, 3, 4, 5 };
        var a = AssetContentHash.ComputeSha256Hex(bytes);
        var b = AssetContentHash.ComputeSha256Hex(bytes);
        a.Should().Be(b);
        a.Length.Should().Be(64);
        a.Should().MatchRegex("^[0-9A-F]{64}$");
    }

    [Fact]
    public void ContentHash_OneBitFlip_ChangesDigest()
    {
        var a = AssetContentHash.ComputeSha256Hex(new byte[] { 0x00 });
        var b = AssetContentHash.ComputeSha256Hex(new byte[] { 0x01 });
        a.Should().NotBe(b);
    }

    [Fact]
    public void ContentHash_NullBytes_Throws()
    {
        FluentActions.Invoking(() => AssetContentHash.ComputeSha256Hex((byte[])null!))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ContentHash_NullPath_Throws()
    {
        FluentActions.Invoking(() => AssetContentHash.ComputeSha256Hex((string)null!))
            .Should().Throw<ArgumentNullException>();
    }

    // ── AssetDedupKey ─────────────────────────────────────────────────────

    [Fact]
    public void DedupKey_FormatIsKindPipeShaUpper()
    {
        var sha = new string('a', 64);
        var key = AssetDedupKey.Build(AssetKind3D.Rig, sha);
        key.Should().Be("rig|" + new string('A', 64));
    }

    [Fact]
    public void DedupKey_DifferentKind_ProducesDifferentKey()
    {
        var sha = new string('f', 64);
        var a = AssetDedupKey.Build(AssetKind3D.Rig, sha);
        var b = AssetDedupKey.Build(AssetKind3D.Prop, sha);
        a.Should().NotBe(b);
    }

    [Fact]
    public void DedupKey_BadShaLength_Throws()
    {
        FluentActions.Invoking(() => AssetDedupKey.Build(AssetKind3D.Rig, "ABCDEF"))
            .Should().Throw<ArgumentException>()
            .WithMessage("*bad-sha-length*");
    }

    [Fact]
    public void DedupKey_EmptySha_Throws()
    {
        FluentActions.Invoking(() => AssetDedupKey.Build(AssetKind3D.Rig, ""))
            .Should().Throw<ArgumentException>();
    }

    // ── AssetDedupAuditor ─────────────────────────────────────────────────

    [Fact]
    public void Audit_EmptyRegistry_NewAsset()
    {
        var sha = AssetContentHash.ComputeSha256Hex(new byte[] { 1 });
        var verdict = AssetDedupAuditor.Audit(
            ImmutableArray<(string, string)>.Empty,
            AssetKind3D.Rig,
            sha);

        verdict.Verdict.Should().Be(AssetDedupVerdict.VerdictNewAsset);
        verdict.Key.Should().StartWith("rig|");
        verdict.Reason.Should().Contain("cinema.assets.real.dedup.audit").And.Contain("new");
    }

    [Fact]
    public void Audit_SameBytes_Reuse()
    {
        var sha = AssetContentHash.ComputeSha256Hex(new byte[] { 7, 7, 7 });
        var key = AssetDedupKey.Build(AssetKind3D.Material, sha);
        var existing = ImmutableArray.Create<(string Key, string ExistingSha)>((key, sha));

        var verdict = AssetDedupAuditor.Audit(existing, AssetKind3D.Material, sha);

        verdict.Verdict.Should().Be(AssetDedupVerdict.VerdictReuse);
        verdict.Key.Should().Be(key);
        verdict.Reason.Should().Contain("reuse").And.Contain(key);
    }

    [Fact]
    public void Audit_DifferentBytes_SameKind_NewAsset_NoCollision()
    {
        var shaA = AssetContentHash.ComputeSha256Hex(new byte[] { 1 });
        var shaB = AssetContentHash.ComputeSha256Hex(new byte[] { 2 });
        var keyA = AssetDedupKey.Build(AssetKind3D.Prop, shaA);
        var existing = ImmutableArray.Create<(string Key, string ExistingSha)>((keyA, shaA));

        var verdict = AssetDedupAuditor.Audit(existing, AssetKind3D.Prop, shaB);

        verdict.Verdict.Should().Be(AssetDedupVerdict.VerdictNewAsset);
        verdict.Key.Should().NotBe(keyA);
    }

    [Fact]
    public void Audit_SameKey_DifferentSha_Collision()
    {
        // Construct a corrupted snapshot: same key, different sha.
        var sha = AssetContentHash.ComputeSha256Hex(new byte[] { 9 });
        var key = AssetDedupKey.Build(AssetKind3D.Rig, sha);
        var otherSha = AssetContentHash.ComputeSha256Hex(new byte[] { 10 });
        var corrupted = ImmutableArray.Create<(string Key, string ExistingSha)>((key, otherSha));

        var verdict = AssetDedupAuditor.Audit(corrupted, AssetKind3D.Rig, sha);

        verdict.Verdict.Should().Be(AssetDedupVerdict.VerdictCollision);
        verdict.Reason.Should().Contain("collision");
    }

    [Fact]
    public void Audit_IsDeterministic()
    {
        var sha = AssetContentHash.ComputeSha256Hex(new byte[] { 4 });
        var existing = ImmutableArray.Create<(string, string)>(
            (AssetDedupKey.Build(AssetKind3D.Texture, sha), sha));

        var v1 = AssetDedupAuditor.Audit(existing, AssetKind3D.Texture, sha);
        var v2 = AssetDedupAuditor.Audit(existing, AssetKind3D.Texture, sha);

        v1.Should().Be(v2);
    }

    [Fact]
    public void Audit_DefaultExistingArray_Throws()
    {
        var sha = AssetContentHash.ComputeSha256Hex(new byte[] { 1 });
        FluentActions.Invoking(() =>
                AssetDedupAuditor.Audit(default, AssetKind3D.Rig, sha))
            .Should().Throw<ArgumentException>()
            .WithMessage("*existing-array-default*");
    }

    [Fact]
    public void Audit_NullIncomingSha_Throws()
    {
        FluentActions.Invoking(() =>
                AssetDedupAuditor.Audit(
                    ImmutableArray<(string, string)>.Empty,
                    AssetKind3D.Rig,
                    null!))
            .Should().Throw<ArgumentException>();
    }
}
