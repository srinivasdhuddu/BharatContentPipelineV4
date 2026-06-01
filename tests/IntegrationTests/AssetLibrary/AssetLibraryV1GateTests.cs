// AL1 gate suite — Asset Library v2 primitives.
//
// Covers:
//   • AssetKind3D enum + folder-name round-trip (11 KINDs)
//   • NativityFamilyTree (17 leaves, ancestor walk, leaves-under)
//   • AssetMetaV1Validator (positive + negative paths)
//   • AssetPathContract (build · validate · parse round-trip per kind/lang)
//
// Gate: ≥30 unit tests, round-trip parse(build(x))==x for every (kind, nativity,
// name, rev) triple covered.
//
// Run filter:
//   dotnet test --filter "FullyQualifiedName~AssetLibraryV1Gate"

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.NativityFamily;
using Xunit;

namespace IntegrationTests.AssetLibrary;

public class AssetLibraryV1GateTests
{
    private const string FixedRoot = @"C:\BharatPipeline\assets";
    private static readonly DateTime FixedUtc = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    // ─── AssetKind3D ──────────────────────────────────────────────────────────

    [Fact]
    public void AssetKind3D_HasExactly11Values()
    {
        Enum.GetValues<AssetKind3D>().Length.Should().Be(11);
        AssetKind3DExtensions.All.Count.Should().Be(11);
    }

    [Theory]
    [InlineData(AssetKind3D.Rig,        "rig")]
    [InlineData(AssetKind3D.EnvHdri,    "env_hdri")]
    [InlineData(AssetKind3D.Material,   "material")]
    [InlineData(AssetKind3D.NatureSet,  "nature_set")]
    [InlineData(AssetKind3D.Vfx,        "vfx")]
    [InlineData(AssetKind3D.Prop,       "prop")]
    [InlineData(AssetKind3D.Decal,      "decal")]
    [InlineData(AssetKind3D.Texture,    "texture")]
    [InlineData(AssetKind3D.Lut,        "lut")]
    [InlineData(AssetKind3D.RefPlate,   "refplate")]
    [InlineData(AssetKind3D.Sprite3D,   "sprite_3d")]
    public void AssetKind3D_FolderName_RoundTrip(AssetKind3D kind, string folder)
    {
        kind.ToFolderName().Should().Be(folder);
        AssetKind3DExtensions.TryFromFolderName(folder).Should().Be(kind);
    }

    [Fact]
    public void AssetKind3D_TryFromFolderName_UnknownReturnsNull()
    {
        AssetKind3DExtensions.TryFromFolderName("voice").Should().BeNull();
        AssetKind3DExtensions.TryFromFolderName("bgm").Should().BeNull();
        AssetKind3DExtensions.TryFromFolderName("").Should().BeNull();
    }

    // ─── NativityFamilyTree ───────────────────────────────────────────────────

    [Fact]
    public void NativityFamilyTree_HasExactly17Leaves()
    {
        NativityFamilyTree.AllBcp47Tags.Length.Should().Be(17);
    }

    [Fact]
    public void NativityFamilyTree_AllExpected17TagsPresent()
    {
        var expected = new[]
        {
            "hi-IN","bn-IN","mr-IN","gu-IN","pa-IN","or-IN",
            "te-IN","ta-IN","kn-IN","ml-IN",
            "en-US","fr-FR","ru-RU","zh-CN","ja-JP","ko-KR","ar-SA",
        };
        NativityFamilyTree.AllBcp47Tags.Should().BeEquivalentTo(expected);
    }

    [Theory]
    [InlineData("hi-IN", "universal/indic/indo-aryan/hi-IN")]
    [InlineData("te-IN", "universal/indic/dravidian/te-IN")]
    [InlineData("en-US", "universal/germanic/en-US")]
    [InlineData("fr-FR", "universal/romance/fr-FR")]
    [InlineData("ru-RU", "universal/slavic/ru-RU")]
    [InlineData("zh-CN", "universal/sinitic/zh-CN")]
    [InlineData("ja-JP", "universal/japonic/ja-JP")]
    [InlineData("ko-KR", "universal/koreanic/ko-KR")]
    [InlineData("ar-SA", "universal/semitic/ar-SA")]
    public void NativityFamilyTree_PathOf_Leaf(string bcp47, string expectedPath)
    {
        NativityFamilyTree.PathOf(bcp47).Should().Be(expectedPath);
    }

