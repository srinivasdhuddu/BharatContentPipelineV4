using SharedLibrary.Models.World;

namespace TimelineService.Services;

public interface IBeatSync
{
    /// <summary>
    /// Snap a set of candidate keyframe times (ms) onto the nearest beat if one
    /// lies within the snap window. Returns the adjusted list preserving order.
    /// Pre-phoneme: Slice 6 uses ScriptLayer.Beats; Slice 8 upgrades to phoneme timings.
    /// </summary>
    IReadOnlyList<Keyframe> Snap(
        IReadOnlyList<Keyframe> candidates,
        IReadOnlyList<Beat> beats,
        string sceneId,
        double snapWindowMs = 120.0);
}

public sealed class DefaultBeatSync : IBeatSync
{
    public IReadOnlyList<Keyframe> Snap(
        IReadOnlyList<Keyframe> candidates,
        IReadOnlyList<Beat> beats,
        string sceneId,
        double snapWindowMs = 120.0)
    {
        if (candidates.Count == 0 || beats.Count == 0) return candidates;

        var beatMs = beats
            .Where(b => string.Equals(b.SceneId, sceneId, StringComparison.Ordinal))
            .Select(b => b.AtSec * 1000.0)
            .OrderBy(t => t)
            .ToArray();
        if (beatMs.Length == 0) return candidates;

        var snapped = new List<Keyframe>(candidates.Count);
        foreach (var k in candidates)
        {
            var nearest = Nearest(beatMs, k.AtMs);
            var adjusted = Math.Abs(nearest - k.AtMs) <= snapWindowMs ? nearest : k.AtMs;
            snapped.Add(new Keyframe(adjusted, k.Properties));
        }
        return snapped
            .OrderBy(k => k.AtMs)
            .ToList();
    }

    private static double Nearest(double[] sorted, double target)
    {
        // Binary search over sorted beats.
        int lo = 0, hi = sorted.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) >>> 1;
            if (sorted[mid] < target) lo = mid + 1; else hi = mid;
        }
        double a = sorted[Math.Max(0, lo - 1)];
        double b = sorted[lo];
        return Math.Abs(target - a) <= Math.Abs(target - b) ? a : b;
    }
}
