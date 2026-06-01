// E32 — Sense of Self journal.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.SelfJournal.V1;
using Xunit;

namespace IntegrationTests.SelfJournal;

[Trait("Phase", "Real-SelfJournal-E32")]
public sealed class SelfJournalTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const long T0 = 1_746_360_000_000_000L;

    private static SelfJournalEntry Entry(int idx, string prevHash)
        => SelfJournalEntrySigner.Sign(
            SelfJournalEntrySigner.Assemble(idx, T0 + idx, $"STORY-{idx}", "reflective",
                "learned this", "regret that", "next time differently", prevHash),
            D, E, N);

    private static ImmutableArray<SelfJournalEntry> Chain(int n)
    {
        var b = ImmutableArray.CreateBuilder<SelfJournalEntry>();
        string prev = "";
        for (int i = 0; i < n; i++) { var e = Entry(i, prev); b.Add(e); prev = e.EntryHashBlake2b; }
        return b.ToImmutable();
    }

    [Fact]
    public void Journal_Verifies()
    {
        var j = SelfJournalSigner.Sign(SelfJournalSigner.Assemble("owner-arjuna", Chain(3)), D, E, N);
        SelfJournalSigner.Verify(j, E, N).Should().BeTrue();
        j.Entries.Length.Should().Be(3);
        j.Schema.Should().Be(SelfJournalReceipt.SchemaTag);
    }

    [Fact]
    public void Every_Entry_Verifies()
    {
        foreach (var e in Chain(4)) SelfJournalEntrySigner.Verify(e, E, N).Should().BeTrue();
    }

    [Fact]
    public void Determinism()
    {
        var a = SelfJournalSigner.Sign(SelfJournalSigner.Assemble("o", Chain(3)), D, E, N);
        var b = SelfJournalSigner.Sign(SelfJournalSigner.Assemble("o", Chain(3)), D, E, N);
        a.JournalHashBlake2b.Should().Be(b.JournalHashBlake2b);
        a.JournalRootHashBlake2b.Should().Be(b.JournalRootHashBlake2b);
    }

    [Fact]
    public void Refuses_Genesis_With_Previous()
    {
        Action a = () => SelfJournalEntrySigner.Assemble(0, T0, "S", "m", "l", "r", "w", "NONEMPTY");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.self.journal.entry|genesis-previous-non-empty");
    }

    [Fact]
    public void Refuses_NonGenesis_Without_Previous()
    {
        Action a = () => SelfJournalEntrySigner.Assemble(1, T0, "S", "m", "l", "r", "w", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.self.journal.entry|non-genesis-previous-empty");
    }

    [Fact]
    public void Refuses_Negative_Entry_Index()
    {
        Action a = () => SelfJournalEntrySigner.Assemble(-1, T0, "S", "m", "l", "r", "w", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.self.journal.entry|entry-index-negative");
    }

    [Fact]
    public void Refuses_Empty_Story_Receipt_Hash()
    {
        Action a = () => SelfJournalEntrySigner.Assemble(0, T0, "", "m", "l", "r", "w", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.self.journal.entry|story-receipt-hash-empty");
    }

    [Fact]
    public void Journal_Refuses_Entries_Empty()
    {
        Action a = () => SelfJournalSigner.Assemble("o", ImmutableArray<SelfJournalEntry>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.self.journal|entries-empty");
    }

    [Fact]
    public void Journal_Refuses_Owner_Empty()
    {
        Action a = () => SelfJournalSigner.Assemble("", Chain(1));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.self.journal|owner-id-empty");
    }

    [Fact]
    public void Journal_Refuses_NonSequential_Index()
    {
        var c = Chain(3).ToBuilder();
        // entry 1 still has prev=entries[0].hash; flip index to 5
        c[1] = c[1] with { EntryIndex = 5 };
        Action a = () => SelfJournalSigner.Assemble("o", c.ToImmutable());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.self.journal|entry-index-non-sequential");
    }

    [Fact]
    public void Journal_Refuses_Broken_Previous()
    {
        var c = Chain(3).ToBuilder();
        c[2] = c[2] with { PreviousEntryHashBlake2b = "DEADBEEF" };
        Action a = () => SelfJournalSigner.Assemble("o", c.ToImmutable());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.self.journal|entry-previous-mismatch");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var j = SelfJournalSigner.Sign(SelfJournalSigner.Assemble("o", Chain(2)), D, E, N);
        SelfJournalSigner.Verify(j with { OwnerId = "alien" }, E, N).Should().BeFalse();
    }
}
