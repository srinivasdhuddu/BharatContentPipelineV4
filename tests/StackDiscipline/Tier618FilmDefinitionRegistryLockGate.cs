// Bharat Cinema OS · Tier 6.18 — FilmDefinitionRegistry lock gate.
// Env: RUN_TIER6_18_FILM_DEFINITION_REGISTRY_LOCK=1
// Ns:  cinema.film.definition.registry
//
// Universalisation push: Film #1 becomes ROW #0 of a signed registry,
// never the only film Cinema OS can produce.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.FilmOne.V1;
using Xunit;

namespace StackDiscipline.Tier618FilmDefinitionRegistryLockGate;

public sealed class Tier618FilmDefinitionRegistryLockGate
{
    private const string Ns = "cinema.film.definition.registry";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_18_FILM_DEFINITION_REGISTRY_LOCK") == "1";

    private static FilmDefinition FilmTwoRow() =>
        FilmDefinitionRegistrySigner.BuildRow(
            filmId:               "f2-mr-arc-2027",
            title:                "Echoes of the Marathwada Reformer",
            nativityLaneTag:      "Marathi",
            protagonistName:      "Anjali Deshmukh",
            storyCategoryTag:     "T4",
            primaryFormatTag:     "F2",
            secondaryFormatTag:   "F20",
            renderTierTag:        "T1080",
            renderCostCeilingInr: 12000,
            targetRuntimeMinutes: 45,
            sequenceAnchors:      new[] { "S1 The Library", "S2 The Marches", "S3 The Verdict" },
            innovationsBound:     new[] { "I1 Adaptive crowd reactivity", "I2 Multilingual dub bus" });

    private static FilmDefinition FilmThreeRow() =>
        FilmDefinitionRegistrySigner.BuildRow(
            filmId:               "f3-pancham-2028",
            title:                "Pancham — A Song That Wouldn't End",
            nativityLaneTag:      "Hindi",
            protagonistName:      "Pancham Sinha",
            storyCategoryTag:     "T2",
            primaryFormatTag:     "F1",
            secondaryFormatTag:   "F18",
            renderTierTag:        "T1080",
            renderCostCeilingInr: 18000,
            targetRuntimeMinutes: 60,
            sequenceAnchors:      new[] { "S1 Tape Rolls", "S2 The Riff", "S3 The Crowd", "S4 The Silence" },
            innovationsBound:     new[] { "I1 Procedural raga score", "I2 Lipsync over native-language vowels" });

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => FilmDefinitionRegistrySigner.Ns.Should().Be(Ns);
    [Fact] public void Schemas_Pinned()
    {
        FilmDefinition.SchemaTag.Should().Be("cinema.film.definition.v1");
        FilmDefinitionRegistry.SchemaTag.Should().Be("cinema.film.definition.registry.v1");
    }
    [Fact] public void Min_Counts_Pinned()
    {
        FilmDefinition.MinSequenceCount.Should().Be(1);
        FilmDefinition.MinInnovations.Should().Be(1);
    }

    // ── film-one seed parity (universalisation guarantee) ────────────
    [Fact] public void Seed_FilmOne_Row_Matches_FilmIdentityAssembler_Verbatim()
    {
        if (!Active) return;
        var row = FilmDefinitionRegistrySigner.SeedFilmOne();
        row.FilmId              .Should().Be(FilmIdentityAssembler.FilmId);
        row.Title               .Should().Be(FilmIdentityAssembler.Title);
        row.NativityLaneTag     .Should().Be(FilmIdentityAssembler.NativityLaneTag);
        row.ProtagonistName     .Should().Be(FilmIdentityAssembler.ProtagonistName);
        row.StoryCategoryTag    .Should().Be(FilmIdentityAssembler.StoryCategoryTag);
        row.PrimaryFormatTag    .Should().Be(FilmIdentityAssembler.PrimaryFormatTag);
        row.SecondaryFormatTag  .Should().Be(FilmIdentityAssembler.SecondaryFormatTag);
        row.RenderTierTag       .Should().Be(FilmIdentityAssembler.RenderTierTag);
        row.RenderCostCeilingInr.Should().Be(FilmIdentityAssembler.RenderCostCeilingInr);
        row.TargetRuntimeMinutes.Should().Be(FilmIdentityAssembler.TargetRuntimeMinutes);
        row.SequenceAnchors.Length .Should().Be(6);
        row.InnovationsBound.Length.Should().Be(5);
        row.SequenceAnchors.Should().Equal(FilmIdentityAssembler.SequenceAnchors);
        row.InnovationsBound.Should().Equal(FilmIdentityAssembler.InnovationsBound);
    }

