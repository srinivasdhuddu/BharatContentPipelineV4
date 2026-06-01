using SharedLibrary.Narrative.Script;

namespace SharedLibrary.Narrative.Performance;

/// <summary>
/// BNOS Layer 6 — a single emotion → shot mapping rule inside a <see cref="StyleProfile"/>.
///
/// <para>
/// A rule matches a beat when (case-insensitive):
/// <list type="bullet">
///   <item><see cref="Emotion"/> equals the beat's <c>Emotion</c> (or is <c>"*"</c> wildcard), AND</item>
///   <item><see cref="BeatKind"/> is null OR equals the beat's <c>Kind</c>.</item>
/// </list>
/// </para>
/// <para>
/// On match, the compiler emits a <see cref="Shot"/> with the rule's <see cref="ShotType"/>,
/// <see cref="CameraMove"/>, and <see cref="LensMm"/>. The beat duration is clamped into
/// <c>[<see cref="MinDurationSeconds"/>, <see cref="MaxDurationSeconds"/>]</c>.
/// </para>
/// </summary>
/// <param name="Emotion">Lower-cased emotion label, or <c>"*"</c> wildcard.</param>
/// <param name="BeatKind">If set, only matches beats of this kind. If null, matches any kind.</param>
/// <param name="ShotType">Resulting <see cref="Performance.ShotType"/> on match.</param>
/// <param name="CameraMove">Resulting <see cref="Performance.CameraMove"/> on match.</param>
/// <param name="LensMm">Resulting focal length in mm.</param>
/// <param name="MinDurationSeconds">Lower clamp on shot duration. Must be &gt; 0.</param>
/// <param name="MaxDurationSeconds">Upper clamp on shot duration. Must be &gt;= <see cref="MinDurationSeconds"/>.</param>
/// <param name="NotesTemplate">Free text rendered into the shot's <c>Notes</c>. Supports tokens <c>{emotion}</c>, <c>{kind}</c>, <c>{character}</c>.</param>
public sealed record EmotionToShotRule(
    string Emotion,
    BeatKind? BeatKind,
    ShotType ShotType,
    CameraMove CameraMove,
    int LensMm,
    int MinDurationSeconds,
    int MaxDurationSeconds,
    string NotesTemplate)
{
    /// <summary>The wildcard emotion token.</summary>
    public const string WildcardEmotion = "*";
}
