// Bharat Cinema OS · Tier 6.23 — InnovationCommitmentLedger.
//
// BEYOND-AIM novelty: signed cross-film innovation-provenance ledger.
// For every unique innovation text appearing in any film's
// InnovationsBound list in the registry, the ledger records:
//
//   * the innovation text (canonical),
//   * the ordered list of FilmIds carrying it (Ordinal-asc),
//   * the FIRST-APPEARANCE FilmId (the smallest-Ordinal FilmId
//     among carriers — deterministic, registry-derived),
//   * carrier-count,
//   * per-entry Blake2b.
//
// Then envelope: pairwise SHA-merkle over per-entry hashes +
// registry-binding (RegistryHashBoundBlake2b) + RSA NES signature.
//
// IP-defense surface: any future claim of "we invented X" can be
// answered with a verifiable signed receipt naming the registry
// row that first carries X plus the cross-film carrier set.
//
// Pure-static, deterministic, Law-15 additive (does NOT edit
// FilmDefinitionRegistrySigner).
//
// Reason-trace Ns "cinema.film.innovation.ledger".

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

namespace SharedLibrary.Intelligence.Film.V1.Innovation;

public sealed record InnovationLedgerEntry(
    string                  InnovationText,
    int                     CarrierCount,
    string                  FirstAppearanceFilmId,
    ImmutableArray<string>  CarrierFilmIds,
    string                  EntryHashBlake2b)
{
    public const string SchemaTag = "cinema.film.innovation.ledger.entry.v1";
}

public sealed record InnovationCommitmentLedger(
    string                                      Schema,
    int                                         UniqueInnovationCount,
    string                                      RegistryHashBoundBlake2b,
    ImmutableArray<InnovationLedgerEntry>       Entries,
    string                                      EntriesMerkleBlake2b,
    string                                      LedgerHashBlake2b,
    string                                      SignatureHex)
{
    public const string SchemaTag = "cinema.film.innovation.ledger.v1";
    public const int    MinFilms  = 1;
}

public static class InnovationCommitmentLedgerSigner
{
    public const string Ns = "cinema.film.innovation.ledger";

