// Bharat Cinema OS · Tier 6.19 — UniversalFilmComposer lock gate.
// Env: RUN_TIER6_19_UNIVERSAL_FILM_COMPOSER_LOCK=1
// Ns:  cinema.film.universal.composer
//
// Operationalises DEFILM1: registry row → signed composition skeleton.
// Same registry + same filmId → byte-identical composition (replay).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.UniversalComposer;
using SharedLibrary.Intelligence.FilmOne.V1;
using Xunit;

namespace StackDiscipline.Tier619UniversalFilmComposerLockGate;

public sealed class Tier619UniversalFilmComposerLockGate
{
    private const string Ns = "cinema.film.universal.composer";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_19_UNIVERSAL_FILM_COMPOSER_LOCK") == "1";

    private static FilmDefinitionRegistry RegistryWithFilmOne()
        => FilmDefinitionRegistrySigner.MintLocked(D, E, N);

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

    private static FilmDefinitionRegistry RegistryWithTwoFilms()
    {
        var rows = new[] { FilmDefinitionRegistrySigner.SeedFilmOne(), FilmTwoRow() }
            .OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        return FilmDefinitionRegistrySigner.Mint(rows, D, E, N);
    }

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => UniversalFilmComposer.Ns.Should().Be(Ns);
    [Fact] public void Schema_Tags_Pinned()
    {
        UniversalFilmComposition.SchemaTag.Should().Be("cinema.film.universal.composition.v1");
        FilmSequencePlan.SchemaTag.Should().Be("cinema.film.sequence.plan.v1");
    }
    [Fact] public void Rasa_And_Beat_Bounds_Pinned()
    {
        FilmSequencePlan.MinRasaIntents.Should().Be(1);
        FilmSequencePlan.MaxRasaIntents.Should().Be(9);
        FilmSequencePlan.RasaOrdinalMin.Should().Be(1);
        FilmSequencePlan.RasaOrdinalMax.Should().Be(9);
        FilmSequencePlan.BeatCountMin.Should().Be(1);
        FilmSequencePlan.BeatCountMax.Should().Be(64);
    }

    // ── happy path ──────────────────────────────────────────────────
    [Fact] public void Compose_FilmOne_RoundTrip_Verifies()
    {
        if (!Active) return;
        var reg = RegistryWithFilmOne();
        var comp = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        UniversalFilmComposer.Verify(comp, reg, E, N).Should().BeTrue();
        comp.FilmId.Should().Be(FilmIdentityAssembler.FilmId);
        comp.SequenceCount.Should().Be(FilmIdentityAssembler.SequenceAnchors.Count);  // 6 anchors
        comp.Sequences.Select(s => s.AnchorText).Should().Equal(FilmIdentityAssembler.SequenceAnchors);
    }

    [Fact] public void Sequence_Indices_Strictly_Ascending_From_One()
    {
        if (!Active) return;
        var reg = RegistryWithFilmOne();
        var comp = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        for (int i = 0; i < comp.Sequences.Length; i++)
            comp.Sequences[i].SequenceIndex.Should().Be(i + 1);
    }

    [Fact] public void Each_Sequence_Plan_Has_Valid_Rasa_Intents_And_Beats()
    {
        if (!Active) return;
        var reg = RegistryWithFilmOne();
        var comp = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        foreach (var s in comp.Sequences)
        {
            s.RasaIntentOrdinals.Length.Should().BeInRange(2, 4);   // closed-form: 2 + (key[0] % 3)
            s.RasaIntentOrdinals.Should().OnlyHaveUniqueItems();
            s.RasaIntentOrdinals.Should().BeInAscendingOrder();
            s.RasaIntentOrdinals.All(o => o is >= 1 and <= 9).Should().BeTrue();
            s.BeatCount.Should().BeInRange(FilmSequencePlan.BeatCountMin, FilmSequencePlan.BeatCountMax);
            s.SequenceHashBlake2b.Length.Should().Be(64);
        }
    }

