// Bharat Cinema OS · Tier 5.5 · BRF Phase 29 — Liminal activation
// kernel + signers.
//
// Honest mapping: existing GenreId enum (Mythology, Devotional,
// RealistDrama, Comedy, Tragedy, Action, Romance, Suspense, SciFi,
// Historical, Documentary, Folktale) is the live 12-genre canon
// (Law 15: not modified). The BRF lock plan thresholds map cleanly:
//
//   Mythology     0.40, Devotional 0.35, RealistDrama 0.50 (Moral),
//   Tragedy       0.55 (Biography weight), Comedy 0.75,
//   Action        0.60 (Adventure), Romance 0.55, Suspense 0.60 (Thriller),
//   SciFi         0.65, Historical 0.55, Documentary 0.65 (Educational),
//   Folktale      0.55 (Fantasy).
//
// Substitution debt recorded in tracker.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Brf.V1;

public static class LiminalThresholdCanon
{
    /// <summary>Brother-signed per-genre (Enter Liminal, Enter Archetypal) values.</summary>
    public static IReadOnlyList<(GenreId genre, double enterLiminal, double enterArchetypal)> CanonRows() => new[]
    {
        (GenreId.Mythology,    0.40, 0.65),
        (GenreId.Devotional,   0.35, 0.55),
        (GenreId.RealistDrama, 0.50, 0.75),
        (GenreId.Comedy,       0.75, 0.90),
        (GenreId.Tragedy,      0.55, 0.78),
        (GenreId.Action,       0.60, 0.82),
        (GenreId.Romance,      0.55, 0.78),
        (GenreId.Suspense,     0.60, 0.82),
        (GenreId.SciFi,        0.65, 0.85),
        (GenreId.Historical,   0.55, 0.78),
        (GenreId.Documentary,  0.65, 0.85),
        (GenreId.Folktale,     0.55, 0.78),
    };
}

public static class LiminalThresholdTableSigner
{
    public const string Ns = "cinema.world.brf.liminal.threshold";

