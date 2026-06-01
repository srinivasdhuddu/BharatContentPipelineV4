using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Cognitive;

/// <summary>
/// COGNITIVE-LOCK Phase 10 — Adaptive Policy.
///
/// Tabular Q over states (audience, pace, tone) ∈ 3×3×3 = 27, actions
/// {shorten, lengthen, hold}. Trained OFFLINE only on
/// AdaptiveTraceLog records — no online learning inside a gate. The
/// trained policy is wrapped into a frozen <see cref="ICognitiveModel{TInput,TOutput}"/>
/// so the CILBus surfaces it as ranked, counterfactual proposals.
/// The deterministic kernel may override; reasons say so.
/// </summary>
public enum AdaptiveAction
{
    Shorten = 0,
    Lengthen = 1,
    Hold = 2,
}

public sealed record AdaptiveState(string Audience, string Pace, string Tone)
{
    public static int Index(string audience, string pace, string tone)
    {
        int a = Array.IndexOf(IntentVector.Audiences, audience);
        int p = Array.IndexOf(IntentVector.Paces,     pace);
        int t = Array.IndexOf(IntentVector.Tones,     tone);
        if (a < 0 || p < 0 || t < 0) throw new ArgumentException($"VL.cog.cil.adaptive.state invalid ({audience},{pace},{tone})");
        return a * 9 + p * 3 + t;
    }

    public int ToIndex() => Index(Audience, Pace, Tone);

    public AdaptiveState Validated() { _ = ToIndex(); return this; }
}

/// <summary>
/// One offline trace record: a state observation and the
/// engagement-derived reward plus the action that was taken.
/// </summary>
public sealed record AdaptiveTrace(
    AdaptiveState State,
    AdaptiveAction Action,
    double Reward,
    AdaptiveState NextState,
    bool Terminal);

public sealed class AdaptiveTraceLog
{
    private readonly List<AdaptiveTrace> _traces = new();

    public IReadOnlyList<AdaptiveTrace> All => _traces;

    public void Append(AdaptiveTrace t)
    {
        if (t is null) throw new ArgumentNullException(nameof(t));
        t.State.Validated();
        t.NextState.Validated();
        _traces.Add(t);
    }
}

/// <summary>
/// Pinned, frozen model wrapping a trained Q-table. WeightsHash is
/// Blake2b-128 over the row-major canonical Q-table bytes.
/// </summary>
public sealed class AdaptivePolicyModel : ICognitiveModel<AdaptiveState, AdaptiveAction>
{
    private const string Ns = "VL.cog.cil.adaptive";
    private const int States = 27;
    private const int Actions = 3;

    public CognitiveModelVersion Version { get; }
    public IReadOnlyList<double[]> Q { get; }

    internal AdaptivePolicyModel(double[][] q, string semVer, long trainedOnSeed)
    {
        if (q.Length != States) throw new ArgumentException($"{Ns} q rows must = {States}");
        for (int s = 0; s < States; s++) if (q[s].Length != Actions) throw new ArgumentException($"{Ns} q cols must = {Actions}");
        Q = q;

        var bytes = new byte[States * Actions * 8];
        for (int s = 0; s < States; s++)
        for (int a = 0; a < Actions; a++)
        {
            BitConverter.TryWriteBytes(bytes.AsSpan((s * Actions + a) * 8, 8), q[s][a]);
        }
        var weightsHash = Blake2bHash.Hash(bytes, 16).Digest;
        Version = new CognitiveModelVersion(
            Name: "adaptive-policy",
            SemVer: semVer,
            WeightsHash: ToHex(weightsHash),
            TrainedOnSeed: trainedOnSeed);
    }

    public byte[] CanonicalInput(AdaptiveState input)
    {
        input.Validated();
        var ordered = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["audience"] = input.Audience,
            ["pace"]     = input.Pace,
            ["tone"]     = input.Tone,
        };
        return JsonSerializer.SerializeToUtf8Bytes(ordered);
    }

    public IReadOnlyList<CognitiveCandidate<AdaptiveAction>> Score(AdaptiveState input, long seed)
    {
        var s = input.ToIndex();
        // Sigmoid-temperature mix with seed so different seeds nudge tie-
        // breaks deterministically without changing the ordering when one
        // action dominates.
        var mixedBytes = new byte[8 + 4];
        BitConverter.TryWriteBytes(mixedBytes.AsSpan(0, 8), seed);
        BitConverter.TryWriteBytes(mixedBytes.AsSpan(8, 4), s);
        var noise = Blake2bHash.Hash(mixedBytes, Actions).Digest;

        var cands = new List<CognitiveCandidate<AdaptiveAction>>(Actions);
        for (int a = 0; a < Actions; a++)
        {
            // 1e-9 epsilon noise in [0, ~1e-9) for tie-break only.
            double eps = (noise[a] / 256.0) * 1e-9;
            double q = Q[s][a] + eps;
            var act = (AdaptiveAction)a;
            cands.Add(new CognitiveCandidate<AdaptiveAction>(
                Value: act,
                Score: q,
                Reasons: new[]
                {
                    $"{Ns}.q s=({input.Audience},{input.Pace},{input.Tone})#{s} a={act} q={Q[s][a]:F6}",
                }));
        }
        return cands;
    }

    private static string ToHex(byte[] b)
    {
        var sb = new StringBuilder(b.Length * 2);
        foreach (var x in b) sb.Append(x.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}

/// <summary>
/// Pure offline trainer. Determinism contract: same (traces, seed) ⇒
/// byte-equal Q-table ⇒ identical WeightsHash. There is intentionally
/// no /train endpoint — training is offline only, lands as a NEXT
/// frozen modelVersion.
/// </summary>
public static class OfflineTrainer
{
    private const string Ns = "VL.cog.cil.adaptive.train";

    public static AdaptivePolicyModel Train(IReadOnlyList<AdaptiveTrace> traces, long seed, string semVer = "1.0.0")
    {
        if (traces is null) throw new ArgumentNullException(nameof(traces));
        // Seed-derived, but bounded learning rate so very large seeds
        // do not collapse the update.
        var alphaBytes = BitConverter.GetBytes(seed);
        var alphaHash = Blake2bHash.Hash(alphaBytes, 4).Digest;
        // alpha ∈ [0.05, 0.55]
        double alpha = 0.05 + (BitConverter.ToUInt32(alphaHash, 0) / (double)uint.MaxValue) * 0.50;
        const double gamma = 0.9;

        var transitions = traces
            .Select(t => new QLearningTabular.Transition(
                State: t.State.ToIndex(),
                Action: (int)t.Action,
                Reward: t.Reward,
                NextState: t.NextState.ToIndex(),
                Terminal: t.Terminal))
            .ToList();

        var report = QLearningTabular.Run(27, 3, transitions, alpha, gamma);
        var q = report.Q.Select(row => (double[])((double[])row).Clone()).ToArray();
        return new AdaptivePolicyModel(q, semVer, seed);
    }

    public static string TraceDigest(IReadOnlyList<AdaptiveTrace> traces)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < traces.Count; i++)
        {
            var t = traces[i];
            sb.Append(t.State.ToIndex()).Append('|').Append((int)t.Action).Append('|')
              .Append(t.Reward.ToString("R", CultureInfo.InvariantCulture)).Append('|')
              .Append(t.NextState.ToIndex()).Append('|').Append(t.Terminal ? '1' : '0').Append(';');
        }
        var h = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 16).Digest;
        var hex = new StringBuilder(h.Length * 2);
        foreach (var b in h) hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return hex.ToString();
    }
}
