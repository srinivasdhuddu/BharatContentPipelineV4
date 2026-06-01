// Bharat Cinema OS · Tier 6.21 — Cross-Film Resonance Graph.
//
// BEYOND-AIM novelty (not described in BharatCinemaOSAIM):
// a cinema-OS that is aware of how its OWN films echo each other.
//
// Given a verified FilmDefinitionRegistry with N >= 2 films, build a
// signed graph where every unordered pair (i,j) is an edge carrying
// four deterministic resonance scores plus a composite:
//
//   NativityScore     ∈ {0.0, 1.0}        — lane-tag exact match
//   StoryScore        ∈ {0.0, 1.0}        — story-cat exact match
//   FormatScore       ∈ {0.0, 0.5, 1.0}   — primary/primary=1.0,
//                                            primary∩secondary=0.5
//   InnovationJaccard ∈ [0.0, 1.0]        — |A∩B|/|A∪B|
//   CompositeScore    = avg of the four
//
// Pure-static. Deterministic. Law-15 additive — does NOT touch
// FilmDefinitionRegistrySigner / UniversalFilmComposerSigner.
//
// Reason-trace Ns "cinema.film.resonance.graph".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Film.V1.Resonance;

public sealed record FilmResonanceEdge(
    string FilmIdA,
    string FilmIdB,
    double NativityScore,
    double StoryScore,
    double FormatScore,
    double InnovationJaccard,
    double CompositeScore,
    string EdgeHashBlake2b)
{
    public const string SchemaTag = "cinema.film.resonance.edge.v1";
}

public sealed record FilmResonanceGraph(
    string                              Schema,
    int                                 FilmCount,
    int                                 EdgeCount,
    string                              RegistryHashBoundBlake2b,
    ImmutableArray<FilmResonanceEdge>   Edges,
    string                              EdgesMerkleBlake2b,
    string                              GraphHashBlake2b,
    string                              SignatureHex)
{
    public const string SchemaTag = "cinema.film.resonance.graph.v1";
    public const int    MinFilms  = 2;
}

public static class CrossFilmResonanceGraphSigner
{
    public const string Ns = "cinema.film.resonance.graph";

