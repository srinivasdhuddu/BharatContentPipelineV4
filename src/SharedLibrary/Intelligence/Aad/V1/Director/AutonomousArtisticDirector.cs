// Bharat Cinema OS · N5 sub-step N5.5 · AutonomousArtisticDirector.
//
// Pure-static, deterministic AAD policy. AIM §14: "Same seed → same
// taste. The AAD is NOT an LLM — it is a closed-form policy over a
// signed feature vector."
//
// Decide(anchor, prior, beatHash, seed) derives every taste field
// from a single Blake2b-256 digest of
// (anchorHash || priorFeatureHash || beatHash || seed-be-bytes).
// Rasa weights use largest-remainder normalisation to land on the
// exact RasaSumBp = 10000 invariant required by the gate.
//
// This is intentionally a minimal contract-layer policy. The
// AIM-faithful policy (richer PCDU coupling) is a later rung.
//
// Ns: "cinema.aad.director" (also the family namespace whose
// audit signal "director-violation" the gate emits).

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Aad.V1.Director;

public static class AutonomousArtisticDirector
{
    public const string Ns = "cinema.aad.director";

    /// <summary>
    /// Deterministic closed-form decider. Returns an unsigned
    /// <see cref="AadTasteVector"/> (signature/hash empty) bound by
    /// hash to (anchor, prior, beat, seed). Caller must sign with
    /// <see cref="AadTasteVectorSigner.Sign"/>.
    /// </summary>
    public static AadTasteVector Decide(
        CharterTasteAnchor     anchor,
        PriorWorkFeatureVector prior,
        string                 beatHashBlake2b,
        long                   seed)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        ArgumentNullException.ThrowIfNull(prior);
        if (string.IsNullOrEmpty(anchor.AnchorHashBlake2b))
            throw new InvalidOperationException(Reason("anchor-unsigned"));
        if (string.IsNullOrEmpty(prior.PriorFeatureHashBlake2b))
            throw new InvalidOperationException(Reason("prior-unsigned"));
        if (string.IsNullOrEmpty(beatHashBlake2b))
            throw new InvalidOperationException(Reason("beat-hash-empty"));

        // ── 1. Mix inputs into one 32-byte digest. ──────────────────
        var seedBytes = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(seedBytes, seed);

        var mixBytes = new List<byte>(256);
        mixBytes.AddRange(Encoding.ASCII.GetBytes(anchor.AnchorHashBlake2b));
        mixBytes.Add(0x00);
        mixBytes.AddRange(Encoding.ASCII.GetBytes(prior.PriorFeatureHashBlake2b));
        mixBytes.Add(0x00);
        mixBytes.AddRange(Encoding.ASCII.GetBytes(beatHashBlake2b));
        mixBytes.Add(0x00);
        mixBytes.AddRange(seedBytes);

        var digest = Blake2bHash.Hash(mixBytes.ToArray(), 32).Digest; // 32 bytes

        // ── 2. Derive rasa-weights (8 axes) via largest-remainder. ──
        // Use first 16 bytes (two per axis) as unsigned shares.
        var shares = new double[AadTasteVector.RasaAxes.Count];
        double total = 0;
        for (var i = 0; i < shares.Length; i++)
        {
            var raw = BinaryPrimitives.ReadUInt16BigEndian(digest.AsSpan(i * 2, 2));
            // Avoid all-zero degenerate share by adding 1.
            shares[i] = raw + 1;
            total    += shares[i];
        }
        var bpFloors = new int[shares.Length];
        var remainders = new (int Index, double Frac)[shares.Length];
        var assigned = 0;
        for (var i = 0; i < shares.Length; i++)
        {
            var exact = shares[i] * AadTasteVectorSigner.RasaSumBp / total;
            bpFloors[i]   = (int)Math.Floor(exact);
            remainders[i] = (i, exact - bpFloors[i]);
            assigned     += bpFloors[i];
        }
        var leftover = AadTasteVectorSigner.RasaSumBp - assigned;
        // Distribute leftover to largest fractional remainders (ties broken by index — deterministic).
        var ordered = remainders.OrderByDescending(r => r.Frac).ThenBy(r => r.Index).ToArray();
        for (var k = 0; k < leftover; k++)
            bpFloors[ordered[k].Index] += 1;

