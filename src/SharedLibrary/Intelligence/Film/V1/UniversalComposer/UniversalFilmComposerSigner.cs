// Bharat Cinema OS · Tier 6.19 — UniversalFilmComposer.
//
// OPERATIONALISES Tier 6.18 DEFILM1 universalisation.
//
// Tier 6.18 made Film#1 a ROW of a signed registry — any film can be
// AUTHORED.  Tier 6.19 closes the loop: given a verified registry +
// any filmId, deterministically COMPOSE a signed planning skeleton
// per sequence anchor + per bound innovation.
//
// "Cinema OS produces any film" stops being an architectural claim
// and becomes an operational one:
//
//     UniversalFilmComposer.Compose(reg, filmId, d,e,n)
//        → UniversalFilmComposition
//        ├ FilmDefinition entry-hash    (binds to registry row)
//        ├ Sequences[SequenceCount]     (one signed plan per anchor)
//        │   ├ RasaIntents (deterministic from anchor text)
//        │   ├ BeatCount   (closed-form from anchor + runtime budget)
//        │   └ SequenceHashBlake2b
//        └ InnovationCommitmentMerkleBlake2b   (over InnovationsBound)
//
// Pure-static. Law-15 additive — does NOT edit FilmDefinitionRegistry,
// FilmIdentityAssembler, or any pre-Tier-6.19 receipt.
//
// Reason-trace Ns "cinema.film.universal.composer".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Film.V1.UniversalComposer;

// ── one sequence-plan row ────────────────────────────────────────────
public sealed record FilmSequencePlan(
    int                     SequenceIndex,          // 1-based, strict ascending
    string                  AnchorText,             // verbatim from FilmDefinition.SequenceAnchors
    ImmutableArray<int>     RasaIntentOrdinals,     // 1..9, ascending unique
    int                     BeatCount,              // >= 1
    string                  SequenceHashBlake2b)
{
    public const string SchemaTag       = "cinema.film.sequence.plan.v1";
    public const int    MinRasaIntents  = 1;
    public const int    MaxRasaIntents  = 9;
    public const int    RasaOrdinalMin  = 1;
    public const int    RasaOrdinalMax  = 9;
    public const int    BeatCountMin    = 1;
    public const int    BeatCountMax    = 64;
}

// ── composition envelope ─────────────────────────────────────────────
public sealed record UniversalFilmComposition(
    string                            Schema,
    string                            FilmId,
    string                            FilmDefinitionEntryHashBlake2b,
    int                               SequenceCount,
    ImmutableArray<FilmSequencePlan>  Sequences,
    string                            InnovationCommitmentMerkleBlake2b,
    string                            CompositionHashBlake2b,
    string                            SignatureHex)
{
    public const string SchemaTag = "cinema.film.universal.composition.v1";
}

public static class UniversalFilmComposer
{
    public const string Ns = "cinema.film.universal.composer";

