using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Perception;

/// <summary>
/// BNOS Phase I §2 — per-character meaning scalar.
///
/// <para>
/// "Meaning" here is operational, not philosophical: a character accrues
/// meaning when their on-screen emotional state shifts (calm → charged or
/// emotion-label flips). A character that stays in one emotion for the
/// entire graph has zero meaning. A character that transitions through many
/// emotional states has high meaning.
/// </para>
/// <para>
/// This is the determinism-friendly counterpart to "MeaningMap" in the §2
/// counter-proposal: a cheap, observable proxy for narrative significance
/// without ML. Pure / no IO.
/// </para>
/// </summary>
public static class MeaningMap
{
    /// <summary>Score added per emotion-label transition for a character.</summary>
    public const double LabelShiftWeight = 0.5;

    /// <summary>Score added per calm↔charged crossing for a character.</summary>
    public const double ChargeShiftWeight = 0.5;

    /// <summary>
    /// Returns a dictionary of <c>characterId → meaning</c>. Characters that
    /// never appear are absent. Order across a graph traversal is preserved
    /// per character.
    /// </summary>
    public static IReadOnlyDictionary<string, double> Build(IReadOnlyList<NarrativeNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        // For each character keep last-seen emotion (lower-cased) + last-seen charge.
        var lastEmotion = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var lastCharged = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var meaning     = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        foreach (var node in nodes)
        {
            var emotion = node.Emotion ?? string.Empty;
            var charged = !string.IsNullOrWhiteSpace(emotion)
                          && !DeterministicAudienceSimulator.CalmEmotions.Contains(emotion);

            foreach (var character in node.Characters ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(character)) continue;

                if (!meaning.ContainsKey(character)) meaning[character] = 0d;

                if (lastEmotion.TryGetValue(character, out var prevEmotion))
                {
                    if (!string.Equals(prevEmotion, emotion, StringComparison.OrdinalIgnoreCase))
                        meaning[character] += LabelShiftWeight;
                }
                if (lastCharged.TryGetValue(character, out var prevCharged))
                {
                    if (prevCharged != charged)
                        meaning[character] += ChargeShiftWeight;
                }

                lastEmotion[character] = emotion;
                lastCharged[character] = charged;
            }
        }

        return meaning;
    }

    /// <summary>
    /// Mean meaning across all characters. Returns <c>0</c> for an empty map.
    /// </summary>
    public static double Mean(IReadOnlyDictionary<string, double> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (map.Count == 0) return 0d;
        return map.Values.Sum() / map.Count;
    }
}
