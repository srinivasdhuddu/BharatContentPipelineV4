// Bharat Cinema OS · Tier 6.23 — InnovationCommitmentLedger lock gate.
// Env: RUN_TIER6_23_INNOVATION_LEDGER_LOCK=1
// Ns:  cinema.film.innovation.ledger

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Innovation;
using SharedLibrary.Intelligence.FilmOne.V1;
using Xunit;

namespace StackDiscipline.Tier623InnovationLedgerLockGate;

public sealed class Tier623InnovationLedgerLockGate
{
    private const string Ns = "cinema.film.innovation.ledger";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_23_INNOVATION_LEDGER_LOCK") == "1";

    private static FilmDefinition Row(string id, params string[] innovations) =>
        FilmDefinitionRegistrySigner.BuildRow(
            filmId:               id,
            title:                $"Film {id}",
            nativityLaneTag:      "Telugu",
            protagonistName:      $"Hero-{id}",
            storyCategoryTag:     "T7",
            primaryFormatTag:     "F1",
            secondaryFormatTag:   "F2",
            renderTierTag:        "T1080",
            renderCostCeilingInr: 10000,
            targetRuntimeMinutes: 30,
            sequenceAnchors:      new[] { "S1 Open" },
            innovationsBound:     innovations);

    private static FilmDefinitionRegistry RegOf(params FilmDefinition[] rows)
    {
        var ordered = rows.OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        return FilmDefinitionRegistrySigner.Mint(ordered, D, E, N);
    }

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => InnovationCommitmentLedgerSigner.Ns.Should().Be(Ns);
    [Fact] public void Schema_Tags_Pinned()
    {
        InnovationLedgerEntry.SchemaTag      .Should().Be("cinema.film.innovation.ledger.entry.v1");
        InnovationCommitmentLedger.SchemaTag .Should().Be("cinema.film.innovation.ledger.v1");
        InnovationCommitmentLedger.MinFilms  .Should().Be(1);
    }

    // ── happy paths ──────────────────────────────────────────────────
    [Fact] public void FilmOne_Registry_Has_All_Innovations_With_First_Appearance()
    {
        if (!Active) return;
        var reg = FilmDefinitionRegistrySigner.MintLocked(D, E, N); // Film#1 only
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        led.UniqueInnovationCount.Should().Be(FilmIdentityAssembler.InnovationsBound.Count);
        foreach (var e in led.Entries)
        {
            e.CarrierCount.Should().Be(1);
            e.FirstAppearanceFilmId.Should().Be(FilmIdentityAssembler.FilmId);
            e.CarrierFilmIds.Single().Should().Be(FilmIdentityAssembler.FilmId);
            e.EntryHashBlake2b.Length.Should().Be(64);
        }
    }

