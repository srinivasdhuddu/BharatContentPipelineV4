// BCOS-D2 — Pure-static canonicalizer + validator for TeluguNarratorBeat.
//
// Two responsibilities:
//   1. Canonicalize: produce the exact UTF-8 byte string that the bake LLM
//      and the seed cache key off. Idempotent — Canonicalize(Canonicalize(x))
//      is byte-identical to Canonicalize(x).
//   2. Validate: surface charter-compliant reason strings under the namespace
//      VL.cog.dir.lang.te.poetry.<axis>. Never throws.
//
// Determinism rules:
//   * Telugu text is NFC-normalised before hashing.
//   * Breath marks are emitted in ascending OffsetChars order (caller is
//      not required to pre-sort).
//   * Field separator is '\n', sub-field separator is '|', breath separator
//      is ',', kind tokens are 'S','M','L','E'.
//   * Forbid-non-native: the canonical body still contains the offending
//      bytes — the caller decides whether to gate on Validate.

using System.Globalization;
using System.Text;

namespace SharedLibrary.Director;

public static class TeluguBeatCanonicalizer
{
    private const string Ns = "VL.cog.dir.lang.te.poetry";

    // ─────────────────────────────────────────────────────────────────────
    // Canonical body (byte-stable). Caller hashes / cache-keys this string.
    // ─────────────────────────────────────────────────────────────────────
    public static string Canonicalize(TeluguNarratorBeat beat)
    {
        var line = beat.TargetLineTe.Normalize(NormalizationForm.FormC);

        // Sort breath marks by offset (idempotent — already-sorted input is a
        // no-op). Stable sort to keep equal-offset marks in input order.
        var marks = beat.BreathMarks
            .Select((m, i) => (m, i))
            .OrderBy(p => p.m.OffsetChars)
            .ThenBy(p => p.i)
            .Select(p => p.m)
            .ToArray();

        var sb = new StringBuilder(256 + line.Length);
        sb.Append("vte1\n");
        sb.Append("beatId=").Append(beat.BeatId).Append('\n');
        sb.Append("cadence=").Append((int)beat.Cadence).Append('\n');
        sb.Append("dur=").Append(F(beat.TargetDurationSec)).Append('\n');
        sb.Append("forbidNonNative=").Append(beat.ForbidNonNativeScript ? "1" : "0").Append('\n');
        sb.Append("breaths=");
        for (var k = 0; k < marks.Length; k++)
        {
            if (k > 0) sb.Append(',');
            sb.Append(marks[k].OffsetChars).Append(KindToken(marks[k].Kind));
        }
        sb.Append('\n');
        sb.Append("line=").Append(line).Append('\n');
        return sb.ToString();
    }

    // ─────────────────────────────────────────────────────────────────────
    // Validation. Returns Ok=true on success; on failure Reason begins with Ns.
    // ─────────────────────────────────────────────────────────────────────
    public static TeluguBeatValidationResult Validate(TeluguNarratorBeat beat)
    {
        if (string.IsNullOrWhiteSpace(beat.BeatId))
            return Fail("empty-beat-id");
        if (string.IsNullOrEmpty(beat.TargetLineTe))
            return Fail("empty-target-line");
        if (beat.TargetDurationSec <= 0.0 || double.IsNaN(beat.TargetDurationSec) || double.IsInfinity(beat.TargetDurationSec))
            return Fail($"non-positive-duration:{F(beat.TargetDurationSec)}");

        var line = beat.TargetLineTe.Normalize(NormalizationForm.FormC);

        // Breath marks: ascending or equal acceptable; out-of-range fails.
        for (var k = 0; k < beat.BreathMarks.Count; k++)
        {
            var m = beat.BreathMarks[k];
            if (m.OffsetChars < 0 || m.OffsetChars > line.Length)
                return Fail($"breath-out-of-range:idx={k},offset={m.OffsetChars},lineLen={line.Length}");
        }

        if (beat.ForbidNonNativeScript)
        {
            // Native Telugu block: U+0C00..U+0C7F. Allow whitespace, common
            // Indic punctuation, ASCII digits and common ASCII punct used in
            // narration (period, comma, em-dash, quote, hyphen). Reject any
            // Latin letters or other Indic scripts.
            var bad = FindNonNative(line);
            if (bad >= 0)
            {
                var ch = line[bad];
                return Fail($"non-te-script:offset={bad},u+{((int)ch):X4}");
            }
        }

        return new TeluguBeatValidationResult(Ok: true, Reason: null);
    }

    // ─────────────────────────────────────────────────────────────────────
    // Internals.
    // ─────────────────────────────────────────────────────────────────────
    private static int FindNonNative(string line)
    {
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            // Telugu native block.
            if (c >= 0x0C00 && c <= 0x0C7F) continue;
            // Whitespace + ASCII control allowance.
            if (char.IsWhiteSpace(c)) continue;
            // Common ASCII punctuation used in narration prose.
            if ("\"'-—–…·.,;:!?()[]{}<>".IndexOf(c) >= 0) continue;
            // ASCII digits (years, counts).
            if (c >= '0' && c <= '9') continue;
            // Common Indic punctuation block (Devanagari danda etc).
            if (c == '\u0964' || c == '\u0965') continue;
            // Anything else: non-native.
            return i;
        }
        return -1;
    }

    private static TeluguBeatValidationResult Fail(string axisDetail) =>
        new(Ok: false, Reason: $"{Ns}:{axisDetail}");

    private static string KindToken(BreathKind k) => k switch
    {
        BreathKind.Short     => "S",
        BreathKind.Medium    => "M",
        BreathKind.Long      => "L",
        BreathKind.PhraseEnd => "E",
        _ => "?"
    };

    private static string F(double v) => v.ToString("F3", CultureInfo.InvariantCulture);
}