    [Fact]
    public void NativityFamilyTree_PathOf_UnknownThrows()
    {
        Action act = () => NativityFamilyTree.PathOf("xx-YY");
        act.Should().Throw<System.Collections.Generic.KeyNotFoundException>();
    }

    [Fact]
    public void NativityFamilyTree_IsKnownBcp47()
    {
        NativityFamilyTree.IsKnownBcp47("hi-IN").Should().BeTrue();
        NativityFamilyTree.IsKnownBcp47("xx-YY").Should().BeFalse();
        NativityFamilyTree.IsKnownBcp47("").Should().BeFalse();
    }

    [Fact]
    public void NativityFamilyTree_AncestorsOf_HiIN()
    {
        NativityFamilyTree.AncestorsOf("hi-IN").Should().Equal(
            "universal",
            "universal/indic",
            "universal/indic/indo-aryan",
            "universal/indic/indo-aryan/hi-IN");
    }

    [Fact]
    public void NativityFamilyTree_AncestorsOf_EnUS()
    {
        NativityFamilyTree.AncestorsOf("en-US").Should().Equal(
            "universal",
            "universal/germanic",
            "universal/germanic/en-US");
    }

    [Fact]
    public void NativityFamilyTree_LeavesUnder_IndoAryan()
    {
        NativityFamilyTree.LeavesUnder("universal/indic/indo-aryan")
            .Should().BeEquivalentTo("hi-IN","bn-IN","mr-IN","gu-IN","pa-IN","or-IN");
    }

    [Fact]
    public void NativityFamilyTree_LeavesUnder_Indic_Both()
    {
        NativityFamilyTree.LeavesUnder("universal/indic")
            .Should().BeEquivalentTo(
                "hi-IN","bn-IN","mr-IN","gu-IN","pa-IN","or-IN",
                "te-IN","ta-IN","kn-IN","ml-IN");
    }

    [Fact]
    public void NativityFamilyTree_LeavesUnder_Universal_Equals17()
    {
        NativityFamilyTree.LeavesUnder("universal").Length.Should().Be(17);
    }

    [Fact]
    public void NativityFamilyTree_LeavesUnder_UnknownReturnsEmpty()
    {
        NativityFamilyTree.LeavesUnder("does/not/exist").Should().BeEmpty();
    }

    // ─── AssetPathContract — build · validate · parse round-trip ──────────────

    public static System.Collections.Generic.IEnumerable<object[]> RoundTripCases()
    {
        // 11 kinds × 4 representative langs × 2 revisions × 1 file = 88 cases.
        var langs = new[] { "hi-IN", "te-IN", "en-US", "ja-JP" };
        foreach (var k in Enum.GetValues<AssetKind3D>())
            foreach (var l in langs)
                foreach (var rev in new[] { 1, 7 })
                    yield return new object[] { k, l, "krishna_warrior", rev, "main.bin" };
    }

    [Theory]
    [MemberData(nameof(RoundTripCases))]
    public void AssetPathContract_RoundTrip_BuildThenParse(
        AssetKind3D kind, string bcp47, string name, int rev, string file)
    {
        var path  = AssetPathContract.BuildCanonicalPath(FixedRoot, kind, bcp47, name, rev, file);
        var ok    = AssetPathContract.TryParseFromPath(FixedRoot, path, out var parts);
        ok.Should().BeTrue();
        parts.Should().NotBeNull();
        parts!.Kind.Should().Be(kind);
        parts.Bcp47.Should().Be(bcp47);
        parts.NativityFamilyPath.Should().Be(NativityFamilyTree.PathOf(bcp47));
        parts.Name.Should().Be(name);
        parts.Revision.Should().Be(rev);
        parts.FileName.Should().Be(file);
    }