    [Fact] public void MintLocked_Round_Trip_Verifies_And_Has_One_Entry()
    {
        if (!Active) return;
        var r = FilmDefinitionRegistrySigner.MintLocked(D, E, N);
        FilmDefinitionRegistrySigner.Verify(r, E, N).Should().BeTrue();
        r.EntryCount.Should().Be(1);
        r.Entries[0].FilmId.Should().Be(FilmIdentityAssembler.FilmId);
    }

    // ── universal-cinema multi-row registry ──────────────────────────
    [Fact] public void Mint_Universal_Three_Films_Verifies()
    {
        if (!Active) return;
        var rows = new[]
        {
            FilmDefinitionRegistrySigner.SeedFilmOne(),
            FilmTwoRow(),
            FilmThreeRow(),
        };
        var sorted = rows.OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        var reg = FilmDefinitionRegistrySigner.Mint(sorted, D, E, N);
        FilmDefinitionRegistrySigner.Verify(reg, E, N).Should().BeTrue();
        reg.EntryCount.Should().Be(3);
        reg.Entries.Select(e => e.FilmId).Should().BeInAscendingOrder(StringComparer.Ordinal);
    }

    [Fact] public void Lookup_Returns_Each_Film_By_Id()
    {
        if (!Active) return;
        var rows = new[]
        {
            FilmDefinitionRegistrySigner.SeedFilmOne(),
            FilmTwoRow(),
            FilmThreeRow(),
        }.OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        var reg = FilmDefinitionRegistrySigner.Mint(rows, D, E, N);

        FilmDefinitionRegistrySigner.Lookup(reg, FilmIdentityAssembler.FilmId).Title
            .Should().Be(FilmIdentityAssembler.Title);
        FilmDefinitionRegistrySigner.Lookup(reg, "f2-mr-arc-2027").NativityLaneTag
            .Should().Be("Marathi");
        FilmDefinitionRegistrySigner.Lookup(reg, "f3-pancham-2028").NativityLaneTag
            .Should().Be("Hindi");
    }

    [Fact] public void Lookup_Unknown_Id_Refused()
    {
        if (!Active) return;
        var reg = FilmDefinitionRegistrySigner.MintLocked(D, E, N);
        Action act = () => FilmDefinitionRegistrySigner.Lookup(reg, "f99-unknown");
        act.Should().Throw<InvalidOperationException>().WithMessage("*film-id-unknown*");
    }

    [Fact] public void Lookup_Blank_Id_Refused()
    {
        if (!Active) return;
        var reg = FilmDefinitionRegistrySigner.MintLocked(D, E, N);
        Action act = () => FilmDefinitionRegistrySigner.Lookup(reg, "   ");
        act.Should().Throw<InvalidOperationException>().WithMessage("*lookup-id-blank*");
    }

