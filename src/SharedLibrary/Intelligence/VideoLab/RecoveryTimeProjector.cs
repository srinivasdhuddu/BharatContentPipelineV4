// ============================================================================
// RecoveryTimeProjector — Innovation 5.9bn
// ============================================================================
// 88TH FUSION. The RECOVERY axis. Given a list of recovery steps, each
// with a name, a duration in minutes, optional dependency on a prior
// step name, and an RPO (recovery point objective) data-loss minutes
// figure, project total recovery time and worst-case data loss.
//
// Algorithm:
//   1. Validate dependency graph (no cycles, all referenced steps exist).
//   2. Topologically order; compute earliest-finish per step:
//        finish[s] = duration[s] + max(finish[dep[s]], 0)
//   3. RTO  = max(finish[s])  — the longest path through the DAG.
//   4. RPO  = max(rpo[s])     — worst data-loss across steps.
//
// Reports per-step finish, RTO, RPO, longest-path step name.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RecoveryTask(string Name, double DurationMinutes, double RpoMinutes, string? DependsOn = null)
{
    public string Name { get; } = Validate(Name, DurationMinutes, RpoMinutes);

    private static string Validate(string name, double dur, double rpo)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name required.", nameof(name));
        if (dur < 0)
            throw new ArgumentOutOfRangeException(nameof(dur), "DurationMinutes must be >= 0.");
        if (rpo < 0)
            throw new ArgumentOutOfRangeException(nameof(rpo), "RpoMinutes must be >= 0.");
        return name;
    }
}

public sealed record RecoveryRow(string Name, double Duration, double Finish, double Rpo);

public sealed record RecoveryReport(
    int StepCount,
    double Rto,
    double Rpo,
    string? CriticalStep,
    IReadOnlyList<RecoveryRow> Rows,
    string Reason);

public static class RecoveryTimeProjector
{
    private const string Ns = "VL.cog.recovery";

    public static RecoveryReport Project(IEnumerable<RecoveryTask> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var arr = steps.ToArray();

        if (arr.Length == 0)
        {
            return new RecoveryReport(0, 0, 0, null, Array.Empty<RecoveryRow>(),
                $"{Ns}: empty plan; RTO=0, RPO=0.");
        }

        var byName = new Dictionary<string, RecoveryTask>(StringComparer.Ordinal);
        foreach (var s in arr)
        {
            if (!byName.TryAdd(s.Name, s))
                throw new ArgumentException($"Duplicate step name '{s.Name}'.");
        }
        foreach (var s in arr)
        {
            if (s.DependsOn != null && !byName.ContainsKey(s.DependsOn))
                throw new ArgumentException($"Step '{s.Name}' depends on missing step '{s.DependsOn}'.");
        }

        // Compute finish times via memoised DFS with cycle detection.
        var finish = new Dictionary<string, double>(StringComparer.Ordinal);
        var stack = new HashSet<string>(StringComparer.Ordinal);

        double Compute(string name)
        {
            if (finish.TryGetValue(name, out var f)) return f;
            if (!stack.Add(name))
                throw new ArgumentException($"Cycle detected at '{name}'.");
            var s = byName[name];
            double depFinish = s.DependsOn is null ? 0 : Compute(s.DependsOn);
            double result = depFinish + s.DurationMinutes;
            stack.Remove(name);
            finish[name] = result;
            return result;
        }

        foreach (var s in arr) Compute(s.Name);

        var rows = arr
            .OrderBy(s => s.Name, StringComparer.Ordinal)
            .Select(s => new RecoveryRow(s.Name, s.DurationMinutes, finish[s.Name], s.RpoMinutes))
            .ToList();

        double rto = finish.Values.Max();
        double rpo = arr.Max(s => s.RpoMinutes);
        string critical = arr.OrderByDescending(s => finish[s.Name]).ThenBy(s => s.Name, StringComparer.Ordinal).First().Name;

        string reason = $"{Ns}: {arr.Length} step(s); RTO={rto:F2}m, RPO={rpo:F2}m, critical={critical}.";
        return new RecoveryReport(arr.Length, rto, rpo, critical, rows, reason);
    }
}