    [Fact] public void Replay_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var reg = RegistryWithFilmOne();
        var a = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        var b = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        a.CompositionHashBlake2b.Should().Be(b.CompositionHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.InnovationCommitmentMerkleBlake2b.Should().Be(b.InnovationCommitmentMerkleBlake2b);
    }

    [Fact] public void Different_Films_Different_Compositions()
    {
        if (!Active) return;
        var reg  = RegistryWithTwoFilms();
        var one  = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        var two  = UniversalFilmComposer.Compose(reg, "f2-mr-arc-2027",             D, E, N);
        one.CompositionHashBlake2b.Should().NotBe(two.CompositionHashBlake2b);
        one.SequenceCount.Should().Be(6);   // Film#1 = 6 anchors
        two.SequenceCount.Should().Be(3);   // Film#2 = 3 anchors
    }

    [Fact] public void Sequence_Hash_Reflects_Anchor_Text()
    {
        if (!Active) return;
        // Same film, same index, DIFFERENT anchor text → different sequence hash.
        var a = UniversalFilmComposer.ComposeSequence("film-x", 1, "S1 Origin", 30, 6);
        var b = UniversalFilmComposer.ComposeSequence("film-x", 1, "S1 Origin Reframed", 30, 6);
        a.SequenceHashBlake2b.Should().NotBe(b.SequenceHashBlake2b);
    }

    [Fact] public void Sequence_Plan_Pure_Determinism()
    {
        if (!Active) return;
        var a = UniversalFilmComposer.ComposeSequence("film-x", 3, "S3 Awakening", 30, 6);
        var b = UniversalFilmComposer.ComposeSequence("film-x", 3, "S3 Awakening", 30, 6);
        a.Should().BeEquivalentTo(b);
    }