    [Fact]
    public void AssetPathContract_BuildCanonicalPath_HiIN_RigShape()
    {
        var p = AssetPathContract.BuildCanonicalPath(
            FixedRoot, AssetKind3D.Rig, "hi-IN", "krishna", 1, "krishna.blend");
        p.Should().Be(Path.Combine(
            FixedRoot, "rig", "universal", "indic", "indo-aryan", "hi-IN",
            "krishna", "v1", "krishna.blend"));
    }

    [Fact]
    public void AssetPathContract_BuildCanonicalPath_EnUS_HdriShape()
    {
        var p = AssetPathContract.BuildCanonicalPath(
            FixedRoot, AssetKind3D.EnvHdri, "en-US", "kurukshetra_dawn", 3, "env.hdr");
        p.Should().Be(Path.Combine(
            FixedRoot, "env_hdri", "universal", "germanic", "en-US",
            "kurukshetra_dawn", "v3", "env.hdr"));
    }

    [Fact]
    public void AssetPathContract_BuildCanonicalPath_RejectsUppercase()
    {
        Action act = () => AssetPathContract.BuildCanonicalPath(
            FixedRoot, AssetKind3D.Rig, "hi-IN", "Krishna", 1, "x.blend");
        act.Should().Throw<ArgumentException>().WithMessage("*lowercase-snake*");
    }

    [Fact]
    public void AssetPathContract_BuildCanonicalPath_RejectsForbiddenChars()
    {
        Action act = () => AssetPathContract.BuildCanonicalPath(
            FixedRoot, AssetKind3D.Rig, "hi-IN", "krishna warrior", 1, "x.blend");
        act.Should().Throw<ArgumentException>().WithMessage("*forbidden character*");
    }

    [Fact]
    public void AssetPathContract_BuildCanonicalPath_RejectsZeroRevision()
    {
        Action act = () => AssetPathContract.BuildCanonicalPath(
            FixedRoot, AssetKind3D.Rig, "hi-IN", "krishna", 0, "x.blend");
        act.Should().Throw<ArgumentException>().WithMessage("*revision*≥*1*");
    }

    [Fact]
    public void AssetPathContract_BuildCanonicalPath_RejectsUnknownBcp47()
    {
        Action act = () => AssetPathContract.BuildCanonicalPath(
            FixedRoot, AssetKind3D.Rig, "xx-YY", "krishna", 1, "x.blend");
        act.Should().Throw<ArgumentException>().WithMessage("*unknown bcp47*");
    }

    [Fact]
    public void AssetPathContract_BuildCanonicalPath_RejectsFileNameWithSeparator()
    {
        Action act = () => AssetPathContract.BuildCanonicalPath(
            FixedRoot, AssetKind3D.Rig, "hi-IN", "krishna", 1, "sub/main.blend");
        act.Should().Throw<ArgumentException>().WithMessage("*path separators*");
    }

    [Fact]
    public void AssetPathContract_TryParseFromPath_RejectsOutsideRoot()
    {
        var ok = AssetPathContract.TryParseFromPath(
            FixedRoot,
            @"C:\Other\Place\rig\universal\indic\indo-aryan\hi-IN\krishna\v1\x.blend",
            out var parts);
        ok.Should().BeFalse();
        parts.Should().BeNull();
    }

    [Fact]
    public void AssetPathContract_TryParseFromPath_RejectsBadRevisionToken()
    {
        var bad = Path.Combine(FixedRoot, "rig", "universal", "germanic", "en-US",
                               "krishna", "vX", "krishna.blend");
        AssetPathContract.TryParseFromPath(FixedRoot, bad, out _).Should().BeFalse();
    }

    [Fact]
    public void AssetPathContract_TryParseFromPath_RejectsBadKindFolder()
    {
        var bad = Path.Combine(FixedRoot, "voice", "universal", "germanic", "en-US",
                               "narrator", "v1", "speech.wav");
        AssetPathContract.TryParseFromPath(FixedRoot, bad, out _).Should().BeFalse();
    }

