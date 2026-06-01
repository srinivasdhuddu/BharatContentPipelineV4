// Bharat Cinema OS · Tier 6.18 — FilmDefinitionRegistry.
//
// DEFILM1 UNIVERSALISATION (Law-15 additive).
//
// Cinema OS is not Film #1. Cinema OS is the engine that produces ANY film.
// Tier 6.18 lifts the verbatim Film #1 constants out of being a hardcoded
// "the film" and onto a signed REGISTRY where Film #1 is row #0 — the
// first canonical row, never the only one.
//
// This file DOES NOT touch:
//   • src/SharedLibrary/Intelligence/FilmOne/V1/FilmIdentityAssembler.cs
//   • src/SharedLibrary/Intelligence/FilmOne/V1/FilmIdentityReceipt.cs
// Their const fields + Assemble()/Sign()/Verify() remain bit-for-bit
// untouched; pre-Tier-6.18 signed surfaces stay valid.
//
// What this file DOES:
//   • Defines sealed record FilmDefinition (one row).
//   • Defines sealed record FilmDefinitionRegistry (N rows + merkle + RSA).
//   • Pure-static FilmDefinitionRegistrySigner with:
//       - SeedFilmOne()      — emits the Film #1 row verbatim from
//                              FilmIdentityAssembler constants.
//       - MintLocked(...)    — registry containing exactly Film #1.
//       - Mint(rows,...)     — universal-cinema registry of N films.
//       - Verify(...)        — re-derives all per-row hashes + merkle.
//       - Lookup(reg, fid)   — fail-closed FilmId → FilmDefinition.
//
// Reason-trace Ns "cinema.film.definition.registry".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.FilmOne.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Film.V1.Definition;

// ── one film row ────────────────────────────────────────────────────
public sealed record FilmDefinition(
    string                  FilmId,
    string                  Title,
    string                  NativityLaneTag,
    string                  ProtagonistName,
    string                  StoryCategoryTag,
    string                  PrimaryFormatTag,
    string                  SecondaryFormatTag,
    string                  RenderTierTag,
    int                     RenderCostCeilingInr,
    int                     TargetRuntimeMinutes,
    ImmutableArray<string>  SequenceAnchors,
    ImmutableArray<string>  InnovationsBound,
    string                  EntryHashBlake2b)
{
    public const string SchemaTag        = "cinema.film.definition.v1";
    public const int    MinSequenceCount = 1;
    public const int    MinInnovations   = 1;
}

// ── registry ────────────────────────────────────────────────────────
public sealed record FilmDefinitionRegistry(
    string                            Schema,
    int                               EntryCount,
    string                            EntriesMerkleBlake2b,
    ImmutableArray<FilmDefinition>    Entries,
    string                            RegistryHashBlake2b,
    string                            SignatureHex)
{
    public const string SchemaTag = "cinema.film.definition.registry.v1";
}

public static class FilmDefinitionRegistrySigner
{
    public const string Ns = "cinema.film.definition.registry";

    // ── Film #1 row, materialised verbatim from FilmIdentityAssembler ──
    public static FilmDefinition SeedFilmOne()
    {
        return BuildRow(
            filmId:               FilmIdentityAssembler.FilmId,
            title:                FilmIdentityAssembler.Title,
            nativityLaneTag:      FilmIdentityAssembler.NativityLaneTag,
            protagonistName:      FilmIdentityAssembler.ProtagonistName,
            storyCategoryTag:     FilmIdentityAssembler.StoryCategoryTag,
            primaryFormatTag:     FilmIdentityAssembler.PrimaryFormatTag,
            secondaryFormatTag:   FilmIdentityAssembler.SecondaryFormatTag,
            renderTierTag:        FilmIdentityAssembler.RenderTierTag,
            renderCostCeilingInr: FilmIdentityAssembler.RenderCostCeilingInr,
            targetRuntimeMinutes: FilmIdentityAssembler.TargetRuntimeMinutes,
            sequenceAnchors:      (IReadOnlyList<string>)FilmIdentityAssembler.SequenceAnchors,
            innovationsBound:     (IReadOnlyList<string>)FilmIdentityAssembler.InnovationsBound);
    }

