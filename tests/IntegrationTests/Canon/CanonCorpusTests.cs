// E17.C3 — Canon corpus assembly (KAN-282).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Canon.V1.Corpus;
using SharedLibrary.Intelligence.Canon.V1.Entry;
using SharedLibrary.Intelligence.Canon.V1.Link;
using Xunit;

namespace IntegrationTests.Canon;

[Trait("Phase", "Real-Canon-C3")]
public sealed class CanonCorpusTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CanonEntry Entry(string id, string arch = "archetype.hero") =>
        CanonEntrySigner.Sign(CanonEntrySigner.Assemble(id, "bharat", arch, 100_000), D, E, N);

    private static CanonLink Link(string from, string to, long a = 100) =>
        CanonLinkSigner.Sign(CanonLinkSigner.Assemble(from, to, "echoes", a), D, E, N);

    private static CanonCorpus Signed()
    {
        var entries = ImmutableArray.Create(Entry("a"), Entry("b"), Entry("c"));
        var links = ImmutableArray.Create(Link("a", "b"), Link("b", "c"));
        return CanonCorpusSigner.Sign(CanonCorpusSigner.Assemble(entries, links, E, N), D, E, N);
    }

    [Fact] public void Signed_Verifies() => CanonCorpusSigner.Verify(Signed(), E, N).Should().BeTrue();

    [Fact] public void Refuses_Entries_Default()
    {
        Action a = () => CanonCorpusSigner.Assemble(default, ImmutableArray<CanonLink>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.corpus|entries-default");
    }

    [Fact] public void Refuses_Entries_Empty()
    {
        Action a = () => CanonCorpusSigner.Assemble(ImmutableArray<CanonEntry>.Empty, ImmutableArray<CanonLink>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.corpus|entries-empty");
    }

    [Fact] public void Refuses_Links_Default()
    {
        Action a = () => CanonCorpusSigner.Assemble(ImmutableArray.Create(Entry("a")), default, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.corpus|links-default");
    }

    [Fact] public void Refuses_Entry_Id_Duplicate()
    {
        var entries = ImmutableArray.Create(Entry("a"), Entry("a"));
        Action a = () => CanonCorpusSigner.Assemble(entries, ImmutableArray<CanonLink>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.corpus|entry-id-duplicate");
    }

    [Fact] public void Refuses_Entry_Unsigned()
    {
        var bad = Entry("a") with { SignatureHex = "" };
        Action a = () => CanonCorpusSigner.Assemble(ImmutableArray.Create(bad), ImmutableArray<CanonLink>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.corpus|entry-unsigned");
    }

    [Fact] public void Refuses_Link_Unsigned()
    {
        var entries = ImmutableArray.Create(Entry("a"), Entry("b"));
        var bad = Link("a", "b") with { SignatureHex = "" };
        Action a = () => CanonCorpusSigner.Assemble(entries, ImmutableArray.Create(bad), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.corpus|link-unsigned");
    }

    [Fact] public void Refuses_Link_References_Missing_Entry()
    {
        var entries = ImmutableArray.Create(Entry("a"), Entry("b"));
        var dangling = Link("a", "z");
        Action a = () => CanonCorpusSigner.Assemble(entries, ImmutableArray.Create(dangling), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.corpus|link-references-missing-entry");
    }

    [Fact] public void Tamper_Entry_Breaks_Verify()
    {
        var c = Signed();
        var t = c with { Entries = c.Entries.SetItem(0, c.Entries[0] with { ToneMicro = c.Entries[0].ToneMicro + 1 }) };
        CanonCorpusSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact] public void Determinism_Match()
    {
        var a = Signed();
        var b = Signed();
        a.CorpusHashBlake2b.Should().Be(b.CorpusHashBlake2b);
    }
}
