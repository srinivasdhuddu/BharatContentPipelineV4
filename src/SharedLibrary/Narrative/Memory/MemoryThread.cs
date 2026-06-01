using System;

namespace SharedLibrary.Narrative.Memory;

/// <summary>
/// BNOS Commit 15 — Narrative Memory Graph (closes critic-response gap G3).
///
/// <para>
/// One Setup→Payoff thread on the Time Spine. Discovered by replaying the
/// graph's tag conventions (see <see cref="MemoryThreadKeys"/>): any node whose
/// <c>Payload.Tags</c> declares <c>memory.setup="thread-name"</c> opens a
/// thread; the first downstream node tagged <c>memory.payoff="thread-name"</c>
/// resolves it. An optional <c>memory.window="seconds"</c> tag pins the
/// expected payoff window for the dangling-foreshadow guard.
/// </para>
/// <para>
/// Pure value-type: same graph in ⇒ same threads out (§I-2).
/// </para>
/// </summary>
/// <param name="Name">Stable thread identifier (the Tags value).</param>
/// <param name="SetupNodeId">Node that opened the thread.</param>
/// <param name="PayoffNodeId">Node that resolved it; <c>null</c> when still open.</param>
/// <param name="SetupTimeSeconds">Wall-clock second of the setup beat (cumulative graph time).</param>
/// <param name="ExpectedPayoffWindowSeconds">Author-declared payoff window; <c>null</c> when unspecified.</param>
/// <param name="Status">Open / Resolved / Abandoned (see <see cref="MemoryThreadStatus"/>).</param>
public sealed record MemoryThread(
    string Name,
    string SetupNodeId,
    string? PayoffNodeId,
    int SetupTimeSeconds,
    int? ExpectedPayoffWindowSeconds,
    MemoryThreadStatus Status)
{
    public static MemoryThread OpenAt(string name, string setupNodeId, int setupTimeSeconds, int? window) =>
        new(Require(name, nameof(name)), Require(setupNodeId, nameof(setupNodeId)),
            null, setupTimeSeconds, window, MemoryThreadStatus.Open);

    public MemoryThread ResolvedAt(string payoffNodeId) =>
        this with { PayoffNodeId = Require(payoffNodeId, nameof(payoffNodeId)), Status = MemoryThreadStatus.Resolved };

    public MemoryThread Abandoned() => this with { Status = MemoryThreadStatus.Abandoned };

    private static string Require(string v, string n) =>
        string.IsNullOrWhiteSpace(v) ? throw new ArgumentException($"{n} is required.", n) : v;
}

/// <summary>BNOS Commit 15 — locked thread-status set.</summary>
public enum MemoryThreadStatus
{
    Open      = 0,
    Resolved  = 1,
    Abandoned = 2,
}

/// <summary>BNOS Commit 15 — locked tag keys used to declare memory threads on a node payload.</summary>
public static class MemoryThreadKeys
{
    public const string Setup        = "memory.setup";
    public const string Payoff       = "memory.payoff";
    public const string WindowSeconds = "memory.window";
}