    /// <summary>
    /// Build one valid signed-shape row. EntryHash is populated; row is
    /// ready to be passed into Mint.
    /// </summary>
    public static FilmDefinition BuildRow(
        string filmId,
        string title,
        string nativityLaneTag,
        string protagonistName,
        string storyCategoryTag,
        string primaryFormatTag,
        string secondaryFormatTag,
        string renderTierTag,
        int    renderCostCeilingInr,
        int    targetRuntimeMinutes,
        IReadOnlyList<string> sequenceAnchors,
        IReadOnlyList<string> innovationsBound)
    {
        ValidateScalar(filmId,             "film-id-blank");
        ValidateScalar(title,              "title-blank");
        ValidateScalar(nativityLaneTag,    "nativity-blank");
        ValidateScalar(protagonistName,    "protagonist-blank");
        ValidateScalar(storyCategoryTag,   "story-cat-blank");
        ValidateScalar(primaryFormatTag,   "primary-format-blank");
        ValidateScalar(secondaryFormatTag, "secondary-format-blank");
        ValidateScalar(renderTierTag,      "render-tier-blank");
        if (renderCostCeilingInr <= 0) throw new InvalidOperationException(Reason("cost-non-positive"));
        if (targetRuntimeMinutes <= 0) throw new InvalidOperationException(Reason("runtime-non-positive"));

        ArgumentNullException.ThrowIfNull(sequenceAnchors);
        ArgumentNullException.ThrowIfNull(innovationsBound);
        if (sequenceAnchors.Count  < FilmDefinition.MinSequenceCount)
            throw new InvalidOperationException(Reason("sequence-anchors-too-few"));
        if (innovationsBound.Count < FilmDefinition.MinInnovations)
            throw new InvalidOperationException(Reason("innovations-too-few"));
        foreach (var a in sequenceAnchors)
            if (string.IsNullOrWhiteSpace(a)) throw new InvalidOperationException(Reason("sequence-anchor-blank"));
        foreach (var i in innovationsBound)
            if (string.IsNullOrWhiteSpace(i)) throw new InvalidOperationException(Reason("innovation-blank"));

        var draft = new FilmDefinition(
            FilmId:               filmId,
            Title:                title,
            NativityLaneTag:      nativityLaneTag,
            ProtagonistName:      protagonistName,
            StoryCategoryTag:     storyCategoryTag,
            PrimaryFormatTag:     primaryFormatTag,
            SecondaryFormatTag:   secondaryFormatTag,
            RenderTierTag:        renderTierTag,
            RenderCostCeilingInr: renderCostCeilingInr,
            TargetRuntimeMinutes: targetRuntimeMinutes,
            SequenceAnchors:      sequenceAnchors.ToImmutableArray(),
            InnovationsBound:     innovationsBound.ToImmutableArray(),
            EntryHashBlake2b:     "");
        var entryHash = ComputeEntryHash(draft);
        return draft with { EntryHashBlake2b = entryHash };
    }

    /// <summary>
    /// Locked Film #1 registry — sole entry is the canonical Film #1 row.
    /// </summary>
    public static FilmDefinitionRegistry MintLocked(BigInteger d, BigInteger eExp, BigInteger n)
        => Mint(new[] { SeedFilmOne() }, d, eExp, n);

    /// <summary>
    /// Universal-cinema registry — N films of any kind. Rows must be
    /// strictly-ascending unique by FilmId (ordinal).
    /// </summary>
    public static FilmDefinitionRegistry Mint(
        IReadOnlyList<FilmDefinition> rows, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) throw new InvalidOperationException(Reason("rows-empty"));

        string prev = "";
        var built = new List<FilmDefinition>(rows.Count);
        foreach (var raw in rows)
        {
            ArgumentNullException.ThrowIfNull(raw);
            if (string.CompareOrdinal(raw.FilmId, prev) <= 0)
                throw new InvalidOperationException(Reason($"rows-not-strict-asc|{raw.FilmId}"));
            prev = raw.FilmId;
            // re-derive entry hash to defend against caller-supplied tamper
            var fresh = raw with { EntryHashBlake2b = "" };
            var entryHash = ComputeEntryHash(fresh);
            built.Add(raw with { EntryHashBlake2b = entryHash });
        }

