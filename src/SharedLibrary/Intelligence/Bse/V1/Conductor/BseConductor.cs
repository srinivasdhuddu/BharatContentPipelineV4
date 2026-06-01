// Bharat Cinema OS · N6 sub-step N6.5 · BseConductor.
//
// Pure-static, deterministic closed-form composer.
//
// Compose(grammar, taste, attentionHash, beatTicksMilliCsv,
//         beatsHash, sceneNodeId, seed) → unsigned BseScoreBundle.
//
// Algorithm (closed-form, no learned weights):
//   1. Pick dominant rasa = argmax(taste.RasaWeightsCsv); ties
//      broken by canonical-axis ordinal (RasaAxes index).
//   2. Look up (raga, tala, bpm, vadiSemi, noteSet) in grammar.
//   3. For each beat tick t_i in beatTicksMilliCsv (ascending):
//        emit a vadi-hit event   (tick=t_i, semitone=vadiSemi,
//                                  role="vadi", dur=200ms).
//        between beats t_i..t_{i+1}, emit `k` passage notes
//        where k = (mix-byte mod 4) + 1, spaced uniformly,
//        semitones picked from noteSet via Blake2b(seed||i||j),
//        dur=120ms.
//
// Charter Rule 13: time fields use Tick/Milli only (no `frame`).

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SharedLibrary.Intelligence.Aad.V1.Director;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bse.V1.Conductor;

public static class BseConductor
{
    public const string Ns = "cinema.bse.conductor";

    public const int VadiDurMilli    = 200;
    public const int PassageDurMilli = 120;
    public const int MaxPassagePerGap = 4;

    public static BseScoreBundle Compose(
        RasaRagaGrammar  grammar,
        AadTasteVector   taste,
        string           attentionHashBlake2b,
        string           beatTicksMilliCsv,
        string           beatsHashBlake2b,
        string           sceneNodeId,
        long             seed)
    {
        ArgumentNullException.ThrowIfNull(grammar);
        ArgumentNullException.ThrowIfNull(taste);
        if (string.IsNullOrEmpty(grammar.GrammarHashBlake2b))
            throw new InvalidOperationException(Reason("grammar-unsigned"));
        if (string.IsNullOrEmpty(taste.TasteHashBlake2b))
            throw new InvalidOperationException(Reason("taste-unsigned"));
        if (string.IsNullOrEmpty(attentionHashBlake2b))
            throw new InvalidOperationException(Reason("attention-hash-empty"));
        if (string.IsNullOrEmpty(beatsHashBlake2b))
            throw new InvalidOperationException(Reason("beats-hash-empty"));
        if (string.IsNullOrWhiteSpace(sceneNodeId))
            throw new InvalidOperationException(Reason("scene-node-id-empty"));

        var beatTicks = ParseBeatTicks(beatTicksMilliCsv);
        if (beatTicks.Count == 0)
            throw new InvalidOperationException(Reason("beats-empty"));

        var dominant = ArgmaxRasa(taste.RasaWeightsCsv);
        if (!RasaRagaGrammarSigner.TryLookup(grammar, dominant, out var entry))
            throw new InvalidOperationException(Reason("dominant-rasa-not-in-grammar"));

        // Mix bytes for passage-walk determinism (seed + grammar + taste).
        var seedBytes = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(seedBytes, seed);
        var mixInput = new List<byte>();
        mixInput.AddRange(Encoding.ASCII.GetBytes(grammar.GrammarHashBlake2b));
        mixInput.Add(0x00);
        mixInput.AddRange(Encoding.ASCII.GetBytes(taste.TasteHashBlake2b));
        mixInput.Add(0x00);
        mixInput.AddRange(seedBytes);
        var seedDigest = Blake2bHash.Hash(mixInput.ToArray(), 32).Digest;

        var events = new List<BseScoreEvent>();
        for (var i = 0; i < beatTicks.Count; i++)
        {
            var beatTick = beatTicks[i];
            // Vadi-hit on the beat (G-N6-7 invariant).
            events.Add(new BseScoreEvent(
                StartTickMilli: beatTick,
                Semitone:       entry.VadiSemi,
                Role:           BseScoreBundleSigner.RoleVadi,
                DurationMilli:  VadiDurMilli));

            // Passage fill between this beat and the next.
            if (i + 1 < beatTicks.Count)
            {
                var nextTick = beatTicks[i + 1];
                var gap      = nextTick - beatTick;
                if (gap <= VadiDurMilli) continue; // no room for passage

                var passageDigest = Blake2bHash.Hash(
                    Concat(seedDigest, BeIntBytes(i)), 32).Digest;
                var k = (passageDigest[0] % MaxPassagePerGap) + 1;
                // Allocate passage slots uniformly inside (beatTick+VadiDur .. nextTick).
                var slotStart = beatTick + VadiDurMilli;
                var slotEnd   = nextTick;
                var span      = slotEnd - slotStart;
                if (span < k * PassageDurMilli) k = Math.Max(1, span / PassageDurMilli);
                if (k <= 0) continue;

                for (var j = 0; j < k; j++)
                {
                    var tick = slotStart + (int)((long)span * j / k);
                    // Pick semitone from note-set, deterministic.
                    var idxByte = passageDigest[(j + 1) % passageDigest.Length];
                    var semi    = entry.Notes[idxByte % entry.Notes.Count];
                    events.Add(new BseScoreEvent(
                        StartTickMilli: tick,
                        Semitone:       semi,
                        Role:           BseScoreBundleSigner.RolePassage,
                        DurationMilli:  PassageDurMilli));
                }
            }
        }

        var canonicalCsv = BseScoreBundleSigner.CanonicaliseEvents(events);

        return BseScoreBundleSigner.Assemble(
            sceneNodeId:             sceneNodeId,
            tasteHashBlake2b:        taste.TasteHashBlake2b,
            attentionHashBlake2b:    attentionHashBlake2b,
            beatsHashBlake2b:        beatsHashBlake2b,
            grammarHashBlake2b:      grammar.GrammarHashBlake2b,
            seed:                    seed,
            dominantRasa:            dominant,
            ragaUsed:                entry.Raga,
            talaUsed:                entry.Tala,
            tempoBpm:                entry.Bpm,
            scoreEventsCanonicalCsv: canonicalCsv);
    }

