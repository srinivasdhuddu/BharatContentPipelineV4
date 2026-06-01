using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;

namespace SharedLibrary.Narrative.Script;

/// <summary>
/// BNOS Layer 5 — the reference deterministic <see cref="IBeatFactory"/>.
///
/// Algorithm (zero LLM, zero randomness):
/// <list type="number">
///   <item>Trim the raw script and split on sentence terminators (<c>. ! ?</c>) — preserving order.</item>
///   <item>Classify each sentence into a <see cref="BeatKind"/>:
///     <list type="bullet">
///       <item>Wrapped in straight or curly quotes ⇒ <see cref="BeatKind.Dialogue"/> (speaker = first character listed).</item>
///       <item>Starts with a stage-direction marker (<c>[</c> or <c>(</c>) ⇒ <see cref="BeatKind.Action"/>.</item>
///       <item>Contains transition keywords (<c>cut to</c>, <c>fade to</c>, <c>dissolve</c>) ⇒ <see cref="BeatKind.Transition"/>.</item>
///       <item>First sentence with no characters ⇒ <see cref="BeatKind.Establishing"/>.</item>
///       <item>Otherwise ⇒ <see cref="BeatKind.Visual"/>.</item>
///     </list>
///   </item>
///   <item>Distribute the scene's wall-clock duration across the beats proportional to character count, with a minimum of 1 second per beat. Round-trip preserves total scene duration exactly.</item>
/// </list>
///
/// This is intentionally simple. It exists so the rest of BNOS (Performance, Audio,
/// Conversation) has a deterministic, testable upstream. A smarter LLM-assisted factory
/// can be plugged in later behind the same <see cref="IBeatFactory"/> interface — and
/// any non-determinism it introduces becomes visible at the seam, not hidden in the pipeline.
/// </summary>
public sealed class DeterministicBeatFactory : IBeatFactory
{
    private static readonly Regex SentenceSplitter = new(
        @"(?<=[.!?])\s+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex DialogueQuoted = new(
        "^[\"\u201C](?<text>[^\"\u201D]+)[\"\u201D][.!?]?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly string[] TransitionKeywords =
    {
        "cut to",
        "fade to",
        "fade in",
        "fade out",
        "dissolve",
        "match cut",
    };

    public IReadOnlyList<Beat> FromScene(SceneIntel scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentException.ThrowIfNullOrWhiteSpace(scene.Id);
        if (scene.DurationSeconds <= 0)
            throw new ArgumentException(
                $"SceneIntel '{scene.Id}' has non-positive DurationSeconds={scene.DurationSeconds}.",
                nameof(scene));

        var raw = (scene.RawScriptText ?? string.Empty).Trim();

        if (raw.Length == 0)
        {
            // Empty scene: emit a single establishing beat covering the whole duration.
            return ImmutableArray.Create(Beat.Establishing(
                id: $"{scene.Id}_b0",
                sceneId: scene.Id,
                orderInScene: 0,
                durationSeconds: scene.DurationSeconds,
                emotion: scene.Emotion,
                visualDescription: scene.Title,
                narrativeNodeId: scene.NarrativeNodeId));
        }

        var sentences = SentenceSplitter
            .Split(raw)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();

        if (sentences.Count == 0)
        {
            sentences.Add(raw);
        }

        var classified = ClassifySentences(sentences, scene);
        var withDurations = AssignDurations(classified, scene.DurationSeconds);

        var beats = new List<Beat>(withDurations.Count);
        for (int i = 0; i < withDurations.Count; i++)
        {
            var (kind, text, duration) = withDurations[i];
            beats.Add(BuildBeat(scene, i, kind, text, duration));
        }

        return beats.AsReadOnly();
    }

    private static List<(BeatKind Kind, string Text)> ClassifySentences(
        IReadOnlyList<string> sentences,
        SceneIntel scene)
    {
        var output = new List<(BeatKind, string)>(sentences.Count);
        bool establishingEmitted = false;

        for (int i = 0; i < sentences.Count; i++)
        {
            var sentence = sentences[i];
            var lower = sentence.ToLowerInvariant();
            BeatKind kind;

            if (DialogueQuoted.IsMatch(sentence))
            {
                kind = BeatKind.Dialogue;
            }
            else if (sentence.StartsWith('[') || sentence.StartsWith('('))
            {
                kind = BeatKind.Action;
            }
            else if (TransitionKeywords.Any(k => lower.Contains(k)))
            {
                kind = BeatKind.Transition;
            }
            else if (!establishingEmitted && (scene.Characters.Count == 0 || i == 0))
            {
                kind = BeatKind.Establishing;
                establishingEmitted = true;
            }
            else
            {
                kind = BeatKind.Visual;
            }

            output.Add((kind, sentence));
        }
        return output;
    }

    /// <summary>
    /// Distributes <paramref name="totalSeconds"/> across the classified beats proportional
    /// to text length (character count), with a floor of 1 second per beat. The last beat
    /// absorbs any rounding remainder so the durations sum to <paramref name="totalSeconds"/> exactly.
    /// </summary>
    private static List<(BeatKind Kind, string Text, int DurationSeconds)> AssignDurations(
        List<(BeatKind Kind, string Text)> classified,
        int totalSeconds)
    {
        if (classified.Count == 0)
            return new List<(BeatKind, string, int)>();

        var weights = classified.Select(c => Math.Max(1, c.Text.Length)).ToList();
        var totalWeight = weights.Sum();

        // Reserve 1 second per beat first so floors are always honoured.
        if (totalSeconds < classified.Count)
        {
            // Pathological: more beats than seconds. Coalesce by taking the first.
            var coalesced = string.Join(" ", classified.Select(c => c.Text));
            return new List<(BeatKind, string, int)>
            {
                (classified[0].Kind, coalesced, totalSeconds),
            };
        }

        var result = new List<(BeatKind, string, int)>(classified.Count);
        var remaining = totalSeconds;
        for (int i = 0; i < classified.Count - 1; i++)
        {
            var share = (int)Math.Floor((double)totalSeconds * weights[i] / totalWeight);
            if (share < 1) share = 1;
            if (share > remaining - (classified.Count - 1 - i))
                share = remaining - (classified.Count - 1 - i);
            remaining -= share;
            result.Add((classified[i].Kind, classified[i].Text, share));
        }
        // Last beat absorbs the remainder — guarantees exact sum.
        var last = classified[^1];
        result.Add((last.Kind, last.Text, remaining));
        return result;
    }

    private static Beat BuildBeat(
        SceneIntel scene,
        int orderInScene,
        BeatKind kind,
        string text,
        int durationSeconds)
    {
        var id = $"{scene.Id}_b{orderInScene}";

        return kind switch
        {
            BeatKind.Dialogue => new Beat(
                Id: id,
                SceneId: scene.Id,
                OrderInScene: orderInScene,
                Kind: BeatKind.Dialogue,
                DurationSeconds: durationSeconds,
                Emotion: scene.Emotion,
                CharacterIds: scene.Characters.Take(1).ToImmutableArray(),
                DialogueText: ExtractQuoted(text),
                ActionDescription: null,
                VisualDescription: null,
                NarrativeNodeId: scene.NarrativeNodeId),

            BeatKind.Action => new Beat(
                Id: id,
                SceneId: scene.Id,
                OrderInScene: orderInScene,
                Kind: BeatKind.Action,
                DurationSeconds: durationSeconds,
                Emotion: scene.Emotion,
                CharacterIds: scene.Characters,
                DialogueText: null,
                ActionDescription: text.Trim('[', ']', '(', ')').Trim(),
                VisualDescription: null,
                NarrativeNodeId: scene.NarrativeNodeId),

            BeatKind.Transition => new Beat(
                Id: id,
                SceneId: scene.Id,
                OrderInScene: orderInScene,
                Kind: BeatKind.Transition,
                DurationSeconds: durationSeconds,
                Emotion: scene.Emotion,
                CharacterIds: ImmutableArray<string>.Empty,
                DialogueText: null,
                ActionDescription: null,
                VisualDescription: text,
                NarrativeNodeId: scene.NarrativeNodeId),

            BeatKind.Establishing => Beat.Establishing(
                id: id,
                sceneId: scene.Id,
                orderInScene: orderInScene,
                durationSeconds: durationSeconds,
                emotion: scene.Emotion,
                visualDescription: text,
                narrativeNodeId: scene.NarrativeNodeId),

            _ => new Beat(
                Id: id,
                SceneId: scene.Id,
                OrderInScene: orderInScene,
                Kind: BeatKind.Visual,
                DurationSeconds: durationSeconds,
                Emotion: scene.Emotion,
                CharacterIds: scene.Characters,
                DialogueText: null,
                ActionDescription: null,
                VisualDescription: text,
                NarrativeNodeId: scene.NarrativeNodeId),
        };
    }

    private static string ExtractQuoted(string s)
    {
        var m = DialogueQuoted.Match(s);
        return m.Success ? m.Groups["text"].Value : s.Trim('"', '\u201C', '\u201D');
    }
}
