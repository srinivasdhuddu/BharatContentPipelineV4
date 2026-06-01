// Bharat Cinema OS · Tier 6.21 — CrossFilmResonanceGraph lock gate.
// Env: RUN_TIER6_21_CROSS_FILM_RESONANCE_LOCK=1
// Ns:  cinema.film.resonance.graph
//
// BEYOND-AIM novelty: cinema-OS aware of how its films echo each other.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Resonance;
using Xunit;

namespace StackDiscipline.Tier621CrossFilmResonanceLockGate;

public sealed class Tier621CrossFilmResonanceLockGate
{
    private const string Ns = "cinema.film.resonance.graph";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_21_CROSS_FILM_RESONANCE_LOCK") == "1";

    private static FilmDefinition Row(string id, string lane, string story,
                                      string primary, string secondary,
                                      params string[] innovations) =>
        FilmDefinitionRegistrySigner.BuildRow(
            filmId:               id,
            title:                $"Film {id}",
            nativityLaneTag:      lane,
            protagonistName:      $"Hero-{id}",
            storyCategoryTag:     story,
            primaryFormatTag:     primary,
            secondaryFormatTag:   secondary,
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
    [Fact] public void Ns_Pinned() => CrossFilmResonanceGraphSigner.Ns.Should().Be(Ns);
    [Fact] public void Schema_Tags_Pinned()
    {
        FilmResonanceEdge.SchemaTag .Should().Be("cinema.film.resonance.edge.v1");
        FilmResonanceGraph.SchemaTag.Should().Be("cinema.film.resonance.graph.v1");
        FilmResonanceGraph.MinFilms .Should().Be(2);
    }

    // ── happy paths ──────────────────────────────────────────────────
    [Fact] public void Two_Identical_Films_Yield_Composite_One()
    {
        if (!Active) return;
        var a = Row("aa", "Telugu", "T7", "F1", "F2", "i1", "i2");
        var b = Row("bb", "Telugu", "T7", "F1", "F2", "i1", "i2");
        var reg = RegOf(a, b);
        var g   = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        g.EdgeCount.Should().Be(1);
        g.Edges[0].NativityScore    .Should().Be(1.0);
        g.Edges[0].StoryScore       .Should().Be(1.0);
        g.Edges[0].FormatScore      .Should().Be(1.0);
        g.Edges[0].InnovationJaccard.Should().Be(1.0);
        g.Edges[0].CompositeScore   .Should().Be(1.0);
    }

    [Fact] public void Two_Disjoint_Films_Yield_Composite_Zero()
    {
        if (!Active) return;
        var a = Row("aa", "Telugu", "T7", "F1", "F2", "i1");
        var b = Row("bb", "Hindi",  "T4", "F3", "F4", "iX");
        var reg = RegOf(a, b);
        var g   = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        g.Edges[0].NativityScore    .Should().Be(0.0);
        g.Edges[0].StoryScore       .Should().Be(0.0);
        g.Edges[0].FormatScore      .Should().Be(0.0);
        g.Edges[0].InnovationJaccard.Should().Be(0.0);
        g.Edges[0].CompositeScore   .Should().Be(0.0);
    }

    [Fact] public void Format_Cross_Match_Yields_Half()
    {
        if (!Active) return;
        // A.Primary=F1 A.Secondary=F2 ; B.Primary=F2 B.Secondary=F9
        // B.Primary (F2) == A.Secondary (F2) → format=0.5
        var a = Row("aa", "Telugu", "T7", "F1", "F2", "i1");
        var b = Row("bb", "Hindi",  "T4", "F2", "F9", "iX");
        var reg = RegOf(a, b);
        var g   = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        g.Edges[0].FormatScore.Should().Be(0.5);
    }

    [Fact] public void Innovation_Jaccard_Computed_Correctly()
    {
        if (!Active) return;
        // |A∩B|=1 (i1 only), |A∪B|=3 (i1,i2,i3) → 1/3
        var a = Row("aa", "Telugu", "T7", "F1", "F2", "i1", "i2");
        var b = Row("bb", "Telugu", "T7", "F1", "F2", "i1", "i3");
        var reg = RegOf(a, b);
        var g   = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        g.Edges[0].InnovationJaccard.Should().BeApproximately(1.0/3.0, 1e-12);
    }

    [Fact] public void Three_Films_Yield_Three_Edges()
    {
        if (!Active) return;
        var a = Row("aa", "Telugu", "T7", "F1", "F2", "i1");
        var b = Row("bb", "Hindi",  "T4", "F3", "F4", "iX");
        var c = Row("cc", "Tamil",  "T7", "F1", "F9", "i1");
        var reg = RegOf(a, b, c);
        var g   = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        g.FilmCount.Should().Be(3);
        g.EdgeCount.Should().Be(3);
        g.Edges.Length.Should().Be(3);
        // edges ordered by (FilmIdA, FilmIdB) ordinal-asc
        g.Edges[0].FilmIdA.Should().Be("aa"); g.Edges[0].FilmIdB.Should().Be("bb");
        g.Edges[1].FilmIdA.Should().Be("aa"); g.Edges[1].FilmIdB.Should().Be("cc");
        g.Edges[2].FilmIdA.Should().Be("bb"); g.Edges[2].FilmIdB.Should().Be("cc");
    }

    [Fact] public void Replay_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var a = Row("aa", "Telugu", "T7", "F1", "F2", "i1");
        var b = Row("bb", "Hindi",  "T4", "F3", "F4", "iX");
        var reg = RegOf(a, b);
        var g1 = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var g2 = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        g1.GraphHashBlake2b  .Should().Be(g2.GraphHashBlake2b);
        g1.SignatureHex      .Should().Be(g2.SignatureHex);
        g1.EdgesMerkleBlake2b.Should().Be(g2.EdgesMerkleBlake2b);
    }