    public static InnovationCommitmentLedger Build(
        FilmDefinitionRegistry registry, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n))
            throw new InvalidOperationException(Reason("registry-unverified"));
        if (registry.Entries.Length < InnovationCommitmentLedger.MinFilms)
            throw new InvalidOperationException(Reason($"film-count-below-min|{registry.Entries.Length}"));

        // Stable carrier-collection. Innovation text is Ordinal.
        var carriers = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var film in registry.Entries)
        {
            if (film.InnovationsBound.IsDefault) continue;
            foreach (var inn in film.InnovationsBound)
            {
                if (string.IsNullOrWhiteSpace(inn))
                    throw new InvalidOperationException(Reason($"innovation-blank|film={film.FilmId}"));
                if (!carriers.TryGetValue(inn, out var set))
                {
                    set = new SortedSet<string>(StringComparer.Ordinal);
                    carriers[inn] = set;
                }
                set.Add(film.FilmId);
            }
        }

        var entries = new List<InnovationLedgerEntry>(carriers.Count);
        foreach (var (text, carrierSet) in carriers)
        {
            var carrierList = carrierSet.ToImmutableArray(); // already Ordinal-asc
            var draft = new InnovationLedgerEntry(
                InnovationText:        text,
                CarrierCount:          carrierList.Length,
                FirstAppearanceFilmId: carrierList[0],
                CarrierFilmIds:        carrierList,
                EntryHashBlake2b:      "");
            entries.Add(draft with { EntryHashBlake2b = ComputeEntryHash(draft) });
        }

        var merkle = ComputeMerkle(entries);
        var draft2 = new InnovationCommitmentLedger(
            Schema:                   InnovationCommitmentLedger.SchemaTag,
            UniqueInnovationCount:    entries.Count,
            RegistryHashBoundBlake2b: registry.RegistryHashBlake2b,
            Entries:                  entries.ToImmutableArray(),
            EntriesMerkleBlake2b:     merkle,
            LedgerHashBlake2b:        "",
            SignatureHex:             "");

        var bytes = CanonicalJson(draft2);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft2 with
        {
            LedgerHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(
        InnovationCommitmentLedger ledger,
        FilmDefinitionRegistry     registry,
        BigInteger eExp, BigInteger n)
    {
        if (ledger is null || registry is null) return false;
        if (ledger.Schema != InnovationCommitmentLedger.SchemaTag) return false;
        if (string.IsNullOrEmpty(ledger.LedgerHashBlake2b) || string.IsNullOrEmpty(ledger.SignatureHex)) return false;
        if (ledger.Entries.IsDefault) return false;
        if (ledger.UniqueInnovationCount != ledger.Entries.Length) return false;
        if (!string.Equals(ledger.RegistryHashBoundBlake2b, registry.RegistryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n)) return false;

        // Recompute the canonical ledger from the registry and ensure
        // exact equivalence (entries, order, hashes, merkle).
        var expected = BuildDraft(registry);
        if (expected.Entries.Length != ledger.Entries.Length) return false;

        string? prevText = null;
        for (int i = 0; i < expected.Entries.Length; i++)
        {
            var a = expected.Entries[i]; var b = ledger.Entries[i];
            if (!string.Equals(a.InnovationText, b.InnovationText, StringComparison.Ordinal)) return false;
            // strict Ordinal-asc ordering of innovation texts
            if (prevText is not null && string.CompareOrdinal(prevText, b.InnovationText) >= 0) return false;
            prevText = b.InnovationText;
            if (a.CarrierCount != b.CarrierCount) return false;
            if (!string.Equals(a.FirstAppearanceFilmId, b.FirstAppearanceFilmId, StringComparison.Ordinal)) return false;
            if (a.CarrierFilmIds.Length != b.CarrierFilmIds.Length) return false;
            for (int k = 0; k < a.CarrierFilmIds.Length; k++)
                if (!string.Equals(a.CarrierFilmIds[k], b.CarrierFilmIds[k], StringComparison.Ordinal)) return false;
            var fresh = b with { EntryHashBlake2b = "" };
            if (!string.Equals(ComputeEntryHash(fresh), b.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        var expectedMerkle = ComputeMerkle(ledger.Entries);
        if (!string.Equals(expectedMerkle, ledger.EntriesMerkleBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var draft = ledger with { LedgerHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), ledger.LedgerHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + ledger.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == msg;
    }

    /// <summary>Fail-closed lookup by innovation text.</summary>
    public static InnovationLedgerEntry LookupInnovation(
        InnovationCommitmentLedger ledger, string innovationText)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        if (string.IsNullOrWhiteSpace(innovationText))
            throw new InvalidOperationException(Reason("lookup-blank"));
        foreach (var e in ledger.Entries)
            if (string.Equals(e.InnovationText, innovationText, StringComparison.Ordinal))
                return e;
        throw new InvalidOperationException(Reason($"innovation-not-in-ledger|{innovationText}"));
    }

    // ── internals ───────────────────────────────────────────────────
    private static InnovationCommitmentLedger BuildDraft(FilmDefinitionRegistry registry)
    {
        var carriers = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var film in registry.Entries)
        {
            if (film.InnovationsBound.IsDefault) continue;
            foreach (var inn in film.InnovationsBound)
            {
                if (!carriers.TryGetValue(inn, out var set))
                {
                    set = new SortedSet<string>(StringComparer.Ordinal);
                    carriers[inn] = set;
                }
                set.Add(film.FilmId);
            }
        }
        var entries = carriers.Select(kv =>
        {
            var carrierList = kv.Value.ToImmutableArray();
            var draft = new InnovationLedgerEntry(
                InnovationText:        kv.Key,
                CarrierCount:          carrierList.Length,
                FirstAppearanceFilmId: carrierList[0],
                CarrierFilmIds:        carrierList,
                EntryHashBlake2b:      "");
            return draft with { EntryHashBlake2b = ComputeEntryHash(draft) };
        }).ToImmutableArray();

        return new InnovationCommitmentLedger(
            Schema:                   InnovationCommitmentLedger.SchemaTag,
            UniqueInnovationCount:    entries.Length,
            RegistryHashBoundBlake2b: registry.RegistryHashBlake2b,
            Entries:                  entries,
            EntriesMerkleBlake2b:     "",
            LedgerHashBlake2b:        "",
            SignatureHex:             "");
    }

    private static string ComputeEntryHash(InnovationLedgerEntry e)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                  InnovationLedgerEntry.SchemaTag);
            w.WriteString("innovation_text",         e.InnovationText);
            w.WriteNumber("carrier_count",           e.CarrierCount);
            w.WriteString("first_appearance_film",   e.FirstAppearanceFilmId);
            w.WriteStartArray("carrier_film_ids");
            foreach (var id in e.CarrierFilmIds) w.WriteStringValue(id);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Convert.ToHexString(Blake2bHash.Hash(ms.ToArray(), 32).Digest);
    }

    private static byte[] CanonicalJson(InnovationCommitmentLedger l)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",              l.Schema);
            w.WriteNumber("unique_count",        l.UniqueInnovationCount);
            w.WriteString("registry_hash_bound", l.RegistryHashBoundBlake2b);
            w.WriteString("entries_merkle",      l.EntriesMerkleBlake2b);
            w.WriteStartArray("entries");
            foreach (var e in l.Entries)
            {
                w.WriteStartObject();
                w.WriteString("innovation_text", e.InnovationText);
                w.WriteString("entry_hash",      e.EntryHashBlake2b);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string ComputeMerkle(IReadOnlyList<InnovationLedgerEntry> entries)
    {
        if (entries.Count == 0)
            return Convert.ToHexString(Blake2bHash.Hash(Array.Empty<byte>(), 32).Digest);
        var level = entries.Select(e => HexToBytes(e.EntryHashBlake2b)).ToList();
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