    public static FilmResonanceGraph Build(
        FilmDefinitionRegistry registry, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n))
            throw new InvalidOperationException(Reason("registry-unverified"));
        if (registry.Entries.Length < FilmResonanceGraph.MinFilms)
            throw new InvalidOperationException(Reason($"film-count-below-min|{registry.Entries.Length}|min={FilmResonanceGraph.MinFilms}"));

        // Deterministic order: by FilmId Ordinal asc (registry rows are
        // already ordered by ordinal-asc construction in Mint).
        var films = registry.Entries
            .OrderBy(f => f.FilmId, StringComparer.Ordinal)
            .ToList();

        var edges = new List<FilmResonanceEdge>(films.Count * (films.Count - 1) / 2);
        for (int i = 0; i < films.Count; i++)
        {
            for (int j = i + 1; j < films.Count; j++)
            {
                edges.Add(ComputeEdge(films[i], films[j]));
            }
        }
        // Stable ordering of edges: (FilmIdA, FilmIdB) Ordinal asc.
        edges = edges
            .OrderBy(e => e.FilmIdA, StringComparer.Ordinal)
            .ThenBy(e => e.FilmIdB, StringComparer.Ordinal)
            .ToList();

        var merkle = ComputeMerkle(edges);
        var draft  = new FilmResonanceGraph(
            Schema:                   FilmResonanceGraph.SchemaTag,
            FilmCount:                films.Count,
            EdgeCount:                edges.Count,
            RegistryHashBoundBlake2b: registry.RegistryHashBlake2b,
            Edges:                    edges.ToImmutableArray(),
            EdgesMerkleBlake2b:       merkle,
            GraphHashBlake2b:         "",
            SignatureHex:             "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            GraphHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(
        FilmResonanceGraph graph, FilmDefinitionRegistry registry, BigInteger eExp, BigInteger n)
    {
        if (graph is null || registry is null) return false;
        if (graph.Schema != FilmResonanceGraph.SchemaTag) return false;
        if (string.IsNullOrEmpty(graph.GraphHashBlake2b)) return false;
        if (string.IsNullOrEmpty(graph.SignatureHex)) return false;
        if (graph.Edges.IsDefault) return false;
        if (graph.FilmCount < FilmResonanceGraph.MinFilms) return false;
        if (graph.FilmCount != registry.EntryCount) return false;
        var expectedEdges = graph.FilmCount * (graph.FilmCount - 1) / 2;
        if (graph.EdgeCount != expectedEdges) return false;
        if (graph.Edges.Length != expectedEdges) return false;
        if (!string.Equals(graph.RegistryHashBoundBlake2b, registry.RegistryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n))
            return false;

        // Recompute every edge from the registry and confirm exact match.
        var films = registry.Entries.OrderBy(f => f.FilmId, StringComparer.Ordinal).ToList();
        var expected = new List<FilmResonanceEdge>(expectedEdges);
        for (int i = 0; i < films.Count; i++)
            for (int j = i + 1; j < films.Count; j++)
                expected.Add(ComputeEdge(films[i], films[j]));
        expected = expected
            .OrderBy(e => e.FilmIdA, StringComparer.Ordinal)
            .ThenBy(e => e.FilmIdB, StringComparer.Ordinal)
            .ToList();
        for (int k = 0; k < expected.Count; k++)
        {
            var a = expected[k]; var b = graph.Edges[k];
            if (a.FilmIdA != b.FilmIdA || a.FilmIdB != b.FilmIdB) return false;
            if (a.NativityScore     != b.NativityScore)     return false;
            if (a.StoryScore        != b.StoryScore)        return false;
            if (a.FormatScore       != b.FormatScore)       return false;
            if (a.InnovationJaccard != b.InnovationJaccard) return false;
            if (a.CompositeScore    != b.CompositeScore)    return false;
            if (!string.Equals(a.EdgeHashBlake2b, b.EdgeHashBlake2b, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        var expectedMerkle = ComputeMerkle(graph.Edges);
        if (!string.Equals(expectedMerkle, graph.EdgesMerkleBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var draft = graph with { GraphHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), graph.GraphHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + graph.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == msg;
    }

    public static FilmResonanceEdge EdgeBetween(
        FilmResonanceGraph graph, string filmIdA, string filmIdB)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (string.IsNullOrWhiteSpace(filmIdA))
            throw new InvalidOperationException(Reason("edge-film-a-blank"));
        if (string.IsNullOrWhiteSpace(filmIdB))
            throw new InvalidOperationException(Reason("edge-film-b-blank"));
        if (string.Equals(filmIdA, filmIdB, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("edge-self-loop"));
        var (lo, hi) = string.CompareOrdinal(filmIdA, filmIdB) <= 0
            ? (filmIdA, filmIdB)
            : (filmIdB, filmIdA);
        foreach (var e in graph.Edges)
            if (e.FilmIdA == lo && e.FilmIdB == hi) return e;
        throw new InvalidOperationException(Reason($"edge-not-found|{lo}|{hi}"));
    }

    // ── deterministic resonance ─────────────────────────────────────
    private static FilmResonanceEdge ComputeEdge(FilmDefinition x, FilmDefinition y)
    {
        // Canonicalise pair order by FilmId ordinal so edge identity is
        // symmetric in (x,y).
        var (a, b) = string.CompareOrdinal(x.FilmId, y.FilmId) <= 0 ? (x, y) : (y, x);

        double nativity = string.Equals(a.NativityLaneTag, b.NativityLaneTag, StringComparison.Ordinal) ? 1.0 : 0.0;
        double story    = string.Equals(a.StoryCategoryTag, b.StoryCategoryTag, StringComparison.Ordinal) ? 1.0 : 0.0;

        double format;
        if (string.Equals(a.PrimaryFormatTag, b.PrimaryFormatTag, StringComparison.Ordinal))
            format = 1.0;
        else if (string.Equals(a.PrimaryFormatTag, b.SecondaryFormatTag, StringComparison.Ordinal)
              || string.Equals(b.PrimaryFormatTag, a.SecondaryFormatTag, StringComparison.Ordinal))
            format = 0.5;
        else
            format = 0.0;

        // Innovation Jaccard over set membership (ordinal).
        var setA = new HashSet<string>(a.InnovationsBound, StringComparer.Ordinal);
        var setB = new HashSet<string>(b.InnovationsBound, StringComparer.Ordinal);
        var union = new HashSet<string>(setA, StringComparer.Ordinal);
        union.UnionWith(setB);
        int interCount = setA.Count(setB.Contains);
        double jaccard = union.Count == 0 ? 0.0 : (double)interCount / union.Count;

        double composite = (nativity + story + format + jaccard) / 4.0;

        var draft = new FilmResonanceEdge(
            FilmIdA:           a.FilmId,
            FilmIdB:           b.FilmId,
            NativityScore:     nativity,
            StoryScore:        story,
            FormatScore:       format,
            InnovationJaccard: jaccard,
            CompositeScore:    composite,
            EdgeHashBlake2b:   "");
        return draft with { EdgeHashBlake2b = ComputeEdgeHash(draft) };
    }

    private static string ComputeEdgeHash(FilmResonanceEdge e)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",             FilmResonanceEdge.SchemaTag);
            w.WriteString("film_id_a",          e.FilmIdA);
            w.WriteString("film_id_b",          e.FilmIdB);
            w.WriteString("nativity_score",     e.NativityScore    .ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("story_score",        e.StoryScore       .ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("format_score",       e.FormatScore      .ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("innovation_jaccard", e.InnovationJaccard.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("composite_score",    e.CompositeScore   .ToString("F17", CultureInfo.InvariantCulture));
            w.WriteEndObject();
        }
        var hash = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static byte[] CanonicalJson(FilmResonanceGraph g)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",              g.Schema);
            w.WriteNumber("film_count",          g.FilmCount);
            w.WriteNumber("edge_count",          g.EdgeCount);
            w.WriteString("registry_hash_bound", g.RegistryHashBoundBlake2b);
            w.WriteString("edges_merkle",        g.EdgesMerkleBlake2b);
            w.WriteStartArray("edges");
            foreach (var e in g.Edges)
            {
                w.WriteStartObject();
                w.WriteString("film_id_a",  e.FilmIdA);
                w.WriteString("film_id_b",  e.FilmIdB);
                w.WriteString("edge_hash",  e.EdgeHashBlake2b);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string ComputeMerkle(IReadOnlyList<FilmResonanceEdge> edges)
    {
        if (edges.Count == 0)
            return Convert.ToHexString(Blake2bHash.Hash(Array.Empty<byte>(), 32).Digest);
        var level = edges.Select(e => HexToBytes(e.EdgeHashBlake2b)).ToList();
        while (level.Count > 1)
        {
            var next = new List<byte[]>((level.Count + 1) / 2);
            for (int i = 0; i < level.Count; i += 2)
            {
                var left  = level[i];
                var right = (i + 1 < level.Count) ? level[i + 1] : level[i];
                var buf = new byte[left.Length + right.Length];
                Buffer.BlockCopy(left,  0, buf, 0,           left.Length);
                Buffer.BlockCopy(right, 0, buf, left.Length, right.Length);
                next.Add(Blake2bHash.Hash(buf, 32).Digest);
            }
            level = next;
        }
        return Convert.ToHexString(level[0]);
    }

    private static byte[] HexToBytes(string hex)
    {
        var b = new byte[hex.Length / 2];
        for (int i = 0; i < b.Length; i++)
            b[i] = byte.Parse(hex.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return b;
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
