using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Script;

namespace SharedLibrary.Narrative.Performance;

/// <summary>
/// BNOS Layer 6 — a named, ordered list of <see cref="EmotionToShotRule"/>s
/// plus a fallback rule that applies when no other rule matches.
///
/// <para>
/// Style profiles are JSON-authored; ship two canonical profiles
/// (<c>StyleProfile.IndianEpicDrama.json</c>, <c>StyleProfile.Hollywood.json</c>)
/// embedded as resources in <c>SharedLibrary</c>. The <see cref="StyleProfileLoader"/>
/// can also deserialise arbitrary user-supplied JSON.
/// </para>
/// <para>
/// Rule resolution is deterministic: the first rule whose
/// <see cref="EmotionToShotRule.Emotion"/> + <see cref="EmotionToShotRule.BeatKind"/>
/// match the beat (in declaration order) wins. If none match, <see cref="Fallback"/> is used.
/// </para>
/// </summary>
/// <param name="Name">Stable profile name, e.g. <c>"IndianEpicDrama"</c>, <c>"Hollywood"</c>.</param>
/// <param name="Rules">Ordered list of rules. First match wins.</param>
/// <param name="Fallback">Rule to apply when no <see cref="Rules"/> entry matches the beat.</param>
public sealed record StyleProfile(
    string Name,
    IReadOnlyList<EmotionToShotRule> Rules,
    EmotionToShotRule Fallback)
{
    /// <summary>
    /// Returns the first matching rule for the given beat, or <see cref="Fallback"/>.
    /// Pure / deterministic. Case-insensitive emotion match. Wildcard <c>"*"</c> matches any emotion.
    /// </summary>
    public EmotionToShotRule Resolve(Beat beat)
    {
        ArgumentNullException.ThrowIfNull(beat);

        return Rules.FirstOrDefault(r => Matches(r, beat)) ?? Fallback;
    }

    private static bool Matches(EmotionToShotRule rule, Beat beat)
    {
        var emotionMatches =
            rule.Emotion == EmotionToShotRule.WildcardEmotion
            || string.Equals(rule.Emotion, beat.Emotion, StringComparison.OrdinalIgnoreCase);

        var kindMatches = rule.BeatKind is null || rule.BeatKind == beat.Kind;

        return emotionMatches && kindMatches;
    }
}
