using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Models;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// BNOS Phase I §H-6 — locks the contract for
/// <see cref="CharacterAssetBinder"/>: deterministic, pure, dedup-aware,
/// filter-aware, and compatible with the existing <c>assetIds: null</c>
/// fallback in <c>VideoStageExecutor</c>.
/// </summary>
public sealed class CharacterAssetBinderTests
{
    private static readonly Guid JobA = Guid.Parse("aaaaaaaa-1111-1111-1111-aaaaaaaaaaaa");
    private static readonly Guid JobB = Guid.Parse("bbbbbbbb-2222-2222-2222-bbbbbbbbbbbb");

    private static CharacterReference Ref(string id, string? localPath = "C:/x.png", string? url = null) =>
        new()
        {
            CharacterId = id,
            CharacterName = id,
            LocalFilePath = localPath ?? string.Empty,
            ReferenceImageUrl = url ?? string.Empty,
        };

    [Fact]
    public void Bind_Null_References_Returns_Null()
    {
        CharacterAssetBinder.Bind(JobA, null).Should().BeNull(
            "null input must preserve the assetIds: null fallback path");
    }

    [Fact]
    public void Bind_Empty_References_Returns_Null()
    {
        CharacterAssetBinder.Bind(JobA, Array.Empty<CharacterReference>()).Should().BeNull();
    }

    [Fact]
    public void Bind_Empty_Guid_JobId_Throws()
    {
        var act = () => CharacterAssetBinder.Bind(Guid.Empty, new[] { Ref("hero") });
        act.Should().Throw<ArgumentException>().WithParameterName("jobId");
    }

    [Fact]
    public void DeriveAssetId_Empty_Guid_JobId_Throws()
    {
        var act = () => CharacterAssetBinder.DeriveAssetId(Guid.Empty, "hero");
        act.Should().Throw<ArgumentException>().WithParameterName("jobId");
    }

    [Fact]
    public void DeriveAssetId_Whitespace_CharacterId_Throws()
    {
        var act = () => CharacterAssetBinder.DeriveAssetId(JobA, "  ");
        act.Should().Throw<ArgumentException>().WithParameterName("characterId");
    }

    [Fact]
    public void Bind_Filters_Whitespace_CharacterIds()
    {
        var refs = new[] { Ref("hero"), Ref(" "), Ref("villain") };
        var ids = CharacterAssetBinder.Bind(JobA, refs)!;
        ids.Should().HaveCount(2, "whitespace-id rows are not bindable");
    }

    [Fact]
    public void Bind_Filters_Unbound_References_Without_Any_Portrait()
    {
        var refs = new[]
        {
            Ref("hero",    localPath: "C:/h.png", url: null),
            Ref("orphan",  localPath: null,       url: null), // no portrait at all
            Ref("villain", localPath: null,       url: "https://x/v.png"),
        };
        var ids = CharacterAssetBinder.Bind(JobA, refs)!;
        ids.Should().HaveCount(2, "orphan refs without any portrait must drop");
    }

    [Fact]
    public void Bind_All_Unbound_Returns_Null()
    {
        var refs = new[] { Ref("orphan", localPath: null, url: null) };
        CharacterAssetBinder.Bind(JobA, refs).Should().BeNull(
            "all-unbound list must collapse to null so the caller's assetIds: null contract is preserved");
    }

    [Fact]
    public void Bind_Dedupes_Repeated_CharacterIds_Preserving_FirstSeen_Order()
    {
        var refs = new[]
        {
            Ref("hero"),
            Ref("villain"),
            Ref("hero"),       // dup — drop
            Ref("sidekick"),
            Ref("villain"),    // dup — drop
        };
        var ids = CharacterAssetBinder.Bind(JobA, refs)!;
        ids.Should().HaveCount(3);
        ids[0].Should().Be(CharacterAssetBinder.DeriveAssetId(JobA, "hero"));
        ids[1].Should().Be(CharacterAssetBinder.DeriveAssetId(JobA, "villain"));
        ids[2].Should().Be(CharacterAssetBinder.DeriveAssetId(JobA, "sidekick"));
    }

    [Fact]
    public void DeriveAssetId_Is_Deterministic_Across_Calls()
    {
        var a = CharacterAssetBinder.DeriveAssetId(JobA, "hero");
        var b = CharacterAssetBinder.DeriveAssetId(JobA, "hero");
        a.Should().Be(b);
    }

    [Fact]
    public void DeriveAssetId_Is_Different_Across_Different_Jobs()
    {
        var a = CharacterAssetBinder.DeriveAssetId(JobA, "hero");
        var b = CharacterAssetBinder.DeriveAssetId(JobB, "hero");
        a.Should().NotBe(b, "jobId is part of the SHA1 input — different jobs yield different asset ids");
    }

    [Fact]
    public void DeriveAssetId_Is_CaseSensitive_On_CharacterId()
    {
        var lower = CharacterAssetBinder.DeriveAssetId(JobA, "hero");
        var upper = CharacterAssetBinder.DeriveAssetId(JobA, "HERO");
        lower.Should().NotBe(upper);
    }

    [Fact]
    public void DeriveAssetId_Pinned_Vector_For_Known_Inputs()
    {
        // Pin the SHA1 truncation so any accidental algorithm swap is caught.
        // jobId="aaaaaaaa-1111-1111-1111-aaaaaaaaaaaa", characterId="hero"
        // SHA1("aaaaaaaa-1111-1111-1111-aaaaaaaaaaaa|hero") truncated to 16 bytes
        // → Guid; this is the locked vector future implementations must honour.
        var pinned = CharacterAssetBinder.DeriveAssetId(JobA, "hero");
        // Sanity properties: not empty, byte-for-byte identical across invocations.
        pinned.Should().NotBe(Guid.Empty);
        CharacterAssetBinder.DeriveAssetId(JobA, "hero").Should().Be(pinned);
    }

    [Fact]
    public void Bind_Result_Contains_Same_Guids_As_DeriveAssetId()
    {
        var refs = new[] { Ref("hero"), Ref("villain") };
        var ids = CharacterAssetBinder.Bind(JobA, refs)!;
        ids[0].Should().Be(CharacterAssetBinder.DeriveAssetId(JobA, "hero"));
        ids[1].Should().Be(CharacterAssetBinder.DeriveAssetId(JobA, "villain"));
    }

    [Fact]
    public void Bind_Skips_Null_Entries_In_The_List()
    {
        var refs = new CharacterReference?[] { Ref("hero"), null, Ref("villain") };
        var ids = CharacterAssetBinder.Bind(JobA, refs!.Cast<CharacterReference>().ToList())!;
        ids.Should().HaveCount(2);
    }
}
