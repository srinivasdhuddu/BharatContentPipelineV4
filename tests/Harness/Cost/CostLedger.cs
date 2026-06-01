using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace BharatHarness.Cost;

/// <summary>
/// HARNESS.10 — per-scenario simulated cost ledger.
///
/// Increments via the WireMock spies on every AOAI / Sarvam / image / render call.
/// Costs are computed against the published baselines:
///
///   • gpt-5.2-chat  prompt:        $2.00 / 1M tokens
///   • gpt-5.2-chat  completion:    $8.00 / 1M tokens
///   • gpt-image-1.5 standard 1024: $0.04 / image
///   • Sarvam Bulbul v3 TTS:        $0.20 / 1M chars
///   • FFmpeg render time (real):   $0.03 / minute (rough cloud-CPU estimate)
///
/// The ledger is snapshot at end of run, written to
/// <c>tests/Harness/Cost/_runs/{scenarioId}-{utc}.json</c>, and compared against
/// <c>tests/Harness/Cost/baseline.json</c>.  CI fails if any field regresses by &gt; 20 %.
/// </summary>
public sealed class CostLedger
{
    private long _promptTokens;
    private long _completionTokens;
    private long _images;
    private long _ttsChars;
    private double _renderMinutes;

    public void AddChat(long prompt, long completion)
    {
        Interlocked.Add(ref _promptTokens, prompt);
        Interlocked.Add(ref _completionTokens, completion);
    }
    public void AddImage(int count = 1)        => Interlocked.Add(ref _images, count);
    public void AddTts(long chars)             => Interlocked.Add(ref _ttsChars, chars);
    public void AddRenderMinutes(double m)
    {
        // Atomic accumulate
        double initial, updated;
        do { initial = _renderMinutes; updated = initial + m; }
        while (System.Math.Abs(System.Threading.Interlocked.CompareExchange(ref _renderMinutes, updated, initial) - initial) > double.Epsilon);
    }

    public CostSnapshot Snapshot()
    {
        decimal usd =
            (decimal)_promptTokens     / 1_000_000m * 2.00m +
            (decimal)_completionTokens / 1_000_000m * 8.00m +
            (decimal)_images                         * 0.04m +
            (decimal)_ttsChars         / 1_000_000m * 0.20m +
            (decimal)_renderMinutes                  * 0.03m;
        return new CostSnapshot(_promptTokens, _completionTokens, _images, _ttsChars, usd);
    }
}

/// <summary>Immutable cost snapshot recorded at end of a scenario.</summary>
public sealed record CostSnapshot(
    long PromptTokens,
    long CompletionTokens,
    long Images,
    long TtsChars,
    decimal TotalUsd);

/// <summary>Helpers for persistence + baseline comparison.</summary>
public static class CostLedgerIo
{
    public static void Save(CostSnapshot snap, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(snap, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static CostSnapshot? LoadOrNull(string path) =>
        File.Exists(path)
            ? JsonSerializer.Deserialize<CostSnapshot>(File.ReadAllText(path))
            : null;

    /// <summary>Returns the per-field % deltas between current and baseline.  >0 means regression.</summary>
    public static IReadOnlyDictionary<string, double> CompareToBaseline(CostSnapshot current, CostSnapshot baseline)
    {
        static double Pct(double curr, double prev) =>
            prev == 0 ? (curr == 0 ? 0 : 1.0) : (curr - prev) / prev;
        return new Dictionary<string, double>
        {
            ["promptTokens"]     = Pct(current.PromptTokens,     baseline.PromptTokens),
            ["completionTokens"] = Pct(current.CompletionTokens, baseline.CompletionTokens),
            ["images"]           = Pct(current.Images,           baseline.Images),
            ["ttsChars"]         = Pct(current.TtsChars,         baseline.TtsChars),
            ["totalUsd"]         = Pct((double)current.TotalUsd, (double)baseline.TotalUsd),
        };
    }
}