    // ── determinism ─────────────────────────────────────────────────
    [Fact] public void Mint_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var a = FilmDefinitionRegistrySigner.MintLocked(D, E, N);
        var b = FilmDefinitionRegistrySigner.MintLocked(D, E, N);
        a.RegistryHashBlake2b.Should().Be(b.RegistryHashBlake2b);
        a.EntriesMerkleBlake2b.Should().Be(b.EntriesMerkleBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    // ── tamper detection ────────────────────────────────────────────
    [Fact] public void Tampered_Entry_Field_Breaks_Verify()
    {
        if (!Active) return;
        var reg = FilmDefinitionRegistrySigner.MintLocked(D, E, N);
        var poisoned = reg.Entries[0] with { Title = "ATTACKER_TITLE" };
        var forged   = reg with { Entries = reg.Entries.SetItem(0, poisoned) };
        FilmDefinitionRegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_EntryHash_Breaks_Verify()
    {
        if (!Active) return;
        var reg = FilmDefinitionRegistrySigner.MintLocked(D, E, N);
        var poisoned = reg.Entries[0] with { EntryHashBlake2b = new string('0', 64) };
        var forged   = reg with { Entries = reg.Entries.SetItem(0, poisoned) };
        FilmDefinitionRegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Merkle_Breaks_Verify()
    {
        if (!Active) return;
        var reg = FilmDefinitionRegistrySigner.MintLocked(D, E, N);
        var forged = reg with { EntriesMerkleBlake2b = new string('A', 64) };
        FilmDefinitionRegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_EntryCount_Breaks_Verify()
    {
        if (!Active) return;
        var reg = FilmDefinitionRegistrySigner.MintLocked(D, E, N);
        var forged = reg with { EntryCount = reg.EntryCount + 1 };
        FilmDefinitionRegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Schema_Breaks_Verify()
    {
        if (!Active) return;
        var reg = FilmDefinitionRegistrySigner.MintLocked(D, E, N);
        var forged = reg with { Schema = "cinema.film.definition.registry.v2" };
        FilmDefinitionRegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }

    // ── validation refusals ─────────────────────────────────────────
    [Fact] public void BuildRow_Blank_FilmId_Refused()
    {
        if (!Active) return;
        Action act = () => FilmDefinitionRegistrySigner.BuildRow(
            "", "t", "n", "p", "sc", "pf", "sf", "rt", 1, 1,
            new[] { "S1" }, new[] { "I1" });
        act.Should().Throw<InvalidOperationException>().WithMessage("*film-id-blank*");
    }
    [Fact] public void BuildRow_Non_Positive_Cost_Refused()
    {
        if (!Active) return;
        Action act = () => FilmDefinitionRegistrySigner.BuildRow(
            "f", "t", "n", "p", "sc", "pf", "sf", "rt", 0, 1,
            new[] { "S1" }, new[] { "I1" });
        act.Should().Throw<InvalidOperationException>().WithMessage("*cost-non-positive*");
    }
    [Fact] public void BuildRow_Empty_Sequence_Anchors_Refused()
    {
        if (!Active) return;
        Action act = () => FilmDefinitionRegistrySigner.BuildRow(
            "f", "t", "n", "p", "sc", "pf", "sf", "rt", 1, 1,
            Array.Empty<string>(), new[] { "I1" });
        act.Should().Throw<InvalidOperationException>().WithMessage("*sequence-anchors-too-few*");
    }
    [Fact] public void Mint_Non_Strict_Ascending_FilmId_Refused()
    {
        if (!Active) return;
        var same = FilmDefinitionRegistrySigner.SeedFilmOne();
        Action act = () => FilmDefinitionRegistrySigner.Mint(new[] { same, same }, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*rows-not-strict-asc*");
    }
    [Fact] public void Mint_Empty_Rows_Refused()
    {
        if (!Active) return;
        Action act = () => FilmDefinitionRegistrySigner.Mint(
            Array.Empty<FilmDefinition>(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*rows-empty*");
    }

    // ── Law-15 backward-compat: FilmIdentityAssembler untouched ─────
    [Fact] public void FilmIdentityAssembler_Still_Verifies_Independently()
    {
        if (!Active) return;
        var receipt = FilmIdentityAssembler.Assemble();
        var signed  = FilmIdentityAssembler.Sign(receipt, D, E, N);
        FilmIdentityAssembler.Verify(signed, E, N).Should().BeTrue();
        // And the registry seed row's FilmId equals the legacy const.
        var row = FilmDefinitionRegistrySigner.SeedFilmOne();
        row.FilmId.Should().Be(signed.FilmId);
    }
}
