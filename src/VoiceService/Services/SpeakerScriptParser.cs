// Cinema OS A.1 (KAN-15) — Speaker-script parser.
// Input: a multi-line script with optional "Speaker:" labels.
// Output: an ordered list of segments. Lines without a label inherit the previous
// speaker, or "Narrator" if no speaker has been seen yet.
//
// Grammar (forgiving):
//   <line>      := <speakerLabel>? <text>
//   <speakerLabel> := <Word>+ ":" (case-insensitive, trimmed)
//
// Examples:
//   Lead: O Companion, do not yield to weakness.
//   Companion: My limbs fail me, Lead; my mouth runs dry.
//   The two armies stood facing each other.        // -> previous speaker (Companion)
//
// Stage directions in [square brackets] are dropped (they are not voiced).

using System.Text.RegularExpressions;

namespace VoiceService.Services;

public sealed record SpeakerSegment(string Speaker, string Text, int LineNumber);

public static class SpeakerScriptParser
{
    private static readonly Regex SpeakerLine = new(
        @"^\s*(?<speaker>[A-Za-z][A-Za-z0-9 _\-']{0,32})\s*:\s*(?<text>.+)$",
        RegexOptions.Compiled);
    private static readonly Regex StageDirection = new(@"\[[^\]]*\]", RegexOptions.Compiled);

    public static IReadOnlyList<SpeakerSegment> Parse(string script, string defaultSpeaker = "Narrator")
    {
        if (string.IsNullOrWhiteSpace(script)) return Array.Empty<SpeakerSegment>();

        var segments = new List<SpeakerSegment>();
        var lines = script.Replace("\r\n", "\n").Split('\n');
        string current = defaultSpeaker;
        var buffer = new System.Text.StringBuilder();
        int bufferLine = -1;

        void Flush()
        {
            if (buffer.Length == 0) return;
            var text = StageDirection.Replace(buffer.ToString(), "").Trim();
            if (text.Length > 0)
                segments.Add(new SpeakerSegment(current, CollapseWs(text), bufferLine));
            buffer.Clear();
        }

        for (int i = 0; i < lines.Length; i++)
        {
            var raw = lines[i];
            if (string.IsNullOrWhiteSpace(raw)) { Flush(); continue; }

            var m = SpeakerLine.Match(raw);
            if (m.Success)
            {
                Flush();
                current = NormalizeSpeaker(m.Groups["speaker"].Value);
                buffer.Append(m.Groups["text"].Value);
                bufferLine = i + 1;
            }
            else
            {
                if (buffer.Length > 0) buffer.Append(' ');
                buffer.Append(raw.Trim());
                if (bufferLine < 0) bufferLine = i + 1;
            }
        }
        Flush();
        return segments;
    }

    private static string NormalizeSpeaker(string s) =>
        CollapseWs(s.Trim());

    private static string CollapseWs(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        bool prevWs = false;
        foreach (var c in s)
        {
            bool ws = char.IsWhiteSpace(c);
            if (ws) { if (!prevWs) sb.Append(' '); }
            else sb.Append(c);
            prevWs = ws;
        }
        return sb.ToString().Trim();
    }
}