        var merkle = ComputeMerkle(built);
        var draft  = new FilmDefinitionRegistry(
            Schema:               FilmDefinitionRegistry.SchemaTag,
            EntryCount:           built.Count,
            EntriesMerkleBlake2b: merkle,
            Entries:              built.ToImmutableArray(),
            RegistryHashBlake2b:  "",
            SignatureHex:         "");
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            RegistryHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(FilmDefinitionRegistry r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != FilmDefinitionRegistry.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.RegistryHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (r.Entries.IsDefault || r.Entries.Length == 0) return false;
        if (r.EntryCount != r.Entries.Length) return false;

        string prev = "";
        foreach (var e in r.Entries)
        {
            if (e is null) return false;
            if (string.CompareOrdinal(e.FilmId, prev) <= 0) return false;
            prev = e.FilmId;
            if (string.IsNullOrEmpty(e.EntryHashBlake2b)) return false;
            var fresh = e with { EntryHashBlake2b = "" };
            var recomputed = ComputeEntryHash(fresh);
            if (!string.Equals(recomputed, e.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        var expectedMerkle = ComputeMerkle(r.Entries);
        if (!string.Equals(expectedMerkle, r.EntriesMerkleBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var draft = r with { RegistryHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RegistryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    /// <summary>
    /// Fail-closed lookup. Throws if the FilmId is not present.
    /// </summary>
    public static FilmDefinition Lookup(FilmDefinitionRegistry r, string filmId)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrWhiteSpace(filmId))
            throw new InvalidOperationException(Reason("lookup-id-blank"));
        if (r.Entries.IsDefault)
            throw new InvalidOperationException(Reason("registry-entries-default"));
        foreach (var e in r.Entries)
            if (string.Equals(e.FilmId, filmId, StringComparison.Ordinal)) return e;
        throw new InvalidOperationException(Reason($"film-id-unknown|{filmId}"));
    }

    // ── internals ───────────────────────────────────────────────────
    private static void ValidateScalar(string v, string detail)
    {
        if (string.IsNullOrWhiteSpace(v)) throw new InvalidOperationException(Reason(detail));
    }

    private static string ComputeEntryHash(FilmDefinition d)
    {
        var bytes = CanonicalJsonEntry(d);
        var hash  = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static byte[] CanonicalJsonEntry(FilmDefinition d)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                 FilmDefinition.SchemaTag);
            w.WriteString("film_id",                d.FilmId);
            w.WriteString("title",                  d.Title);
            w.WriteString("nativity_lane_tag",      d.NativityLaneTag);
            w.WriteString("protagonist_name",       d.ProtagonistName);
            w.WriteString("story_category_tag",     d.StoryCategoryTag);
            w.WriteString("primary_format_tag",     d.PrimaryFormatTag);
            w.WriteString("secondary_format_tag",   d.SecondaryFormatTag);
            w.WriteString("render_tier_tag",        d.RenderTierTag);
            w.WriteNumber("render_cost_ceiling_inr", d.RenderCostCeilingInr);
            w.WriteNumber("target_runtime_minutes",  d.TargetRuntimeMinutes);
            w.WriteStartArray("sequence_anchors");
            foreach (var a in d.SequenceAnchors) w.WriteStringValue(a);
            w.WriteEndArray();
            w.WriteStartArray("innovations_bound");
            foreach (var i in d.InnovationsBound) w.WriteStringValue(i);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static byte[] CanonicalJson(FilmDefinitionRegistry r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                 r.Schema);
            w.WriteNumber("entry_count",            r.EntryCount);
            w.WriteString("entries_merkle",         r.EntriesMerkleBlake2b);
            w.WriteStartArray("entries");
            foreach (var e in r.Entries)
            {
                w.WriteStartObject();
                w.WriteString("film_id",         e.FilmId);
                w.WriteString("entry_hash",      e.EntryHashBlake2b);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    /// <summary>
    /// Pairwise SHA-merkle over the per-row Blake2b entry hashes. If
    /// the level has an odd count, the last node is duplicated.
    /// </summary>
    private static string ComputeMerkle(IReadOnlyList<FilmDefinition> rows)
    {
        var level = rows.Select(r => HexToBytes(r.EntryHashBlake2b)).ToList();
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
