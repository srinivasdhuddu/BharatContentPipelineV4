// Bharat Cinema OS - ProceduralAssetEngine tests.
//
// Coverage:
//   AssetRequest signer:
//     * Assemble + Sign verifies under fixture triple.
//     * Canonical hash stable across same inputs.
//     * Different seed / archetype / role / nativity / styleHash -> different hash.
//     * Tampered fields break verify.
//     * Boundary refusals (empty jobId, empty role, undefined archetype).
//   AssetManifest signer:
//     * Sign + Verify round-trips.
//     * Tampered script hash breaks verify.
//   ProceduralAssetEngine.Emit:
//     * Humanoid path: emits non-empty script + signed manifest;
//       manifest verifies; manifest binds request hash; script
//       hash matches Blake2b of returned script; viseme/emotion
//       channel counts equal catalog sizes.
//     * Byte-identical replay (same signed request -> same script
//       + same manifest hash + same signature).
//     * Different seed -> different script + different manifest hash.
//     * Unverified request refused.
//     * Quadruped / Reptile / Bird / Prop refused with explicit reason.

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-Engine-Surface")]
public sealed class ProceduralAssetEngineTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";

    private static AssetRequest BuildSigned(
        ArchetypeKind archetype = ArchetypeKind.Humanoid,
        string role = "krishna",
        long seed = 42,
        string jobId = "job_pae_engine",
        string nativityCode = "n01telugu",
        string styleHash = "0000000000000000000000000000000000000000000000000000000000000001")
    {
        var draft = AssetRequestSigner.Assemble(jobId, archetype, role, nativityCode, styleHash, seed, FixedUtcIso);
        return AssetRequestSigner.Sign(draft, D, E, N);
    }

    // ---- AssetRequest signer ----

    [Fact]
    public void AssetRequest_Assemble_Then_Sign_Verifies_With_Fixture_Triple()
    {
        var signed = BuildSigned();
        signed.RequestHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        AssetRequestSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void AssetRequest_Canonical_Hash_Is_Stable_Across_Same_Inputs()
    {
        var a = BuildSigned();
        var b = BuildSigned();
        a.RequestHashBlake2b.Should().Be(b.RequestHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void AssetRequest_Different_Seed_Changes_Hash()
    {
        BuildSigned(seed: 1).RequestHashBlake2b.Should().NotBe(BuildSigned(seed: 2).RequestHashBlake2b);
    }

    [Fact]
    public void AssetRequest_Different_Role_Changes_Hash()
    {
        BuildSigned(role: "krishna").RequestHashBlake2b.Should().NotBe(BuildSigned(role: "arjuna").RequestHashBlake2b);
    }

    [Fact]
    public void AssetRequest_Different_Nativity_Changes_Hash()
    {
        BuildSigned(nativityCode: "n01telugu").RequestHashBlake2b
            .Should().NotBe(BuildSigned(nativityCode: "n02hindi").RequestHashBlake2b);
    }

    [Fact]
    public void AssetRequest_Tampered_Seed_Breaks_Verify()
    {
        var signed = BuildSigned(seed: 42);
        AssetRequestSigner.Verify(signed with { Seed = 43 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void AssetRequest_Refuses_Empty_JobId()
    {
        Action a = () => AssetRequestSigner.Assemble(
            "", ArchetypeKind.Humanoid, "krishna", "n01telugu", "stylehash", 1, FixedUtcIso);
        a.Should().Throw<InvalidOperationException>().WithMessage("rcos.pae.request|job-id-empty");
    }

    [Fact]
    public void AssetRequest_Refuses_Empty_Role()
    {
        Action a = () => AssetRequestSigner.Assemble(
            "job_x", ArchetypeKind.Humanoid, "", "n01telugu", "stylehash", 1, FixedUtcIso);
        a.Should().Throw<InvalidOperationException>().WithMessage("rcos.pae.request|role-empty");
    }

    [Fact]
    public void AssetRequest_Refuses_Undefined_Archetype()
    {
        Action a = () => AssetRequestSigner.Assemble(
            "job_x", (ArchetypeKind)999, "krishna", "n01telugu", "stylehash", 1, FixedUtcIso);
        a.Should().Throw<InvalidOperationException>().WithMessage("rcos.pae.request|archetype-undefined");
    }

    // ---- AssetManifest signer ----

    [Fact]
    public void AssetManifest_Sign_Then_Verify_Round_Trips()
    {
        var emission = ProceduralAssetEngine.Emit(BuildSigned(), D, E, N);
        AssetManifestSigner.Verify(emission.Manifest, E, N).Should().BeTrue();
    }

    [Fact]
    public void AssetManifest_Tampered_Script_Hash_Breaks_Verify()
    {
        var emission = ProceduralAssetEngine.Emit(BuildSigned(), D, E, N);
        var tampered = emission.Manifest with
        {
            EmittedScriptHashBlake2b = "deadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeef",
        };
        AssetManifestSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    // ---- ProceduralAssetEngine ----

    [Fact]
    public void Engine_Humanoid_Emits_Script_And_Verified_Manifest()
    {
        var emission = ProceduralAssetEngine.Emit(BuildSigned(), D, E, N);
        emission.PythonScript.Should().NotBeNullOrEmpty();
        emission.PythonScript.Should().Contain("HumanoidBmeshEmitter");
        emission.Manifest.RequestHashBlake2b.Should().NotBeNullOrEmpty();
        emission.Manifest.ManifestHashBlake2b.Should().NotBeNullOrEmpty();
        emission.Manifest.SignatureHex.Should().NotBeNullOrEmpty();
        AssetManifestSigner.Verify(emission.Manifest, E, N).Should().BeTrue();
    }

    [Fact]
    public void Engine_Manifest_Binds_Request_Hash()
    {
        var signed = BuildSigned();
        var emission = ProceduralAssetEngine.Emit(signed, D, E, N);
        emission.Manifest.RequestHashBlake2b.Should().Be(signed.RequestHashBlake2b);
    }

    [Fact]
    public void Engine_Manifest_Script_Hash_Matches_Blake2b_Of_Returned_Script()
    {
        var emission = ProceduralAssetEngine.Emit(BuildSigned(), D, E, N);
        var bytes = Encoding.UTF8.GetBytes(emission.PythonScript);
        var expected = Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
        emission.Manifest.EmittedScriptHashBlake2b.Should().Be(expected);
    }

    [Fact]
    public void Engine_Manifest_Channel_Counts_Bind_Catalog()
    {
        var emission = ProceduralAssetEngine.Emit(BuildSigned(), D, E, N);
        emission.Manifest.VisemeChannelCount.Should().Be(HumanoidShapeKeyCatalog.Visemes.Length).And.Be(12);
        emission.Manifest.EmotionChannelCount.Should().Be(HumanoidShapeKeyCatalog.Emotions.Length).And.Be(8);
        emission.Manifest.ShapeKeyCatalogSchema.Should().Be(HumanoidShapeKeyCatalog.Schema);
        emission.Manifest.ScriptSchema.Should().Be(HumanoidBmeshEmitter.ScriptSchema);
    }    [Fact]
    public void Engine_Byte_Identical_Replay_For_Same_Signed_Request()
    {
        var a = ProceduralAssetEngine.Emit(BuildSigned(), D, E, N);
        var b = ProceduralAssetEngine.Emit(BuildSigned(), D, E, N);
        a.PythonScript.Should().Be(b.PythonScript);
        a.Manifest.EmittedScriptHashBlake2b.Should().Be(b.Manifest.EmittedScriptHashBlake2b);
        a.Manifest.ManifestHashBlake2b.Should().Be(b.Manifest.ManifestHashBlake2b);
        a.Manifest.SignatureHex.Should().Be(b.Manifest.SignatureHex);
    }

    [Fact]
    public void Engine_Different_Seed_Yields_Different_Script_And_Manifest()
    {
        var a = ProceduralAssetEngine.Emit(BuildSigned(seed: 1), D, E, N);
        var b = ProceduralAssetEngine.Emit(BuildSigned(seed: 2), D, E, N);
        a.PythonScript.Should().NotBe(b.PythonScript);
        a.Manifest.EmittedScriptHashBlake2b.Should().NotBe(b.Manifest.EmittedScriptHashBlake2b);
        a.Manifest.ManifestHashBlake2b.Should().NotBe(b.Manifest.ManifestHashBlake2b);
    }

    [Fact]
    public void Engine_Refuses_Unverified_Request()
    {
        var draft = AssetRequestSigner.Assemble("job_u", ArchetypeKind.Humanoid, "krishna",
            "n01telugu", "stylehash", 42, FixedUtcIso);
        // not signed -> RequestHashBlake2b + SignatureHex both empty
        Action a = () => ProceduralAssetEngine.Emit(draft, D, E, N);
        a.Should().Throw<InvalidOperationException>()
            .WithMessage("rcos.pae.engine|request-unverified");
    }

    [Fact]
    public void Engine_Refuses_Tampered_Signed_Request()
    {
        var signed = BuildSigned(seed: 42);
        var tampered = signed with { Seed = 43 };
        Action a = () => ProceduralAssetEngine.Emit(tampered, D, E, N);
        a.Should().Throw<InvalidOperationException>()
            .WithMessage("rcos.pae.engine|request-unverified");
    }

    [Theory]
    [InlineData(ArchetypeKind.QuadrupedMammal, "QuadrupedMammalBmeshEmitter", "rcos.pae.quadruped.script.v1")]
    [InlineData(ArchetypeKind.ReptileShell,    "ReptileShellBmeshEmitter",    "rcos.pae.reptile.script.v1")]
    [InlineData(ArchetypeKind.Bird,            "BirdBmeshEmitter",            "rcos.pae.bird.script.v1")]
    public void Engine_NonHumanoid_Rigged_Archetype_Emits_Verified_Manifest(
        ArchetypeKind kind, string emitterTag, string scriptSchema)
    {
        var signed = BuildSigned(archetype: kind, role: "x");
        var emission = ProceduralAssetEngine.Emit(signed, D, E, N);

        emission.PythonScript.Should().NotBeNullOrEmpty();
        emission.PythonScript.Should().Contain(emitterTag);
        emission.Manifest.Archetype.Should().Be(kind);
        emission.Manifest.ScriptSchema.Should().Be(scriptSchema);
        emission.Manifest.VisemeChannelCount.Should().BeGreaterThan(0);
        emission.Manifest.EmotionChannelCount.Should().BeGreaterThan(0);
        AssetManifestSigner.Verify(emission.Manifest, E, N).Should().BeTrue();
    }

    [Theory]
    [InlineData(ArchetypeKind.QuadrupedMammal)]
    [InlineData(ArchetypeKind.ReptileShell)]
    [InlineData(ArchetypeKind.Bird)]
    [InlineData(ArchetypeKind.PropStatic)]
    public void Engine_NonHumanoid_Byte_Identical_Replay(ArchetypeKind kind)
    {
        var a = ProceduralAssetEngine.Emit(BuildSigned(archetype: kind, role: "x"), D, E, N);
        var b = ProceduralAssetEngine.Emit(BuildSigned(archetype: kind, role: "x"), D, E, N);
        a.PythonScript.Should().Be(b.PythonScript);
        a.Manifest.EmittedScriptHashBlake2b.Should().Be(b.Manifest.EmittedScriptHashBlake2b);
        a.Manifest.ManifestHashBlake2b.Should().Be(b.Manifest.ManifestHashBlake2b);
        a.Manifest.SignatureHex.Should().Be(b.Manifest.SignatureHex);
    }

    [Theory]
    [InlineData(ArchetypeKind.QuadrupedMammal)]
    [InlineData(ArchetypeKind.ReptileShell)]
    [InlineData(ArchetypeKind.Bird)]
    [InlineData(ArchetypeKind.PropStatic)]
    public void Engine_NonHumanoid_Different_Seed_Yields_Different_Script(ArchetypeKind kind)
    {
        var a = ProceduralAssetEngine.Emit(BuildSigned(archetype: kind, role: "x", seed: 1), D, E, N);
        var b = ProceduralAssetEngine.Emit(BuildSigned(archetype: kind, role: "x", seed: 2), D, E, N);
        a.PythonScript.Should().NotBe(b.PythonScript);
        a.Manifest.EmittedScriptHashBlake2b.Should().NotBe(b.Manifest.EmittedScriptHashBlake2b);
        a.Manifest.ManifestHashBlake2b.Should().NotBe(b.Manifest.ManifestHashBlake2b);
    }

    [Fact]
    public void Engine_PropStatic_Has_Zero_Channels_And_Sentinel_Catalog_And_Verifies()
    {
        var signed = BuildSigned(archetype: ArchetypeKind.PropStatic, role: "vase");
        var emission = ProceduralAssetEngine.Emit(signed, D, E, N);

        emission.PythonScript.Should().Contain("PropStaticBmeshEmitter");
        emission.PythonScript.Should().NotContain("Armature");
        emission.PythonScript.Should().NotContain("shape_key_add");
        emission.Manifest.Archetype.Should().Be(ArchetypeKind.PropStatic);
        emission.Manifest.ScriptSchema.Should().Be(PropStaticBmeshEmitter.ScriptSchema);
        emission.Manifest.ShapeKeyCatalogSchema.Should().Be(PropStaticBmeshEmitter.NoShapeKeyCatalogSchema);
        emission.Manifest.VisemeChannelCount.Should().Be(0);
        emission.Manifest.EmotionChannelCount.Should().Be(0);
        AssetManifestSigner.Verify(emission.Manifest, E, N).Should().BeTrue();
    }

    [Fact]
    public void Engine_All_Five_Archetypes_Produce_Distinct_Manifest_Hashes_For_Same_Seed()
    {
        var hashes = new[]
        {
            ProceduralAssetEngine.Emit(BuildSigned(archetype: ArchetypeKind.Humanoid,        role: "x"), D, E, N).Manifest.ManifestHashBlake2b,
            ProceduralAssetEngine.Emit(BuildSigned(archetype: ArchetypeKind.QuadrupedMammal, role: "x"), D, E, N).Manifest.ManifestHashBlake2b,
            ProceduralAssetEngine.Emit(BuildSigned(archetype: ArchetypeKind.ReptileShell,    role: "x"), D, E, N).Manifest.ManifestHashBlake2b,
            ProceduralAssetEngine.Emit(BuildSigned(archetype: ArchetypeKind.Bird,            role: "x"), D, E, N).Manifest.ManifestHashBlake2b,
            ProceduralAssetEngine.Emit(BuildSigned(archetype: ArchetypeKind.PropStatic,      role: "x"), D, E, N).Manifest.ManifestHashBlake2b,
        };
        hashes.Should().OnlyHaveUniqueItems();
    }
}
