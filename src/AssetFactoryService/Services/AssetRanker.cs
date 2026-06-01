namespace AssetFactoryService.Services;

public sealed record RankInputs(
    double StyleMatch,
    double NativityMatch,
    bool Verified,
    DateTime LastUsedAtUtc,
    double PerformanceScore);

public interface IAssetRanker
{
    /// <summary>Composite score in [0,1] — spec §3.6 weighted sum.</summary>
    double Score(RankInputs inputs, DateTime nowUtc);

    /// <summary>Exposed for tests/diagnostics; defaults come from the spec.</summary>
    RankWeights Weights { get; }
}

public sealed record RankWeights(
    double StyleMatch = 0.35,
    double NativityMatch = 0.25,
    double Verified = 0.15,
    double UsageDecay = 0.15,
    double Performance = 0.10,
    double UsageHalfLifeDays = 30.0);

public sealed class FixedWeightsRanker : IAssetRanker
{
    public RankWeights Weights { get; }

    public FixedWeightsRanker() : this(new RankWeights()) { }
    public FixedWeightsRanker(RankWeights w)
    {
        // Sanity: weights should sum to 1.0 (5% tolerance).
        var sum = w.StyleMatch + w.NativityMatch + w.Verified + w.UsageDecay + w.Performance;
        if (Math.Abs(sum - 1.0) > 0.05)
            throw new ArgumentException($"Rank weights must sum to ~1.0 (got {sum:0.###}).");
        Weights = w;
    }

    public double Score(RankInputs i, DateTime nowUtc)
    {
        var ageDays = Math.Max(0, (nowUtc - i.LastUsedAtUtc).TotalDays);
        var decay = Math.Pow(0.5, ageDays / Weights.UsageHalfLifeDays);   // fresher = closer to 1

        var score =
            Weights.StyleMatch    * Clamp01(i.StyleMatch) +
            Weights.NativityMatch * Clamp01(i.NativityMatch) +
            Weights.Verified      * (i.Verified ? 1.0 : 0.0) +
            Weights.UsageDecay    * decay +
            Weights.Performance   * Clamp01(i.PerformanceScore);

        return Math.Round(score, 6);
    }

    private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
}

// ─────────────────────────────────────────────────────────────────────────────
// Bandit feedback sink (LinUCB prep).
// Slice 5 just collects context + reward tuples in memory; Slice 7 wires the
// actual LinUCB update loop that adjusts per-(niche, language, mood) weights.
// ─────────────────────────────────────────────────────────────────────────────

public sealed record BanditEvent(
    Guid AssetId,
    string? Niche,
    string? Language,
    string? Mood,
    double Reward,           // retention signal in [0,1]
    DateTime AtUtc);

public interface IBanditFeedbackSink
{
    void Record(BanditEvent e);
    IReadOnlyList<BanditEvent> Recent(int take = 100);
    int Count { get; }
}

public sealed class InMemoryBanditFeedbackSink : IBanditFeedbackSink
{
    private readonly List<BanditEvent> _events = new();
    private readonly object _lock = new();

    public int Count { get { lock (_lock) return _events.Count; } }

    public void Record(BanditEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        lock (_lock) _events.Add(e);
    }

    public IReadOnlyList<BanditEvent> Recent(int take = 100)
    {
        lock (_lock)
            return _events.TakeLast(Math.Max(0, take)).ToList();
    }
}