    [Fact]
    public void AssetPathContract_TryParseFromPath_RejectsTruncatedPath()
    {
        var bad = Path.Combine(FixedRoot, "rig", "v1", "krishna.blend");
        AssetPathContract.TryParseFromPath(FixedRoot, bad, out _).Should().BeFalse();
    }

    [Fact]
    public void AssetPathContract_TryParseFromPath_RejectsMismatchedFamilyPath()
    {
        // hi-IN leaf placed under germanic ancestors → invalid (PathOf check fires)
        var bad = Path.Combine(FixedRoot, "rig", "universal", "germanic", "hi-IN",
                               "krishna", "v1", "krishna.blend");
        AssetPathContract.TryParseFromPath(FixedRoot, bad, out _).Should().BeFalse();
    }

    // ─── AssetMetaV1Validator ────────────────────────────────────────────────

    private static AssetMetaV1 ValidMeta() => new(
        AssetId: Guid.Parse("11111111-2222-3333-4444-555555555555"),
        Kind: AssetKind3D.Rig,
        Name: "krishna",
        Bcp47: "hi-IN",
        NativityFamilyPath: "universal/indic/indo-aryan/hi-IN",
        Revision: 1,
        Sha256: new string('a', 64),
        StyleHash: "default",
        CreatedAtUtc: FixedUtc,
        SchemaVersion: 1);

    [Fact]
    public void AssetMetaV1Validator_AcceptsCanonical()
    {
        AssetMetaV1Validator.Validate(ValidMeta()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void AssetMetaV1Validator_RejectsEmptyAssetId()
    {
        var m = ValidMeta() with { AssetId = Guid.Empty };
        AssetMetaV1Validator.Validate(m).IsValid.Should().BeFalse();
    }

    [Fact]
    public void AssetMetaV1Validator_RejectsUppercaseName()
    {
        var m = ValidMeta() with { Name = "Krishna" };
        AssetMetaV1Validator.Validate(m).IsValid.Should().BeFalse();
    }

    [Fact]
    public void AssetMetaV1Validator_RejectsUnknownBcp47()
    {
        var m = ValidMeta() with { Bcp47 = "xx-YY" };
        AssetMetaV1Validator.Validate(m).IsValid.Should().BeFalse();
    }

    [Fact]
    public void AssetMetaV1Validator_RejectsMismatchedFamilyPath()
    {
        var m = ValidMeta() with { NativityFamilyPath = "universal/germanic/en-US" };
        AssetMetaV1Validator.Validate(m).IsValid.Should().BeFalse();
    }

    [Fact]
    public void AssetMetaV1Validator_RejectsZeroRevision()
    {
        var m = ValidMeta() with { Revision = 0 };
        AssetMetaV1Validator.Validate(m).IsValid.Should().BeFalse();
    }

    [Fact]
    public void AssetMetaV1Validator_RejectsShortSha()
    {
        var m = ValidMeta() with { Sha256 = "abc123" };
        AssetMetaV1Validator.Validate(m).IsValid.Should().BeFalse();
    }

    [Fact]
    public void AssetMetaV1Validator_RejectsUppercaseSha()
    {
        var m = ValidMeta() with { Sha256 = new string('A', 64) };
        AssetMetaV1Validator.Validate(m).IsValid.Should().BeFalse();
    }

    [Fact]
    public void AssetMetaV1Validator_RejectsBadSchemaVersion()
    {
        var m = ValidMeta() with { SchemaVersion = 2 };
        AssetMetaV1Validator.Validate(m).IsValid.Should().BeFalse();
    }

    [Fact]
    public void AssetMetaV1Validator_VerdictReasonCarriesNs()
    {
        var m = ValidMeta() with { Sha256 = "" };
        var v = AssetMetaV1Validator.Validate(m);
        v.Reason.Should().Contain("asset.meta.v1");
    }

    [Fact]
    public void AssetPathContract_VerdictReasonCarriesNs()
    {
        var v = AssetPathContract.ValidateInputs(FixedRoot, "xx-YY", "krishna", 1, "x.blend");
        v.IsValid.Should().BeFalse();
        v.Reason.Should().Contain("asset.path.contract");
    }
}
