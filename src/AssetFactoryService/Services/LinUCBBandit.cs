using System.Collections.Concurrent;

namespace AssetFactoryService.Services;

// ─────────────────────────────────────────────────────────────────────────────
// Slice 8 — live LinUCB bandit.
//
// One arm per (niche|language|mood) context. Feature vector per decision is:
//   x = [StyleMatch, NativityMatch, Verified?1:0, PerformanceScore, 1 /*bias*/]
//
// Classic LinUCB updates:
//   A ← A + x x^T
//   b ← b + r x
//   θ̂ ← A⁻¹ b
//   UCB(x) = θ̂·x + α √(x^T A⁻¹ x)
//
// The ranker calls `Score(context, inputs)` to get the exploration-adjusted
// score; `Update(context, inputs, reward)` is driven by post-render feedback
// from CinematicRenderService (Slice 7).
// ─────────────────────────────────────────────────────────────────────────────

public interface ILinUCBBandit : IBanditFeedbackSink
{
    /// <summary>Exploration bonus scalar; tests and diagnostics may tune it.</summary>
    double Alpha { get; }

    /// <summary>Number of contextual arms currently tracked.</summary>
    int ArmCount { get; }

    /// <summary>LinUCB score for the given context + feature inputs (higher = better).</summary>
    double Score(string? niche, string? language, string? mood, RankInputs inputs, DateTime nowUtc);

    /// <summary>Update the per-context model with a realised reward ∈ [0,1].</summary>
    void Update(string? niche, string? language, string? mood, RankInputs inputs, double reward, DateTime nowUtc);

    /// <summary>Learned per-context weight vector θ̂ (aligned with Features()).</summary>
    IReadOnlyList<double> Theta(string? niche, string? language, string? mood);
}

public sealed class LinUCBBandit : ILinUCBBandit
{
    private const int D = 5;   // feature dimension
    public double Alpha { get; }

    private readonly ConcurrentDictionary<string, Arm> _arms = new(StringComparer.Ordinal);
    private readonly List<BanditEvent> _events = new();
    private readonly object _eventsLock = new();

    public LinUCBBandit(double alpha = 0.25) => Alpha = alpha;

    public int ArmCount => _arms.Count;
    public int Count    { get { lock (_eventsLock) return _events.Count; } }

    // ── IBanditFeedbackSink ──
    public void Record(BanditEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        lock (_eventsLock) _events.Add(e);
        // BanditEvent lacks RankInputs (historical shape); treat it as a pure-reward
        // observation against the bias feature — keeps the bias term calibrated.
        var arm = _arms.GetOrAdd(ContextKey(e.Niche, e.Language, e.Mood), _ => new Arm(D));
        var x = new double[D]; x[D - 1] = 1.0;   // only bias active
        lock (arm) arm.Apply(x, Clamp01(e.Reward));
    }

    public IReadOnlyList<BanditEvent> Recent(int take = 100)
    {
        lock (_eventsLock) return _events.TakeLast(Math.Max(0, take)).ToList();
    }

    // ── ILinUCBBandit ──
    public double Score(string? niche, string? language, string? mood, RankInputs inputs, DateTime nowUtc)
    {
        var arm = _arms.GetOrAdd(ContextKey(niche, language, mood), _ => new Arm(D));
        var x = Features(inputs, nowUtc);
        double mean, bonus;
        lock (arm) (mean, bonus) = arm.ScoreWithBonus(x);
        return mean + Alpha * bonus;
    }

    public void Update(string? niche, string? language, string? mood, RankInputs inputs, double reward, DateTime nowUtc)
    {
        var arm = _arms.GetOrAdd(ContextKey(niche, language, mood), _ => new Arm(D));
        var x = Features(inputs, nowUtc);
        lock (arm) arm.Apply(x, Clamp01(reward));

        lock (_eventsLock)
            _events.Add(new BanditEvent(Guid.Empty, niche, language, mood, reward, nowUtc));
    }

