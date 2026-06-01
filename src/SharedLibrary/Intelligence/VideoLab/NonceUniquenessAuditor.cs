using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record NonceUse(string Nonce, long Timestamp)
{
    public string Nonce { get; } = string.IsNullOrWhiteSpace(Nonce)
        ? throw new ArgumentException("Nonce required.", nameof(Nonce)) : Nonce;
    public long Timestamp { get; } = Timestamp < 0
        ? throw new ArgumentOutOfRangeException(nameof(Timestamp), "Timestamp must be >= 0.")
        : Timestamp;
}

public sealed record NonceCollision(string Nonce, int Count, long FirstTs, long LastTs);

public sealed record NonceAuditReport(
    int UseCount,
    int UniqueCount,
    int CollisionCount,
    int InWindowCount,
    long Window,
    IReadOnlyList<NonceCollision> Collisions,
    string Reason);

public static class NonceUniquenessAuditor
{
    private const string Ns = "VL.cog.nonce";

    /// <summary>
    /// Audits nonce uses for replay risk. Any nonce that appears more than once is a hard
    /// collision; collisions whose first/last span fits inside `window` are flagged separately
    /// because in-window replays defeat short-lived freshness guarantees.
    /// </summary>
    public static NonceAuditReport Audit(IReadOnlyList<NonceUse> uses, long window)
    {
        if (uses is null) throw new ArgumentNullException(nameof(uses));
        if (uses.Count == 0)
            throw new ArgumentException("At least 1 use required.", nameof(uses));
        if (window < 0)
            throw new ArgumentOutOfRangeException(nameof(window), "window must be >= 0.");

        var groups = uses
            .GroupBy(u => u.Nonce, StringComparer.Ordinal)
            .ToArray();

        var collisions = new List<NonceCollision>();
        var inWindow = 0;
        foreach (var g in groups)
        {
            var arr = g.ToArray();
            if (arr.Length < 2) continue;
            var minTs = arr.Min(x => x.Timestamp);
            var maxTs = arr.Max(x => x.Timestamp);
            collisions.Add(new NonceCollision(g.Key, arr.Length, minTs, maxTs));
            if (maxTs - minTs <= window) inWindow += 1;
        }

        var ordered = collisions
            .OrderByDescending(c => c.Count)
            .ThenBy(c => c.Nonce, StringComparer.Ordinal)
            .ToArray();

        return new NonceAuditReport(
            uses.Count,
            groups.Length,
            ordered.Length,
            inWindow,
            window,
            ordered,
            ordered.Length == 0
                ? $"{Ns}: {uses.Count} use(s), all unique"
                : $"{Ns}: {ordered.Length} colliding nonce(s), {inWindow} in window={window}");
    }
}