    /// <summary>
    /// Verifies the registry + looks up the row + deterministically
    /// composes per-sequence plans + signs.
    /// </summary>
    public static UniversalFilmComposition Compose(
        FilmDefinitionRegistry registry,
        string                 filmId,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (string.IsNullOrWhiteSpace(filmId))
            throw new InvalidOperationException(Reason("film-id-blank"));

        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n))
            throw new InvalidOperationException(Reason("registry-unverified"));

        // Lookup is fail-closed via the registry signer.
        var def = FilmDefinitionRegistrySigner.Lookup(registry, filmId);
        if (def.SequenceAnchors.IsDefault || def.SequenceAnchors.Length == 0)
            throw new InvalidOperationException(Reason("definition-sequences-empty"));
        if (def.InnovationsBound.IsDefault || def.InnovationsBound.Length == 0)
            throw new InvalidOperationException(Reason("definition-innovations-empty"));

        var sequences = new List<FilmSequencePlan>(def.SequenceAnchors.Length);
        for (int i = 0; i < def.SequenceAnchors.Length; i++)
        {
            sequences.Add(ComposeSequence(
                filmId:               def.FilmId,
                sequenceIndex:        i + 1,
                anchorText:           def.SequenceAnchors[i],
                targetRuntimeMinutes: def.TargetRuntimeMinutes,
                sequenceCardinality:  def.SequenceAnchors.Length));
        }

        var innovationMerkle = ComputeInnovationMerkle(def.InnovationsBound);

        var draft = new UniversalFilmComposition(
            Schema:                             UniversalFilmComposition.SchemaTag,
            FilmId:                             def.FilmId,
            FilmDefinitionEntryHashBlake2b:     def.EntryHashBlake2b,
            SequenceCount:                      sequences.Count,
            Sequences:                          sequences.ToImmutableArray(),
            InnovationCommitmentMerkleBlake2b:  innovationMerkle,
            CompositionHashBlake2b:             "",
            SignatureHex:                       "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            CompositionHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(
        UniversalFilmComposition c,
        FilmDefinitionRegistry   registry,
        BigInteger eExp, BigInteger n)
    {
        if (c is null) return false;
        if (c.Schema != UniversalFilmComposition.SchemaTag) return false;
        if (string.IsNullOrEmpty(c.CompositionHashBlake2b) || string.IsNullOrEmpty(c.SignatureHex)) return false;
        if (string.IsNullOrEmpty(c.FilmId) || string.IsNullOrEmpty(c.FilmDefinitionEntryHashBlake2b)) return false;
        if (c.Sequences.IsDefault || c.Sequences.Length == 0) return false;
        if (c.SequenceCount != c.Sequences.Length) return false;

        if (registry is null) return false;
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n)) return false;

        FilmDefinition def;
        try { def = FilmDefinitionRegistrySigner.Lookup(registry, c.FilmId); }
        catch { return false; }

        if (!string.Equals(def.EntryHashBlake2b, c.FilmDefinitionEntryHashBlake2b,
                           StringComparison.OrdinalIgnoreCase)) return false;
        if (def.SequenceAnchors.Length != c.Sequences.Length) return false;

        // Re-derive every sequence plan from the registry row.
        for (int i = 0; i < c.Sequences.Length; i++)
        {
            var actual   = c.Sequences[i];
            var expected = ComposeSequence(
                filmId:               def.FilmId,
                sequenceIndex:        i + 1,
                anchorText:           def.SequenceAnchors[i],
                targetRuntimeMinutes: def.TargetRuntimeMinutes,
                sequenceCardinality:  def.SequenceAnchors.Length);
            if (actual.SequenceIndex != expected.SequenceIndex)             return false;
            if (!string.Equals(actual.AnchorText, expected.AnchorText, StringComparison.Ordinal)) return false;
            if (actual.BeatCount != expected.BeatCount)                     return false;
            if (!actual.RasaIntentOrdinals.SequenceEqual(expected.RasaIntentOrdinals)) return false;
            if (!string.Equals(actual.SequenceHashBlake2b, expected.SequenceHashBlake2b,
                               StringComparison.OrdinalIgnoreCase)) return false;
        }

        var expectedInnov = ComputeInnovationMerkle(def.InnovationsBound);
        if (!string.Equals(expectedInnov, c.InnovationCommitmentMerkleBlake2b,
                           StringComparison.OrdinalIgnoreCase)) return false;

        var draft = c with { CompositionHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.CompositionHashBlake2b,
                           StringComparison.OrdinalIgnoreCase)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + c.SignatureHex, NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == msg;
    }

    // ── deterministic per-sequence composer ─────────────────────────
    /// <summary>
    /// Pure-static. Derives RasaIntents + BeatCount + SequenceHash
    /// from (filmId, sequenceIndex, anchorText, runtimeMinutes,
    /// sequenceCardinality). Same inputs → byte-identical outputs.
    /// </summary>
    public static FilmSequencePlan ComposeSequence(
        string filmId,
        int    sequenceIndex,
        string anchorText,
        int    targetRuntimeMinutes,
        int    sequenceCardinality)
    {
        if (string.IsNullOrWhiteSpace(filmId))      throw new InvalidOperationException(Reason("film-id-blank"));
        if (string.IsNullOrWhiteSpace(anchorText))  throw new InvalidOperationException(Reason("anchor-text-blank"));
        if (sequenceIndex < 1)                      throw new InvalidOperationException(Reason("sequence-index-non-positive"));
        if (targetRuntimeMinutes <= 0)              throw new InvalidOperationException(Reason("runtime-non-positive"));
        if (sequenceCardinality < 1)                throw new InvalidOperationException(Reason("sequence-cardinality-non-positive"));

        // Deterministic key bytes: filmId | seqIndex | anchor.
        var keyBytes = Encoding.UTF8.GetBytes(
            $"{filmId}|{sequenceIndex.ToString(CultureInfo.InvariantCulture)}|{anchorText}");
        var keyHash = Blake2bHash.Hash(keyBytes, 32).Digest;

        // Rasa-intent count = 2 + (keyHash[0] mod 3)  → {2,3,4}
        // Rasa ordinals    = pick deterministic distinct draws from 1..9.
        int rasaCount = 2 + (keyHash[0] % 3);
        var picked = new SortedSet<int>();
        int cursor = 0;
        while (picked.Count < rasaCount && cursor < keyHash.Length)
        {
            int ordinal = (keyHash[cursor] % FilmSequencePlan.RasaOrdinalMax) + FilmSequencePlan.RasaOrdinalMin;
            picked.Add(ordinal);
            cursor++;
        }
        // Pathological fallback: deterministically fill with low ordinals.
        int fillOrd = FilmSequencePlan.RasaOrdinalMin;
        while (picked.Count < rasaCount)
        {
            picked.Add(fillOrd++);
            if (fillOrd > FilmSequencePlan.RasaOrdinalMax) break;
        }
        var rasaOrdinals = picked.ToImmutableArray();

        // Beat count: spread runtime across sequences, +/- per-sequence jitter.
        // baseBeats = max(1, runtime / sequenceCardinality)
        // jitter    = keyHash[1] mod 3 → {0,1,2}
        int baseBeats = Math.Max(1, targetRuntimeMinutes / sequenceCardinality);
        int beatCount = baseBeats + (keyHash[1] % 3);
        if (beatCount < FilmSequencePlan.BeatCountMin) beatCount = FilmSequencePlan.BeatCountMin;
        if (beatCount > FilmSequencePlan.BeatCountMax) beatCount = FilmSequencePlan.BeatCountMax;

        var draft = new FilmSequencePlan(
            SequenceIndex:        sequenceIndex,
            AnchorText:           anchorText,
            RasaIntentOrdinals:   rasaOrdinals,
            BeatCount:            beatCount,
            SequenceHashBlake2b:  "");
        var seqHash = ComputeSequenceHash(draft);
        return draft with { SequenceHashBlake2b = seqHash };
    }

    // ── internals ───────────────────────────────────────────────────
    private static string ComputeSequenceHash(FilmSequencePlan p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",         FilmSequencePlan.SchemaTag);
            w.WriteNumber("sequence_index", p.SequenceIndex);
            w.WriteString("anchor_text",    p.AnchorText);
            w.WriteStartArray("rasa_intents");
            foreach (var o in p.RasaIntentOrdinals) w.WriteNumberValue(o);
            w.WriteEndArray();
            w.WriteNumber("beat_count",     p.BeatCount);
            w.WriteEndObject();
        }
        var hash = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static string ComputeInnovationMerkle(ImmutableArray<string> innovations)
    {
        var leaves = new List<byte[]>(innovations.Length);
        foreach (var inv in innovations)
        {
            var bytes = Encoding.UTF8.GetBytes(inv);
            leaves.Add(Blake2bHash.Hash(bytes, 32).Digest);
        }
        var level = leaves;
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

    private static byte[] CanonicalJson(UniversalFilmComposition c)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                c.Schema);
            w.WriteString("film_id",               c.FilmId);
            w.WriteString("definition_entry_hash", c.FilmDefinitionEntryHashBlake2b);
            w.WriteNumber("sequence_count",        c.SequenceCount);
            w.WriteStartArray("sequences");
            foreach (var s in c.Sequences)
            {
                w.WriteStartObject();
                w.WriteNumber("sequence_index", s.SequenceIndex);
                w.WriteString("sequence_hash",  s.SequenceHashBlake2b);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteString("innovation_merkle",     c.InnovationCommitmentMerkleBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