    public static LiminalThresholdTable Mint(
        IReadOnlyList<LiminalThresholdEntry> entries,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (entries is null) throw new InvalidOperationException(Reason("entries-null"));
        if (entries.Count != LiminalThresholdTable.GenreCardinality)
            throw new InvalidOperationException(Reason($"entry-count|{entries.Count}"));
        var seen = new HashSet<GenreId>();
        foreach (var e in entries)
        {
            if (e is null) throw new InvalidOperationException(Reason("entry-null"));
            if (!Enum.IsDefined(typeof(GenreId), e.Genre)) throw new InvalidOperationException(Reason($"genre-undef|{e.Genre}"));
            if (e.GenreOrdinal != (int)e.Genre) throw new InvalidOperationException(Reason($"genre-ordinal|{e.Genre}"));
            if (!seen.Add(e.Genre)) throw new InvalidOperationException(Reason($"genre-duplicate|{e.Genre}"));
            if (e.EnterLiminal    is < LiminalThresholdEntry.Min or > LiminalThresholdEntry.Max) throw new InvalidOperationException(Reason($"enter-liminal-oor|{e.EnterLiminal}"));
            if (e.EnterArchetypal is < LiminalThresholdEntry.Min or > LiminalThresholdEntry.Max) throw new InvalidOperationException(Reason($"enter-arch-oor|{e.EnterArchetypal}"));
            if (e.EnterArchetypal <= e.EnterLiminal) throw new InvalidOperationException(Reason($"arch-not-above-liminal|{e.Genre}|{e.EnterLiminal}|{e.EnterArchetypal}"));
        }

        var draft = new LiminalThresholdTable(
            Schema:               LiminalThresholdTable.SchemaTag,
            Entries:              entries,
            TableHashBlake2bHex:  "",
            SignatureHex:         "");
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            TableHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LiminalThresholdTable t, BigInteger eExp, BigInteger n)
    {
        if (t is null) return false;
        if (t.Schema != LiminalThresholdTable.SchemaTag) return false;
        if (t.Entries is null || t.Entries.Count != LiminalThresholdTable.GenreCardinality) return false;
        var seen = new HashSet<GenreId>();
        foreach (var e in t.Entries)
        {
            if (e is null || !Enum.IsDefined(typeof(GenreId), e.Genre)) return false;
            if (e.GenreOrdinal != (int)e.Genre) return false;
            if (!seen.Add(e.Genre)) return false;
            if (e.EnterArchetypal <= e.EnterLiminal) return false;
            if (e.EnterLiminal    is < 0.0 or > 1.0) return false;
            if (e.EnterArchetypal is < 0.0 or > 1.0) return false;
        }
        var draft = t with { TableHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), t.TableHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(t.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    public static LiminalThresholdTable BuildCanonical(BigInteger d, BigInteger eExp, BigInteger n)
    {
        var rows = LiminalThresholdCanon.CanonRows();
        var entries = rows.Select(r => new LiminalThresholdEntry(r.genre, (int)r.genre, r.enterLiminal, r.enterArchetypal))
                          .OrderBy(e => e.GenreOrdinal).ToList();
        return Mint(entries, d, eExp, n);
    }

    private static byte[] CanonicalJson(LiminalThresholdTable t)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", t.Schema);
            w.WriteStartArray("entries");
            foreach (var e in t.Entries.OrderBy(x => x.GenreOrdinal))
            {
                w.WriteStartObject();
                w.WriteNumber("g",  (int)e.Genre);
                w.WriteNumber("el", e.EnterLiminal);
                w.WriteNumber("ea", e.EnterArchetypal);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class BrfActivationKernel
{
    public const string Ns = "cinema.world.brf.activation";

    /// <summary>
    /// Deterministic activation step. Returns a signed activation
    /// receipt with the mode (Ordinary / Liminal / Archetypal),
    /// derived purely from (genre threshold, intensity).
    /// </summary>
    public static BrfActivation Step(
        LokaAnchorId anchor,
        GenreId genre,
        double currentIntensity,
        LiminalThresholdTable thresholds,
        string ordinaryGrammarHashHex,
        string archetypalGrammarHashHex,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (!Enum.IsDefined(typeof(LokaAnchorId), anchor)) throw new InvalidOperationException(Reason($"anchor-undef|{anchor}"));
        if (!Enum.IsDefined(typeof(GenreId), genre))       throw new InvalidOperationException(Reason($"genre-undef|{genre}"));
        if (currentIntensity is < 0.0 or > 1.0 || double.IsNaN(currentIntensity) || double.IsInfinity(currentIntensity))
            throw new InvalidOperationException(Reason($"intensity-oor|{currentIntensity}"));
        if (thresholds is null) throw new InvalidOperationException(Reason("thresholds-null"));
        if (string.IsNullOrWhiteSpace(ordinaryGrammarHashHex) || ordinaryGrammarHashHex.Length != BrfActivation.HashHexBytes)
            throw new InvalidOperationException(Reason("ordinary-hash-bad"));
        if (string.IsNullOrWhiteSpace(archetypalGrammarHashHex) || archetypalGrammarHashHex.Length != BrfActivation.HashHexBytes)
            throw new InvalidOperationException(Reason("archetypal-hash-bad"));

        var entry = thresholds.Entries.FirstOrDefault(e => e.Genre == genre)
            ?? throw new InvalidOperationException(Reason($"genre-not-in-table|{genre}"));

        var mode = currentIntensity >= entry.EnterArchetypal ? LiminalActivationMode.Archetypal
                 : currentIntensity >= entry.EnterLiminal    ? LiminalActivationMode.Liminal
                 :                                             LiminalActivationMode.Ordinary;
        var reasons = new List<string>
        {
            $"{Ns}/intensity={currentIntensity:F3}",
            $"{Ns}/threshold-liminal={entry.EnterLiminal:F3}",
            $"{Ns}/threshold-archetypal={entry.EnterArchetypal:F3}",
            $"{Ns}/mode={mode}",
        };

        var draft = new BrfActivation(
            Schema:                          BrfActivation.SchemaTag,
            AnchorRef:                       anchor,
            Genre:                           genre,
            GenreOrdinal:                    (int)genre,
            CurrentIntensity:                currentIntensity,
            LiminalThreshold:                entry.EnterLiminal,
            ArchetypalThreshold:             entry.EnterArchetypal,
            Mode:                            mode,
            OrdinaryGrammarHashBlake2bHex:   ordinaryGrammarHashHex,
            ArchetypalGrammarHashBlake2bHex: archetypalGrammarHashHex,
            ReasonTrace:                     reasons,
            CanonicalHashBlake2bHex:         "",
            SignatureHex:                    "");
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            CanonicalHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex            = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BrfActivation a, BigInteger eExp, BigInteger n)
    {
        if (a is null) return false;
        if (a.Schema != BrfActivation.SchemaTag) return false;
        if (!Enum.IsDefined(typeof(LokaAnchorId), a.AnchorRef)) return false;
        if (!Enum.IsDefined(typeof(GenreId), a.Genre)) return false;
        if (a.GenreOrdinal != (int)a.Genre) return false;
        if (!Enum.IsDefined(typeof(LiminalActivationMode), a.Mode)) return false;
        if (a.CurrentIntensity is < 0.0 or > 1.0) return false;
        if (a.ArchetypalThreshold <= a.LiminalThreshold) return false;
        if (string.IsNullOrWhiteSpace(a.OrdinaryGrammarHashBlake2bHex) || a.OrdinaryGrammarHashBlake2bHex.Length != BrfActivation.HashHexBytes) return false;
        if (string.IsNullOrWhiteSpace(a.ArchetypalGrammarHashBlake2bHex) || a.ArchetypalGrammarHashBlake2bHex.Length != BrfActivation.HashHexBytes) return false;
        if (a.ReasonTrace is null || a.ReasonTrace.Count < BrfActivation.MinReasonTraceCount) return false;

        // Mode-vs-intensity must be self-consistent.
        var expectedMode = a.CurrentIntensity >= a.ArchetypalThreshold ? LiminalActivationMode.Archetypal
                         : a.CurrentIntensity >= a.LiminalThreshold    ? LiminalActivationMode.Liminal
                         :                                               LiminalActivationMode.Ordinary;
        if (expectedMode != a.Mode) return false;

        var draft = a with { CanonicalHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), a.CanonicalHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(a.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] CanonicalJson(BrfActivation a)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", a.Schema);
            w.WriteNumber("anchor", (int)a.AnchorRef);
            w.WriteNumber("genre",  (int)a.Genre);
            w.WriteNumber("ord",    a.GenreOrdinal);
            w.WriteNumber("i",      a.CurrentIntensity);
            w.WriteNumber("tl",     a.LiminalThreshold);
            w.WriteNumber("ta",     a.ArchetypalThreshold);
            w.WriteNumber("mode",   (int)a.Mode);
            w.WriteString("og",     a.OrdinaryGrammarHashBlake2bHex);
            w.WriteString("ag",     a.ArchetypalGrammarHashBlake2bHex);
            w.WriteStartArray("reasons");
            foreach (var r in a.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
