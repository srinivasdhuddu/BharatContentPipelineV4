// Phase A5 (REAL_CINEMA_OS_LOCK_PLAN) — asset library gate.
// 1 character + 3 props + 3 environments; manifest Merkle-rooted + signed;
// loader rejects unsigned / tampered / mis-hashed payloads.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Runtime.Asset.V1;
using Xunit;

namespace IntegrationTests.Runtime.AssetV1;

[Trait("Phase", "Runtime-Asset-A5")]
public sealed class SeedAssetLibraryTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-12T12:00:00Z";

    [Fact]
    public void Seed_Library_Has_Exactly_One_Character_Three_Props_Three_Environments()
    {
        var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        built.Manifest.AssetCount.Should().Be(7);
        built.Manifest.Assets.Count(a => a.Kind == AssetKind.Character).Should().Be(1);
        built.Manifest.Assets.Count(a => a.Kind == AssetKind.Prop).Should().Be(3);
        built.Manifest.Assets.Count(a => a.Kind == AssetKind.Environment).Should().Be(3);
    }

    [Fact]
    public void Seed_Library_Names_Match_Lock_Plan()
    {
        var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        var names = built.Manifest.Assets.Select(a => a.Name).ToHashSet();
        names.Should().Contain(new[]
        {
            "protagonist", "sword", "lamp", "book",
            "battlefield", "temple-interior", "street"
        });
    }

    [Fact]
    public void Manifest_And_All_Assets_Verify()
    {
        var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        AssetLibraryManifestSigner.Verify(built.Manifest, E, N).Should().BeTrue();
        foreach (var a in built.Manifest.Assets)
            LibraryAssetSigner.Verify(a, E, N).Should().BeTrue();
    }

    [Fact]
    public void Build_Is_Deterministic_On_Replay()
    {
        var a = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        var b = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        a.Manifest.ManifestHashBlake2b.Should().Be(b.Manifest.ManifestHashBlake2b);
        a.Manifest.SignatureHex.Should().Be(b.Manifest.SignatureHex);
        a.Manifest.AssetsMerkleRootBlake2b.Should().Be(b.Manifest.AssetsMerkleRootBlake2b);
        for (int i = 0; i < a.Manifest.Assets.Length; i++)
            a.Manifest.Assets[i].AssetHashBlake2b.Should().Be(b.Manifest.Assets[i].AssetHashBlake2b);
    }

    [Fact]
    public void Loader_Returns_Asset_When_Everything_Matches()
    {
        var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        var asset = AssetLoader.Load(built.Manifest, built.Payloads, "prop-sword", E, N);
        asset.Name.Should().Be("sword");
        asset.Kind.Should().Be(AssetKind.Prop);
    }

    [Fact]
    public void Loader_Rejects_Missing_Payload()
    {
        var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        var stripped = built.Payloads
            .Where(kv => kv.Key != "prop-lamp")
            .ToDictionary(kv => kv.Key, kv => kv.Value);
        Action act = () => AssetLoader.Load(built.Manifest, stripped, "prop-lamp", E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*payload-missing:prop-lamp*");
    }

    [Fact]
    public void Loader_Rejects_Tampered_Payload_Bytes()
    {
        var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        var tampered = built.Payloads.ToDictionary(kv => kv.Key, kv => (byte[])kv.Value.ToArray());
        tampered["env-temple"][0] ^= 0xFF; // flip a byte
        Action act = () => AssetLoader.Load(built.Manifest, tampered, "env-temple", E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*payload-hash-mismatch:env-temple*");
    }

    [Fact]
    public void Loader_Rejects_Unknown_Asset_Id()
    {
        var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        Action act = () => AssetLoader.Load(built.Manifest, built.Payloads, "prop-ghost", E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*asset-not-in-manifest:prop-ghost*");
    }

    [Fact]
    public void Tampered_Asset_Hash_Breaks_Manifest_Verify()
    {
        var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        var badAsset = built.Manifest.Assets[0] with { Name = "ATTACKER" };
        var tampered = built.Manifest with
        {
            Assets = built.Manifest.Assets.SetItem(0, badAsset),
        };
        AssetLibraryManifestSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_Manifest_Signature_Fails_Verify()
    {
        var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        var tampered = built.Manifest with { LibraryId = "evil" };
        AssetLibraryManifestSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Manifest_Signer_Refuses_Unsigned_Asset()
    {
        var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);
        var unsigned = built.Manifest.Assets[0] with { AssetHashBlake2b = "", SignatureHex = "" };
        var bad = built.Manifest with
        {
            Assets = built.Manifest.Assets.SetItem(0, unsigned),
            ManifestHashBlake2b = "",
            SignatureHex = "",
        };
        Action act = () => AssetLibraryManifestSigner.Sign(bad, D, E, N, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*asset-not-verified*");
    }

    [Fact]
    public void Placeholder_Has_Honest_Tag_Header()
    {
        var bytes = DeterministicPlaceholderAsset.Build("x", AssetKind.Prop, "y", "f", "lic", "src://x");
        var head = System.Text.Encoding.UTF8.GetString(bytes, 0, "BCP-ASSET-STUB".Length);
        head.Should().Be("BCP-ASSET-STUB");
    }
}
