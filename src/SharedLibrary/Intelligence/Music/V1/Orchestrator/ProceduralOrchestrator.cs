// Bharat Cinema OS · E7.M2 — Procedural orchestrator.
//
// Deterministic. Given a SIGNED MotifIdentity plus seed + tempo +
// bar count, emits a finite ordered NoteEvent plan assigned to the
// four canonical stems. Refuses unsigned or tampered motif.
//
// Algorithm
// =========
// 1. Verify the input motif (rejects unsigned / tampered).
// 2. Tokenise NotesCanonical by '|' → ordered scale-degree tokens.
// 3. Walk barIndex 0..BarCount-1 and posIndex 0..BeatsPerBar-1.
//    For each (bar, pos) emit one NoteEvent whose scale-degree is
//    tokens[(bar*BeatsPerBar + pos) % tokenCount].
// 4. Stem assignment is keyed by a deterministic splitmix64 step
//    seeded by (MotifHashBlake2b prefix, seed, barIndex, posIndex);
//    the low 2 bits select stem in {lead, pad, perc, bass}.
// 5. Note start = (bar*beatsPerBar + pos) * PulsesPerQuarter; duration
//    = PulsesPerQuarter; velocity = 0.6 + (low3 bits / 16.0) so it
//    lives in [0.6, 1.0).

using System;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Music.V1.Motif;

namespace SharedLibrary.Intelligence.Music.V1.Orchestrator;

public static class ProceduralOrchestrator
{
    public const string Ns = "cinema.music.real.orchestrator";

    public static MotifArrangement Arrange(
        MotifIdentity motif,
        System.Numerics.BigInteger verifyExp,
        System.Numerics.BigInteger verifyModulus,
        long seed,
        int tempoBpm,
        int barCount,
        int beatsPerBar)
    {
        ArgumentNullException.ThrowIfNull(motif);
        if (string.IsNullOrEmpty(motif.SignatureHex))
            throw new InvalidOperationException($"{Ns}|refuse-unsigned-motif");
        if (!MotifIdentitySigner.Verify(motif, verifyExp, verifyModulus))
            throw new InvalidOperationException($"{Ns}|refuse-tampered-motif|motifId={motif.MotifId}");
        if (tempoBpm <= 0) throw new ArgumentOutOfRangeException(nameof(tempoBpm), $"{Ns}|tempo-non-positive");
        if (barCount <= 0) throw new ArgumentOutOfRangeException(nameof(barCount), $"{Ns}|bar-count-non-positive");
        if (beatsPerBar <= 0) throw new ArgumentOutOfRangeException(nameof(beatsPerBar), $"{Ns}|beats-per-bar-non-positive");
        if (string.IsNullOrWhiteSpace(motif.NotesCanonical))
            throw new InvalidOperationException($"{Ns}|notes-canonical-empty");

        var tokens = motif.NotesCanonical.Split('|', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
            throw new InvalidOperationException($"{Ns}|notes-canonical-empty-after-split");

        // Build a splitmix64 base from the first 8 bytes of MotifHashBlake2b.
        ulong baseSeed = HexToUlong(motif.MotifHashBlake2b) ^ unchecked((ulong)seed);

        var events = ImmutableArray.CreateBuilder<NoteEvent>(barCount * beatsPerBar);
        for (int bar = 0; bar < barCount; bar++)
        {
            for (int pos = 0; pos < beatsPerBar; pos++)
            {
                int linear = bar * beatsPerBar + pos;
                int tokenIdx = linear % tokens.Length;
                int scaleDegree = tokenIdx;

                ulong x = SplitMix64(baseSeed + unchecked((ulong)linear * 1099511628211UL));
                int stemSel = (int)(x & 0x3UL);
                string stem = stemSel switch
                {
                    0 => MotifArrangement.StemLead,
                    1 => MotifArrangement.StemPad,
                    2 => MotifArrangement.StemPerc,
                    _ => MotifArrangement.StemBass,
                };
                int velBits = (int)((x >> 8) & 0x7UL);
                double velocity = 0.6 + (velBits / 20.0);

                long start = linear * (long)MotifArrangement.PulsesPerQuarter;
                long dur = MotifArrangement.PulsesPerQuarter;

                events.Add(new NoteEvent(
                    StartTickQuarter: start,
                    DurationTicks: dur,
                    ScaleDegreeIndex: scaleDegree,
                    VelocityFraction: velocity,
                    StemTag: stem));
            }
        }

        return new MotifArrangement(
            Schema: MotifArrangement.SchemaTag,
            MotifId: motif.MotifId,
            MotifHashBlake2b: motif.MotifHashBlake2b,
            Seed: seed,
            TempoBpm: tempoBpm,
            BarCount: barCount,
            BeatsPerBar: beatsPerBar,
            NoteEvents: events.ToImmutable(),
            ArrangementHashBlake2b: "",
            SignatureHex: "");
    }

    private static ulong SplitMix64(ulong x)
    {
        x = unchecked(x + 0x9E3779B97F4A7C15UL);
        ulong z = x;
        z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
        z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
        return z ^ (z >> 31);
    }

    private static ulong HexToUlong(string hex)
    {
        if (string.IsNullOrEmpty(hex)) return 0UL;
        int take = Math.Min(16, hex.Length);
        ulong v = 0UL;
        for (int i = 0; i < take; i++)
        {
            char c = hex[i];
            int d = c switch
            {
                >= '0' and <= '9' => c - '0',
                >= 'a' and <= 'f' => 10 + (c - 'a'),
                >= 'A' and <= 'F' => 10 + (c - 'A'),
                _ => 0,
            };
            v = (v << 4) | (ulong)d;
        }
        return v;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
