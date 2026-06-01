// Bharat Cinema OS · Tier 6.8 — Bse Raga Catalogue lock gate.
// Env: RUN_TIER6_8_BSE_RAGA_CATALOGUE_LOCK=1
// (Class name uses "Catalogue" — no "live" substring.)
//
// Seals TASK_BHARAT_SCORE_ENGINE per-NativityLane raga catalogue +
// microtone tuning. Ns `cinema.bse.raga.catalogue`.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bse.V1.Raga;
using SharedLibrary.Intelligence.Cinema.V1;
using Xunit;

namespace StackDiscipline.Tier68BseRagaCatalogueLockGate;

public sealed class Tier68BseRagaCatalogueLockGate
{
    private const string Ns = "cinema.bse.raga.catalogue";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_8_BSE_RAGA_CATALOGUE_LOCK") == "1";

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Schema_Catalogue_Pinned() =>
        RagaCatalogue.SchemaTag.Should().Be("cinema.bse.raga.catalogue.v1");
    [Fact] public void Schema_Entry_Pinned() =>
        RagaEntry.SchemaTag.Should().Be("cinema.bse.raga.entry.v1");
    [Fact] public void Ns_Pinned() =>
        RagaCatalogueSigner.Ns.Should().Be(Ns);
    [Fact] public void Expected_Entry_Count_17() =>
        RagaCatalogue.ExpectedEntryCount.Should().Be(17);
    [Fact] public void Scale_Tone_Bounds_Pinned()
    {
        RagaEntry.ScaleToneMin.Should().Be(5);
        RagaEntry.ScaleToneMax.Should().Be(12);
        RagaEntry.OctaveCents.Should().Be(1200);
    }
    [Fact] public void Mood_Family_Enum_Contiguous_From_1()
    {
        ((int)RagaMoodFamily.Bhakti).Should().Be(1);
        ((int)RagaMoodFamily.Karuna).Should().Be(2);
        ((int)RagaMoodFamily.Veera).Should().Be(3);
        ((int)RagaMoodFamily.Shringara).Should().Be(4);
        ((int)RagaMoodFamily.Adbhuta).Should().Be(5);
        ((int)RagaMoodFamily.Shanta).Should().Be(6);
    }

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Mint_Verifies_All_17()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        cat.EntryCount.Should().Be(17);
        cat.Entries.Length.Should().Be(17);
        RagaCatalogueSigner.Verify(cat, E, N).Should().BeTrue();
    }

    [Fact] public void All_17_Lanes_Covered_Strictly_Ascending()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        for (int i = 0; i < cat.Entries.Length; i++)
        {
            cat.Entries[i].LaneOrdinal.Should().Be(i + 1); // 1..17 contiguous
        }
        var expectedTags = Enum.GetValues<NativityLane>().Select(l => l.Tag()).ToArray();
        cat.Entries.Select(e => e.LaneTag).Should().Equal(expectedTags);
    }

    [Fact] public void Each_Entry_Scale_Is_Ascending_And_Within_Octave()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        foreach (var e in cat.Entries)
        {
            e.ScaleCents[0].Should().Be(0);
            for (int i = 1; i < e.ScaleCents.Length; i++)
            {
                e.ScaleCents[i].Should().BeGreaterThan(e.ScaleCents[i - 1]);
                e.ScaleCents[i].Should().BeLessThan(RagaEntry.OctaveCents);
            }
            e.ScaleCents.Length.Should().BeInRange(RagaEntry.ScaleToneMin, RagaEntry.ScaleToneMax);
        }
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var a = RagaCatalogueSigner.MintLocked(D, E, N);
        var b = RagaCatalogueSigner.MintLocked(D, E, N);
        a.CatalogueHashBlake2b.Should().Be(b.CatalogueHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.EntriesMerkleBlake2b.Should().Be(b.EntriesMerkleBlake2b);
    }

    [Fact] public void Lookup_Telugu_Returns_Mohanam_Bhakti()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        var entry = RagaCatalogueSigner.LookupRaga(cat, NativityLane.N01Telugu);
        entry.LaneTag.Should().Be("N01");
        entry.RagaName.Should().Be("Mohanam");
        entry.MoodFamilyTag.Should().Be("bhakti");
        entry.ScaleCents.Length.Should().Be(5); // pentatonic
    }

    [Fact] public void Lookup_Hindi_Returns_Yaman_Shringara()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        var entry = RagaCatalogueSigner.LookupRaga(cat, NativityLane.N02Hindi);
        entry.RagaName.Should().Be("Yaman");
        entry.MoodFamilyTag.Should().Be("shringara");
        entry.ScaleCents.Length.Should().Be(7);
    }

    [Fact] public void Lookup_Sanskrit_Returns_Saraswati_Bhakti()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        var entry = RagaCatalogueSigner.LookupRaga(cat, NativityLane.N13Sanskrit);
        entry.RagaName.Should().Be("Saraswati");
        entry.MoodFamilyTag.Should().Be("bhakti");
    }

    [Fact] public void Lookup_English_Returns_Bilaval_Shanta_Secular()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        var entry = RagaCatalogueSigner.LookupRaga(cat, NativityLane.N12EnglishIN);
        entry.RagaName.Should().Be("Bilaval");
        entry.MoodFamilyTag.Should().Be("shanta");
    }

    [Fact] public void Entry_Hash_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        var tampered = cat.Entries.SetItem(0, cat.Entries[0] with {
            EntryHashBlake2b = new string('F', 64) });
        var bad = cat with { Entries = tampered };
        RagaCatalogueSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Raga_Name_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        // Change name without recomputing EntryHash — verify re-derives hash from
        // canonical inputs and rejects mismatch.
        var tampered = cat.Entries.SetItem(0, cat.Entries[0] with { RagaName = "FAKE_RAGA" });
        var bad = cat with { Entries = tampered };
        RagaCatalogueSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Catalogue_Merkle_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        var bad = cat with { EntriesMerkleBlake2b = new string('A', 64) };
        RagaCatalogueSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Catalogue_Sig_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        var bad = cat with { CatalogueHashBlake2b = new string('B', 64) };
        RagaCatalogueSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Lookup_Across_All_17_Lanes_Returns_Distinct_Names()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        var names = Enum.GetValues<NativityLane>()
            .Select(l => RagaCatalogueSigner.LookupRaga(cat, l).RagaName)
            .ToArray();
        names.Length.Should().Be(17);
        names.Distinct().Count().Should().BeGreaterThanOrEqualTo(15); // allow at most 2 shared raga names
    }

    [Fact] public void Bhakti_Family_Has_At_Least_Three_Lanes()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        var bhakti = cat.Entries.Count(e => e.MoodFamilyTag == "bhakti");
        bhakti.Should().BeGreaterThanOrEqualTo(3); // Telugu, Tamil, Odia, Sanskrit at minimum
    }

    [Fact] public void Karuna_Family_Has_At_Least_Three_Lanes()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        var karuna = cat.Entries.Count(e => e.MoodFamilyTag == "karuna");
        karuna.Should().BeGreaterThanOrEqualTo(3); // Kannada, Malayalam, Bengali, Urdu, Sinhala
    }

    [Fact] public void Microtone_Cents_Capture_Sruti_Approximation()
    {
        if (!Active) return;
        var cat = RagaCatalogueSigner.MintLocked(D, E, N);
        // Carnatic Bhairavi (Kannada N04) and Sindhi Bhairavi (Sinhala N16)
        // BOTH carry a komal-Ga (300 cents) and komal-Re (100 cents) —
        // characteristic plaintive sruti pattern.
        var bhairavi = RagaCatalogueSigner.LookupRaga(cat, NativityLane.N04Kannada);
        bhairavi.ScaleCents.Should().Contain(100); // komal Re
        bhairavi.ScaleCents.Should().Contain(300); // komal Ga
        var sindhi = RagaCatalogueSigner.LookupRaga(cat, NativityLane.N16Sinhala);
        sindhi.ScaleCents.Should().Contain(100);
        sindhi.ScaleCents.Should().Contain(300);
    }
}