    public IReadOnlyList<double> Theta(string? niche, string? language, string? mood)
    {
        if (!_arms.TryGetValue(ContextKey(niche, language, mood), out var arm))
            return new double[D];
        lock (arm) return arm.Theta().ToArray();
    }

    // ── feature pipeline ──
    internal static double[] Features(RankInputs i, DateTime nowUtc)
    {
        var ageDays = Math.Max(0, (nowUtc - i.LastUsedAtUtc).TotalDays);
        var decay   = Math.Pow(0.5, ageDays / 30.0);
        return new[]
        {
            Clamp01(i.StyleMatch),
            Clamp01(i.NativityMatch),
            i.Verified ? 1.0 : 0.0,
            Clamp01(i.PerformanceScore) * decay,
            1.0
        };
    }

    internal static string ContextKey(string? niche, string? language, string? mood)
        => $"{Norm(niche)}|{Norm(language)}|{Norm(mood)}";

    private static string Norm(string? s) => string.IsNullOrWhiteSpace(s) ? "*" : s.Trim().ToLowerInvariant();
    private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

    // ── per-context state ──
    private sealed class Arm
    {
        private readonly int _d;
        // A starts at ridge-identity so A⁻¹ is well-conditioned from the first update.
        private readonly double[,] _A;
        private readonly double[]  _b;

        public Arm(int d)
        {
            _d = d;
            _A = new double[d, d];
            for (int i = 0; i < d; i++) _A[i, i] = 1.0;
            _b = new double[d];
        }

        public void Apply(double[] x, double reward)
        {
            for (int i = 0; i < _d; i++)
            {
                for (int j = 0; j < _d; j++) _A[i, j] += x[i] * x[j];
                _b[i] += reward * x[i];
            }
        }

        public (double mean, double bonus) ScoreWithBonus(double[] x)
        {
            var inv   = Invert(_A);
            var theta = MatVec(inv, _b);
            var mean  = Dot(theta, x);
            var xAix  = Dot(x, MatVec(inv, x));
            var bonus = Math.Sqrt(Math.Max(0, xAix));
            return (mean, bonus);
        }

        public double[] Theta()
        {
            var inv = Invert(_A);
            return MatVec(inv, _b);
        }

        // Compact Gauss–Jordan inverse — d=5 so cost is negligible.
        private double[,] Invert(double[,] src)
        {
            int n = _d;
            var a = new double[n, 2 * n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++) a[i, j] = src[i, j];
                a[i, n + i] = 1.0;
            }
            for (int col = 0; col < n; col++)
            {
                // partial pivot
                int pivot = col;
                for (int r = col + 1; r < n; r++)
                    if (Math.Abs(a[r, col]) > Math.Abs(a[pivot, col])) pivot = r;
                if (pivot != col)
                    for (int j = 0; j < 2 * n; j++) (a[col, j], a[pivot, j]) = (a[pivot, j], a[col, j]);

                var d = a[col, col];
                if (Math.Abs(d) < 1e-12) d = 1e-12;
                for (int j = 0; j < 2 * n; j++) a[col, j] /= d;

                for (int r = 0; r < n; r++)
                {
                    if (r == col) continue;
                    var f = a[r, col];
                    if (f == 0) continue;
                    for (int j = 0; j < 2 * n; j++) a[r, j] -= f * a[col, j];
                }
            }
            var inv = new double[n, n];
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) inv[i, j] = a[i, n + j];
            return inv;
        }

        private static double[] MatVec(double[,] m, double[] v)
        {
            int n = v.Length;
            var r = new double[n];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++) r[i] += m[i, j] * v[j];
            return r;
        }

        private static double Dot(double[] a, double[] b)
        {
            double s = 0;
            for (int i = 0; i < a.Length; i++) s += a[i] * b[i];
            return s;
        }
    }
}