    [Fact] public void Entries_Ordered_By_Innovation_Text_Ordinal_Asc()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "zeta-effect", "alpha-mod"),
            Row("bb", "mid-tone-rev", "alpha-mod"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var texts = led.Entries.Select(e => e.InnovationText).ToList();
        texts.Should().BeInAscendingOrder(StringComparer.Ordinal);
    }

    [Fact] public void Shared_Innovation_Lists_Both_Carriers()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("bb", "shared", "only-bb"),
            Row("aa", "shared", "only-aa"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var shared = InnovationCommitmentLedgerSigner.LookupInnovation(led, "shared");
        shared.CarrierCount.Should().Be(2);
        shared.CarrierFilmIds.Should().Equal("aa", "bb"); // Ordinal-asc
        shared.FirstAppearanceFilmId.Should().Be("aa");   // smaller Ordinal
    }

    [Fact] public void Unique_Innovation_Has_Single_Carrier()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "shared", "only-aa"),
            Row("bb", "shared", "only-bb"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var only = InnovationCommitmentLedgerSigner.LookupInnovation(led, "only-aa");
        only.CarrierCount.Should().Be(1);
        only.CarrierFilmIds.Single().Should().Be("aa");
        only.FirstAppearanceFilmId.Should().Be("aa");
    }

    [Fact] public void Round_Trip_Verifies()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "i1", "i2"),
            Row("bb", "i2", "i3"),
            Row("cc", "i3", "i4"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        InnovationCommitmentLedgerSigner.Verify(led, reg, E, N).Should().BeTrue();
        led.UniqueInnovationCount.Should().Be(4);
    }

    [Fact] public void Replay_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "i1", "i2"),
            Row("bb", "i2", "i3"));
        var a = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var b = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        a.LedgerHashBlake2b   .Should().Be(b.LedgerHashBlake2b);
        a.SignatureHex        .Should().Be(b.SignatureHex);
        a.EntriesMerkleBlake2b.Should().Be(b.EntriesMerkleBlake2b);
    }

    [Fact] public void Ledger_Bound_To_Registry_Hash()
    {
        if (!Active) return;
        var reg = RegOf(Row("aa", "i1"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        led.RegistryHashBoundBlake2b.Should().Be(reg.RegistryHashBlake2b);
    }

    [Fact] public void First_Appearance_Independent_Of_Input_Row_Order()
    {
        if (!Active) return;
        // Mint two registries with the same films but different
        // insertion orders. Both should compute identical ledgers
        // because Mint orders by FilmId Ordinal anyway, but we
        // verify the registry-derived first-appearance is purely
        // ordinal-driven and stable.
        var reg1 = RegOf(Row("zz", "shared"), Row("aa", "shared"));
        var reg2 = RegOf(Row("aa", "shared"), Row("zz", "shared"));
        var l1 = InnovationCommitmentLedgerSigner.Build(reg1, D, E, N);
        var l2 = InnovationCommitmentLedgerSigner.Build(reg2, D, E, N);
        l1.Entries[0].FirstAppearanceFilmId.Should().Be("aa");
        l2.Entries[0].FirstAppearanceFilmId.Should().Be("aa");
        l1.LedgerHashBlake2b.Should().Be(l2.LedgerHashBlake2b);
    }

    // ── fail-closed gates ───────────────────────────────────────────
    [Fact] public void Refuses_Unverified_Registry()
    {
        if (!Active) return;
        var reg = RegOf(Row("aa", "i1"));
        var poisoned = reg with { RegistryHashBlake2b = new string('0', 64) };
        Action act = () => InnovationCommitmentLedgerSigner.Build(poisoned, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*registry-unverified*");
    }
    [Fact] public void Lookup_Blank_Refused()
    {
        if (!Active) return;
        var reg = RegOf(Row("aa", "i1"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        Action act = () => InnovationCommitmentLedgerSigner.LookupInnovation(led, "  ");
        act.Should().Throw<InvalidOperationException>().WithMessage("*lookup-blank*");
    }
    [Fact] public void Lookup_Unknown_Refused()
    {
        if (!Active) return;
        var reg = RegOf(Row("aa", "i1"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        Action act = () => InnovationCommitmentLedgerSigner.LookupInnovation(led, "nope");
        act.Should().Throw<InvalidOperationException>().WithMessage("*innovation-not-in-ledger*");
    }

    // ── tamper detection ────────────────────────────────────────────
    [Fact] public void Tampered_LedgerHash_Breaks_Verify()
    {
        if (!Active) return;
        var reg = RegOf(Row("aa", "i1"), Row("bb", "i2"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var forged = led with { LedgerHashBlake2b = new string('0', 64) };
        InnovationCommitmentLedgerSigner.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_FirstAppearance_Breaks_Verify()
    {
        if (!Active) return;
        var reg = RegOf(Row("aa", "shared"), Row("bb", "shared"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var muted = led.Entries.SetItem(0, led.Entries[0] with { FirstAppearanceFilmId = "zz" });
        var forged = led with { Entries = muted };
        InnovationCommitmentLedgerSigner.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_CarrierList_Breaks_Verify()
    {
        if (!Active) return;
        var reg = RegOf(Row("aa", "shared"), Row("bb", "shared"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var mutedCarriers = ImmutableArray.Create("aa"); // drop bb
        var muted = led.Entries.SetItem(0, led.Entries[0] with { CarrierFilmIds = mutedCarriers, CarrierCount = 1 });
        var forged = led with { Entries = muted };
        InnovationCommitmentLedgerSigner.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_RegistryBinding_Breaks_Verify()
    {
        if (!Active) return;
        var reg = RegOf(Row("aa", "i1"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var forged = led with { RegistryHashBoundBlake2b = new string('A', 64) };
        InnovationCommitmentLedgerSigner.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Merkle_Breaks_Verify()
    {
        if (!Active) return;
        var reg = RegOf(Row("aa", "i1"), Row("bb", "i2"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var forged = led with { EntriesMerkleBlake2b = new string('B', 64) };
        InnovationCommitmentLedgerSigner.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_InnovationText_Breaks_Verify()
    {
        if (!Active) return;
        var reg = RegOf(Row("aa", "i1"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var muted = led.Entries.SetItem(0, led.Entries[0] with { InnovationText = "stolen-rename" });
        var forged = led with { Entries = muted };
        InnovationCommitmentLedgerSigner.Verify(forged, reg, E, N).Should().BeFalse();
    }

    // ── invariants ──────────────────────────────────────────────────
    [Fact] public void All_Entry_Hashes_Distinct()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "i1", "i2", "i3"),
            Row("bb", "i4", "i5"),
            Row("cc", "i6"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        led.Entries.Select(e => e.EntryHashBlake2b).Distinct().Count().Should().Be(led.Entries.Length);
    }

    [Fact] public void Sum_Of_CarrierCounts_Matches_Total_InnovationOccurrences()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "shared", "only-aa"),
            Row("bb", "shared", "only-bb"),
            Row("cc", "shared"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        int totalOccurrences = reg.Entries.Sum(f => f.InnovationsBound.Length);
        led.Entries.Sum(e => e.CarrierCount).Should().Be(totalOccurrences);
    }

    [Fact] public void Carrier_Lists_All_Ordinal_Ascending()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("zz", "shared"),
            Row("aa", "shared"),
            Row("mm", "shared"));
        var led = InnovationCommitmentLedgerSigner.Build(reg, D, E, N);
        var e = InnovationCommitmentLedgerSigner.LookupInnovation(led, "shared");
        e.CarrierFilmIds.Should().Equal("aa", "mm", "zz");
    }
}