        var csvParts = new string[AadTasteVector.RasaAxes.Count];
        for (var i = 0; i < AadTasteVector.RasaAxes.Count; i++)
            csvParts[i] = AadTasteVector.RasaAxes[i] + ":" + bpFloors[i].ToString(CultureInfo.InvariantCulture);
        var rasaCsv = string.Join(",", csvParts);

        // ── 3. Frame-rhythm bias from bytes 16..17. ─────────────────
        var rhythmRaw = BinaryPrimitives.ReadInt16BigEndian(digest.AsSpan(16, 2));
        var rhythmMil = (int)Math.Round((double)rhythmRaw / short.MaxValue * AadTasteVectorSigner.MaxRhythmMil);
        if (rhythmMil < AadTasteVectorSigner.MinRhythmMil) rhythmMil = AadTasteVectorSigner.MinRhythmMil;
        if (rhythmMil > AadTasteVectorSigner.MaxRhythmMil) rhythmMil = AadTasteVectorSigner.MaxRhythmMil;

        // ── 4. Lighting-motif index from bytes 18..19 mod 24. ───────
        var motifRaw = BinaryPrimitives.ReadUInt16BigEndian(digest.AsSpan(18, 2));
        var motifIdx = motifRaw % AadTasteVector.LightingMotifs.Count;
        var lightingTag = AadTasteVector.LightingMotifs[motifIdx];

        // ── 5. Palette-skew triplet from bytes 20..25. ──────────────
        var labL = (int)Math.Round((double)BinaryPrimitives.ReadInt16BigEndian(digest.AsSpan(20, 2)) / short.MaxValue * AadTasteVectorSigner.MaxPaletteMil);
        var labA = (int)Math.Round((double)BinaryPrimitives.ReadInt16BigEndian(digest.AsSpan(22, 2)) / short.MaxValue * AadTasteVectorSigner.MaxPaletteMil);
        var labB = (int)Math.Round((double)BinaryPrimitives.ReadInt16BigEndian(digest.AsSpan(24, 2)) / short.MaxValue * AadTasteVectorSigner.MaxPaletteMil);
        labL = Math.Clamp(labL, AadTasteVectorSigner.MinPaletteMil, AadTasteVectorSigner.MaxPaletteMil);
        labA = Math.Clamp(labA, AadTasteVectorSigner.MinPaletteMil, AadTasteVectorSigner.MaxPaletteMil);
        labB = Math.Clamp(labB, AadTasteVectorSigner.MinPaletteMil, AadTasteVectorSigner.MaxPaletteMil);
        var paletteCsv =
            "L:" + labL.ToString(CultureInfo.InvariantCulture) +
            ",a:" + labA.ToString(CultureInfo.InvariantCulture) +
            ",b:" + labB.ToString(CultureInfo.InvariantCulture);

        // ── 6. Viseme restraint from bytes 26..27 mapped to [0..10000]. ─
        var visRaw = BinaryPrimitives.ReadUInt16BigEndian(digest.AsSpan(26, 2));
        var visemeBp = (int)Math.Round((double)visRaw / ushort.MaxValue * AadTasteVectorSigner.MaxVisemeBp);
        visemeBp = Math.Clamp(visemeBp, AadTasteVectorSigner.MinVisemeBp, AadTasteVectorSigner.MaxVisemeBp);

        return AadTasteVectorSigner.Assemble(
            anchorHashBlake2b:       anchor.AnchorHashBlake2b,
            priorFeatureHashBlake2b: prior.PriorFeatureHashBlake2b,
            beatHashBlake2b:         beatHashBlake2b,
            seed:                    seed,
            rasaWeightsCsv:          rasaCsv,
            rhythmBiasMilli:         rhythmMil,
            lightingMotifTag:        lightingTag,
            paletteSkewLabMilli:     paletteCsv,
            visemeRestraintBp:       visemeBp,
            operatorOverrideTag:     "");
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
