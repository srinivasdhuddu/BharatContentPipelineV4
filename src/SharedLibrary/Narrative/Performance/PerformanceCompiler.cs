using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Script;

namespace SharedLibrary.Narrative.Performance;

/// <summary>
/// BNOS Layer 6 — default deterministic <see cref="IPerformanceCompiler"/>.
///
/// <para><b>Algorithm:</b></para>
/// <list type="number">
///   <item>For each beat, in input order:</item>
///   <item>Resolve the matching rule via <see cref="StyleProfile.Resolve"/> (first match, falls back to <see cref="StyleProfile.Fallback"/>).</item>
///   <item>Compute the shot's duration: <c>clamp(beat.DurationSeconds, rule.Min, rule.Max)</c>.</item>
///   <item>Render the shot's notes from <see cref="EmotionToShotRule.NotesTemplate"/> by substituting tokens
///         <c>{emotion}</c>, <c>{kind}</c>, <c>{character}</c> (first character id, or empty).</item>
///   <item>Emit a <see cref="Shot"/> with id <c>{beat.Id}_shot_0</c>, OrderInBeat=0.</item>
/// </list>
/// <para>Pure, deterministic, allocation-light. Same inputs → same outputs.</para>
/// </summary>
public sealed class PerformanceCompiler : IPerformanceCompiler
{
    /// <summary>Convenience singleton — the compiler holds no state.</summary>
    public static readonly PerformanceCompiler Instance = new();

    /// <inheritdoc />
    public IReadOnlyList<Shot> Compile(IReadOnlyList<Beat> beats, StyleProfile styleProfile)
    {
        ArgumentNullException.ThrowIfNull(beats);
        ArgumentNullException.ThrowIfNull(styleProfile);

        if (beats.Count == 0)
        {
            return Array.Empty<Shot>();
        }

        var shots = new List<Shot>(beats.Count);
        foreach (var beat in beats)
        {
            if (beat is null)
            {
                throw new ArgumentException("Beats list contains a null entry.", nameof(beats));
            }

            var rule = styleProfile.Resolve(beat);
            var duration = Math.Clamp(beat.DurationSeconds, rule.MinDurationSeconds, rule.MaxDurationSeconds);
            var notes = RenderNotes(rule.NotesTemplate, beat);

            shots.Add(new Shot(
                Id: $"{beat.Id}_shot_0",
                BeatId: beat.Id,
                OrderInBeat: 0,
                Type: rule.ShotType,
                DurationSeconds: duration,
                CameraMove: rule.CameraMove,
                LensMm: rule.LensMm,
                Notes: notes,
                StyleProfileName: styleProfile.Name));
        }

        return shots.AsReadOnly();
    }

    private static string RenderNotes(string template, Beat beat)
    {
        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        var character = beat.CharacterIds.Count > 0 ? beat.CharacterIds[0] : string.Empty;
        return template
            .Replace("{emotion}",   beat.Emotion ?? string.Empty, StringComparison.Ordinal)
            .Replace("{kind}",      beat.Kind.ToString(),         StringComparison.Ordinal)
            .Replace("{character}", character,                    StringComparison.Ordinal);
    }
}