    public static IReadOnlyList<int> ParseBeatTicks(string beatTicksMilliCsv)
    {
        if (string.IsNullOrWhiteSpace(beatTicksMilliCsv))
            return Array.Empty<int>();
        var parts = beatTicksMilliCsv.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var list = new List<int>(parts.Length);
        var prev = -1;
        foreach (var p in parts)
        {
            if (!int.TryParse(p.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) || v < 0)
                throw new InvalidOperationException(Reason("beat-ticks-malformed"));
            if (v <= prev)
                throw new InvalidOperationException(Reason("beat-ticks-not-ascending"));
            list.Add(v);
            prev = v;
        }
        return list;
    }

    public static string ArgmaxRasa(string rasaWeightsCsv)
    {
        // Canonical axes per N5: ordinal-sorted.
        var parts = rasaWeightsCsv.Split(',');
        var bestRasa = "";
        var bestBp   = -1;
        for (var i = 0; i < parts.Length; i++)
        {
            var seg = parts[i].Split(':');
            if (seg.Length != 2) continue;
            if (!int.TryParse(seg[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bp)) continue;
            // Tie-break by ordinal (first wins; N5 RasaAxes is ordinal-sorted).
            if (bp > bestBp) { bestBp = bp; bestRasa = seg[0]; }
        }
        return bestRasa;
    }

    private static byte[] BeIntBytes(int v)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(b, v);
        return b;
    }

    private static byte[] Concat(byte[] a, byte[] b)
    {
        var r = new byte[a.Length + b.Length];
        Buffer.BlockCopy(a, 0, r, 0, a.Length);
        Buffer.BlockCopy(b, 0, r, a.Length, b.Length);
        return r;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