    [Fact] public void Round_Trip_Verifies()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"),
            Row("cc", "Tamil",  "T7", "F1", "F9", "i1"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        CrossFilmResonanceGraphSigner.Verify(g, reg, E, N).Should().BeTrue();
    }

    [Fact] public void EdgeBetween_Order_Independent()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var ab = CrossFilmResonanceGraphSigner.EdgeBetween(g, "aa", "bb");
        var ba = CrossFilmResonanceGraphSigner.EdgeBetween(g, "bb", "aa");
        ab.Should().BeEquivalentTo(ba);
    }

    [Fact] public void Composite_Score_Is_Average_Of_Four_Axes()
    {
        if (!Active) return;
        var a = Row("aa", "Telugu", "T7", "F1", "F2", "i1");
        var b = Row("bb", "Telugu", "T4", "F1", "F9", "i1"); // nat=1, story=0, fmt=1, jacc=1 → 0.75
        var reg = RegOf(a, b);
        var g   = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        g.Edges[0].CompositeScore.Should().BeApproximately(0.75, 1e-12);
    }

    // ── fail-closed gates ───────────────────────────────────────────
    [Fact] public void Refuses_Single_Film_Registry()
    {
        if (!Active) return;
        var reg = FilmDefinitionRegistrySigner.MintLocked(D, E, N); // 1 film
        Action act = () => CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*film-count-below-min*");
    }
    [Fact] public void Refuses_Unverified_Registry()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var poisoned = reg with { RegistryHashBlake2b = new string('0', 64) };
        Action act = () => CrossFilmResonanceGraphSigner.Build(poisoned, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*registry-unverified*");
    }
    [Fact] public void EdgeBetween_Blank_FilmId_Refused()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        Action act = () => CrossFilmResonanceGraphSigner.EdgeBetween(g, " ", "bb");
        act.Should().Throw<InvalidOperationException>().WithMessage("*edge-film-a-blank*");
    }
    [Fact] public void EdgeBetween_Self_Loop_Refused()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        Action act = () => CrossFilmResonanceGraphSigner.EdgeBetween(g, "aa", "aa");
        act.Should().Throw<InvalidOperationException>().WithMessage("*edge-self-loop*");
    }
    [Fact] public void EdgeBetween_Unknown_Refused()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        Action act = () => CrossFilmResonanceGraphSigner.EdgeBetween(g, "aa", "zz");
        act.Should().Throw<InvalidOperationException>().WithMessage("*edge-not-found*");
    }

    // ── tamper detection ────────────────────────────────────────────
    [Fact] public void Tampered_EdgeScore_Breaks_Verify()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var muted = g.Edges.SetItem(0, g.Edges[0] with { NativityScore = 1.0 });
        var forged = g with { Edges = muted };
        CrossFilmResonanceGraphSigner.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_GraphHash_Breaks_Verify()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var forged = g with { GraphHashBlake2b = new string('0', 64) };
        CrossFilmResonanceGraphSigner.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_RegistryBinding_Breaks_Verify()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var forged = g with { RegistryHashBoundBlake2b = new string('A', 64) };
        CrossFilmResonanceGraphSigner.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Merkle_Breaks_Verify()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var forged = g with { EdgesMerkleBlake2b = new string('C', 64) };
        CrossFilmResonanceGraphSigner.Verify(forged, reg, E, N).Should().BeFalse();
    }
    [Fact] public void Verify_Against_Different_Registry_Fails()
    {
        if (!Active) return;
        var reg1 = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg1, D, E, N);
        var reg2 = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("cc", "Tamil",  "T4", "F3", "F4", "iX"));
        CrossFilmResonanceGraphSigner.Verify(g, reg2, E, N).Should().BeFalse();
    }

    // ── invariants ──────────────────────────────────────────────────
    [Fact] public void All_Scores_In_Unit_Interval()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1", "i2"),
            Row("bb", "Telugu", "T4", "F1", "F9", "i1", "i3"),
            Row("cc", "Hindi",  "T7", "F2", "F1", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        foreach (var e in g.Edges)
        {
            e.NativityScore    .Should().BeInRange(0.0, 1.0);
            e.StoryScore       .Should().BeInRange(0.0, 1.0);
            e.FormatScore      .Should().BeInRange(0.0, 1.0);
            e.InnovationJaccard.Should().BeInRange(0.0, 1.0);
            e.CompositeScore   .Should().BeInRange(0.0, 1.0);
            e.EdgeHashBlake2b.Length.Should().Be(64);
        }
    }

    [Fact] public void Edges_Ordered_Deterministically()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("xx", "Telugu", "T7", "F1", "F2", "i1"),
            Row("aa", "Hindi",  "T4", "F3", "F4", "iX"),
            Row("mm", "Tamil",  "T7", "F1", "F9", "i1"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        for (int i = 1; i < g.Edges.Length; i++)
        {
            var cmp = string.CompareOrdinal(g.Edges[i-1].FilmIdA, g.Edges[i].FilmIdA);
            (cmp < 0 || (cmp == 0 && string.CompareOrdinal(g.Edges[i-1].FilmIdB, g.Edges[i].FilmIdB) < 0))
                .Should().BeTrue();
        }
    }

    [Fact] public void Edge_Hashes_All_Distinct_For_Different_Pairs()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"),
            Row("cc", "Tamil",  "T7", "F1", "F9", "iY"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        g.Edges.Select(e => e.EdgeHashBlake2b).Distinct().Count().Should().Be(g.Edges.Length);
    }
}