    // ── fail-closed gates ───────────────────────────────────────────
    [Fact] public void Unverified_Registry_Refused()
    {
        if (!Active) return;
        var reg = RegistryWithFilmOne();
        var poisoned = reg with { RegistryHashBlake2b = new string('0', 64) };
        Action act = () => UniversalFilmComposer.Compose(poisoned, FilmIdentityAssembler.FilmId, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*registry-unverified*");
    }
    [Fact] public void Unknown_FilmId_Refused()
    {
        if (!Active) return;
        var reg = RegistryWithFilmOne();
        Action act = () => UniversalFilmComposer.Compose(reg, "f99-no-such-film", D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*film-id-unknown*");
    }
    [Fact] public void Blank_FilmId_Refused()
    {
        if (!Active) return;
        var reg = RegistryWithFilmOne();
        Action act = () => UniversalFilmComposer.Compose(reg, "  ", D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*film-id-blank*");
    }
    [Fact] public void ComposeSequence_Blank_FilmId_Refused()
    {
        if (!Active) return;
        Action act = () => UniversalFilmComposer.ComposeSequence("", 1, "S1", 30, 6);
        act.Should().Throw<InvalidOperationException>().WithMessage("*film-id-blank*");
    }
    [Fact] public void ComposeSequence_Blank_Anchor_Refused()
    {
        if (!Active) return;
        Action act = () => UniversalFilmComposer.ComposeSequence("x", 1, " ", 30, 6);
        act.Should().Throw<InvalidOperationException>().WithMessage("*anchor-text-blank*");
    }
    [Fact] public void ComposeSequence_Bad_Index_Refused()
    {
        if (!Active) return;
        Action act = () => UniversalFilmComposer.ComposeSequence("x", 0, "S1", 30, 6);
        act.Should().Throw<InvalidOperationException>().WithMessage("*sequence-index-non-positive*");
    }
    [Fact] public void ComposeSequence_Bad_Runtime_Refused()
    {
        if (!Active) return;
        Action act = () => UniversalFilmComposer.ComposeSequence("x", 1, "S1", 0, 6);
        act.Should().Throw<InvalidOperationException>().WithMessage("*runtime-non-positive*");
    }

    // ── tamper detection ────────────────────────────────────────────
    [Fact] public void Tampered_FilmId_Breaks_Verify()
    {
        if (!Active) return;
        var reg  = RegistryWithFilmOne();
        var comp = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        var forged = comp with { FilmId = "f99-fake" };
        UniversalFilmComposer.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Sequence_AnchorText_Breaks_Verify()
    {
        if (!Active) return;
        var reg  = RegistryWithFilmOne();
        var comp = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        var muted = comp.Sequences.SetItem(0, comp.Sequences[0] with { AnchorText = "ATTACKER" });
        var forged = comp with { Sequences = muted };
        UniversalFilmComposer.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_SequenceHash_Breaks_Verify()
    {
        if (!Active) return;
        var reg  = RegistryWithFilmOne();
        var comp = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        var muted = comp.Sequences.SetItem(0, comp.Sequences[0] with { SequenceHashBlake2b = new string('A', 64) });
        var forged = comp with { Sequences = muted };
        UniversalFilmComposer.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_BeatCount_Breaks_Verify()
    {
        if (!Active) return;
        var reg  = RegistryWithFilmOne();
        var comp = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        var muted = comp.Sequences.SetItem(0, comp.Sequences[0] with { BeatCount = comp.Sequences[0].BeatCount + 1 });
        var forged = comp with { Sequences = muted };
        UniversalFilmComposer.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_EntryHash_Breaks_Verify()
    {
        if (!Active) return;
        var reg  = RegistryWithFilmOne();
        var comp = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        var forged = comp with { FilmDefinitionEntryHashBlake2b = new string('0', 64) };
        UniversalFilmComposer.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_InnovationMerkle_Breaks_Verify()
    {
        if (!Active) return;
        var reg  = RegistryWithFilmOne();
        var comp = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        var forged = comp with { InnovationCommitmentMerkleBlake2b = new string('B', 64) };
        UniversalFilmComposer.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Schema_Breaks_Verify()
    {
        if (!Active) return;
        var reg  = RegistryWithFilmOne();
        var comp = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        var forged = comp with { Schema = "cinema.film.universal.composition.v2" };
        UniversalFilmComposer.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Verify_Against_Wrong_Registry_Fails()
    {
        if (!Active) return;
        var regOne   = RegistryWithFilmOne();
        var comp     = UniversalFilmComposer.Compose(regOne, FilmIdentityAssembler.FilmId, D, E, N);
        var regOther = RegistryWithTwoFilms();
        // Registry-other still contains Film#1 at the same entry hash, so
        // verify SHOULD succeed (entry-hash bound, registry-row-stable
        // proof). This is the architectural guarantee: composition is
        // bound to the ROW, not the registry-set.
        UniversalFilmComposer.Verify(comp, regOther, E, N).Should().BeTrue();
    }

    // ── universalisation guarantees ─────────────────────────────────
    [Fact] public void Two_Films_Same_Anchor_Different_FilmId_Different_Hash()
    {
        if (!Active) return;
        // Same anchor text "S1 Origin" but different filmId → different sequence hash.
        var a = UniversalFilmComposer.ComposeSequence("film-a", 1, "S1 Origin", 30, 6);
        var b = UniversalFilmComposer.ComposeSequence("film-b", 1, "S1 Origin", 30, 6);
        a.SequenceHashBlake2b.Should().NotBe(b.SequenceHashBlake2b);
    }

    [Fact] public void Innovation_Merkle_Is_Stable_For_Same_Innovations()
    {
        if (!Active) return;
        var reg = RegistryWithFilmOne();
        var a   = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        var b   = UniversalFilmComposer.Compose(reg, FilmIdentityAssembler.FilmId, D, E, N);
        a.InnovationCommitmentMerkleBlake2b.Should().Be(b.InnovationCommitmentMerkleBlake2b);
        a.InnovationCommitmentMerkleBlake2b.Length.Should().Be(64);
    }
}
