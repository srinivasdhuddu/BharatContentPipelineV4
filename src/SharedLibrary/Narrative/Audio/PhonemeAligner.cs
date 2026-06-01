using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Conversation;

namespace SharedLibrary.Narrative.Audio;

/// <summary>
/// BNOS Layer 8 — default <see cref="IPhonemeAligner"/>.
///
/// <para><b>Align algorithm:</b></para>
/// <list type="number">
///   <item>Validate phoneme stream: non-empty, every <c>T &gt;= 0</c>, every <c>DurationSeconds &gt; 0</c>, monotonic non-decreasing <c>T</c>.</item>
///   <item><c>endSeconds = max(P.T + P.DurationSeconds for P in phonemes)</c>.</item>
///   <item><c>ActualDurationSeconds = max(1, ceil(endSeconds))</c>. (Lower-bounded at 1s so the integer
///       conversation IR can't end up with a zero-duration turn.)</item>
///   <item>Emit <see cref="AlignedTurn"/> with original duration + delta for audit / IDE reporting.</item>
/// </list>
/// <para>
/// <b>ApplyAlignmentsToTurns</b>: returns a new list with each <see cref="DialogueTurn.DurationSeconds"/>
/// replaced by the aligned actual duration when an alignment is present; otherwise the turn is passed
/// through untouched. Pure / deterministic / allocation-light.
/// </para>
/// </summary>
public sealed class PhonemeAligner : IPhonemeAligner
{
    /// <summary>Singleton — no state.</summary>
    public static readonly PhonemeAligner Instance = new();

    /// <inheritdoc />
    public AlignedTurn Align(DialogueTurn turn, IReadOnlyList<Phoneme> phonemes)
    {
        ArgumentNullException.ThrowIfNull(turn);
        ArgumentNullException.ThrowIfNull(phonemes);
        if (phonemes.Count == 0)
        {
            throw new ArgumentException("Phonemes list must be non-empty.", nameof(phonemes));
        }

        var lastT = double.NegativeInfinity;
        var endSeconds = 0.0;
        for (var i = 0; i < phonemes.Count; i++)
        {
            var ph = phonemes[i];
            if (ph is null) throw new ArgumentException($"Null phoneme at index {i}.", nameof(phonemes));
            if (ph.T < 0.0) throw new ArgumentException($"Phoneme[{i}].T must be >= 0 (got {ph.T}).", nameof(phonemes));
            if (!(ph.DurationSeconds > 0.0)) throw new ArgumentException($"Phoneme[{i}].DurationSeconds must be > 0 (got {ph.DurationSeconds}).", nameof(phonemes));
            if (ph.T < lastT) throw new ArgumentException($"Phoneme[{i}].T not monotonic non-decreasing.", nameof(phonemes));
            lastT = ph.T;

            var end = ph.T + ph.DurationSeconds;
            if (end > endSeconds) endSeconds = end;
        }

        var actual = Math.Max(1, (int)Math.Ceiling(endSeconds));
        return new AlignedTurn(
            TurnId: turn.Id,
            Phonemes: phonemes,
            ActualDurationSeconds: actual,
            OriginalDurationSeconds: turn.DurationSeconds,
            DurationDeltaSeconds: actual - turn.DurationSeconds);
    }

    /// <inheritdoc />
    public IReadOnlyList<DialogueTurn> ApplyAlignmentsToTurns(
        IReadOnlyList<DialogueTurn> turns,
        IReadOnlyDictionary<string, AlignedTurn> alignmentsByTurnId)
    {
        ArgumentNullException.ThrowIfNull(turns);
        ArgumentNullException.ThrowIfNull(alignmentsByTurnId);

        return turns
            .Select(t => alignmentsByTurnId.TryGetValue(t.Id, out var a)
                ? t with { DurationSeconds = a.ActualDurationSeconds }
                : t)
            .ToList()
            .AsReadOnly();
    }
}
