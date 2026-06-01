using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Narrative.Audio;

/// <summary>
/// BNOS Layer 8 — default <see cref="IDeterministicPhonemeGenerator"/>.
///
/// <para><b>Algorithm:</b></para>
/// <list type="number">
///   <item>Lower-case <paramref name="text"/>. Strip every char that is neither letter nor whitespace.</item>
///   <item>Split into words on whitespace. Discard empty words.</item>
///   <item>For each word, emit one phoneme per letter; symbol = upper-cased letter.</item>
///   <item>Between words, insert a single <c>"_"</c> silence phoneme (skipped at the start/end).</item>
///   <item>If the text yielded zero non-silence symbols, emit a single <c>"_"</c> silence covering the full target duration.</item>
///   <item>Distribute the target duration evenly across phonemes; the last phoneme absorbs any remainder so the total is exact.</item>
/// </list>
/// <para>
/// Pure / deterministic / allocation-light. Identical (text, duration, language) → identical output.
/// </para>
/// </summary>
public sealed class DeterministicPhonemeGenerator : IDeterministicPhonemeGenerator
{
    /// <summary>Singleton — no state.</summary>
    public static readonly DeterministicPhonemeGenerator Instance = new();

    /// <inheritdoc />
    public IReadOnlyList<Phoneme> Generate(string text, double targetDurationSeconds, string language)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(language);
        if (!double.IsFinite(targetDurationSeconds) || targetDurationSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetDurationSeconds),
                $"{nameof(targetDurationSeconds)} must be a finite positive number.");
        }

        var symbols = ExtractSymbols(text);
        if (symbols.Count == 0)
        {
            return new[] { new Phoneme("_", 0.0, targetDurationSeconds) };
        }

        var per = targetDurationSeconds / symbols.Count;
        var phonemes = new List<Phoneme>(symbols.Count);
        var t = 0.0;
        for (var i = 0; i < symbols.Count; i++)
        {
            var dur = (i == symbols.Count - 1) ? (targetDurationSeconds - t) : per;
            phonemes.Add(new Phoneme(symbols[i], t, dur));
            t += per;
        }
        return phonemes;
    }

    private static List<string> ExtractSymbols(string text)
    {
        var lower = text.ToLowerInvariant();
        var words = lower
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) // any whitespace
            .Select(w => new string(w.Where(char.IsLetter).ToArray()))
            .Where(w => w.Length > 0)
            .ToList();

        var symbols = new List<string>();
        for (var i = 0; i < words.Count; i++)
        {
            if (i > 0) symbols.Add("_"); // inter-word silence
            foreach (var c in words[i]) symbols.Add(char.ToUpperInvariant(c).ToString());
        }
        return symbols;
    }
}
