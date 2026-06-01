// E17.C4 — Canon lookup (KAN-283).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Canon.V1.Corpus;
using SharedLibrary.Intelligence.Canon.V1.Entry;
using SharedLibrary.Intelligence.Canon.V1.Link;
using SharedLibrary.Intelligence.Canon.V1.Lookup;
using Xunit;

namespace IntegrationTests.Canon;

[Trait("Phase", "Real-Canon-C4")]
public sealed class CanonLookupTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CanonEntry Entry(string id, string arch) =>
        CanonEntrySigner.Sign(CanonEntrySigner.Assemble(id, "bharat", arch, 0), D, E, N);

    private static CanonCorpus Corpus()
    {
        var entries = ImmutableArray.Create(
            Entry("rama", "archetype.hero"),
            Entry("sita", "archetype.partner"),
            Entry("hanuman", "archetype.hero"));
        var links = ImmutableArray<CanonLink>.Empty;
        return CanonCorpusSigner.Sign(CanonCorpusSigner.Assemble(entries, links, E, N), D, E, N);
    }

    [Fact]
    public void Match_Returns_Sorted()
    {
        var matches = CanonLookup.MatchByArchetype(Corpus(), "archetype.hero", E, N);
        matches.Length.Should().Be(2);
        matches[0].EntryId.Should().Be("hanuman");
        matches[1].EntryId.Should().Be("rama");
    }

    [Fact]
    public void Match_Empty_When_None_Match()
    {
        CanonLookup.MatchByArchetype(Corpus(), "archetype.villain", E, N).Length.Should().Be(0);
    }

    [Fact]
    public void Refuses_Corpus_Unsigned()
    {
        var c = Corpus() with { SignatureHex = "" };
        Action a = () => CanonLookup.MatchByArchetype(c, "archetype.hero", E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.lookup|corpus-unsigned");
    }

    [Fact]
    public void Refuses_Archetype_Tag_Empty()
    {
        Action a = () => CanonLookup.MatchByArchetype(Corpus(), "", E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.lookup|archetype-tag-empty");
    }

    [Fact]
    public void Determinism_Two_Calls_Identical()
    {
        var c = Corpus();
        var a = CanonLookup.MatchByArchetype(c, "archetype.hero", E, N);
        var b = CanonLookup.MatchByArchetype(c, "archetype.hero", E, N);
        a.Length.Should().Be(b.Length);
        for (int i = 0; i < a.Length; i++)
            a[i].EntryHashBlake2b.Should().Be(b[i].EntryHashBlake2b);
    }

    [Fact]
    public void Partner_Match_Returns_Single()
    {
        var m = CanonLookup.MatchByArchetype(Corpus(), "archetype.partner", E, N);
        m.Length.Should().Be(1);
        m[0].EntryId.Should().Be("sita");
    }
}
