// Bharat Cinema OS · Phase V.2 · Determinism abstraction substrate.
//
// Foundation for the ~398 observational non-determinism surface
// identified by Visible-Defects Census V2 (commit 213931a, line ~108).
// This file ships ONLY the abstractions + reference implementations;
// the actual call-site migration sweep is Phase V.2 proper and lives
// in subsequent commits, one bounded service at a time, so each step
// stays auditable.
//
// Charter ladder:
//   Phase V    (commit 37dab40) — closed 2 POC-blocking semantic
//                                 non-det sites in BGM stack
//   Phase V.1 (this commit)     — ship IDeterministicClock +
//                                 IIdAllocator abstractions +
//                                 FixedClock / SystemClock /
//                                 SequentialIdAllocator /
//                                 RandomIdAllocator reference impls
//   Phase V.2 (future)          — service-by-service migration sweep
//                                 of the 174 files / ~398 calls
//
// Reason-trace Ns = "cinema.determinism.substrate".

namespace SharedLibrary.Intelligence.Determinism.V1;

using System;
using System.Buffers.Binary;
using System.Text;
using System.Threading;
using SharedLibrary.Intelligence.VideoLab;

// ─── Clock abstraction ────────────────────────────────────────────────

/// <summary>
/// Replaces direct <c>DateTime.UtcNow</c> / <c>DateTimeOffset.UtcNow</c>
/// calls. A test or replay harness injects <see cref="FixedClock"/>;
/// production injects <see cref="SystemClock"/>.
/// </summary>
public interface IDeterministicClock
{
    /// <summary>The current wall-clock instant in UTC.</summary>
    DateTimeOffset UtcNow { get; }
}

/// <summary>
/// Wraps <c>DateTimeOffset.UtcNow</c>. The ONLY place in the codebase
/// that is allowed to read the real wall clock once Phase V.2 sweep
/// is complete. Constructor takes no parameters; the implementation
/// is intentionally trivial so the substitution debt is honest.
/// </summary>
public sealed class SystemClock : IDeterministicClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

/// <summary>
/// Returns a caller-pinned instant. Construct with the charter fixture
/// default (<c>2026-05-04T12:00:00Z</c>) for parity with existing
/// test gates, or any specific instant for targeted scenarios.
/// </summary>
public sealed class FixedClock : IDeterministicClock
{
    public static readonly DateTimeOffset CharterFixtureUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private readonly DateTimeOffset _pinned;
    public FixedClock(DateTimeOffset pinned) { _pinned = pinned; }
    public FixedClock() : this(CharterFixtureUtc) { }

    public DateTimeOffset UtcNow => _pinned;
}

// ─── Id allocator abstraction ─────────────────────────────────────────

/// <summary>
/// Replaces direct <c>Guid.NewGuid()</c> calls. Two reference impls:
///   <see cref="SequentialIdAllocator"/>  — replay-deterministic; ids
///                                          are Blake2b-derived from a
///                                          monotonic counter + seed
///   <see cref="RandomIdAllocator"/>      — wraps <c>Guid.NewGuid()</c>;
///                                          intended for the ONE remaining
///                                          production composition root
///                                          once Phase V.2 sweep is done
/// </summary>
public interface IIdAllocator
{
    Guid NewId();
}

/// <summary>
/// Replayable allocator. Given the same constructor <c>seed</c>, emits
/// the same sequence of GUIDs in the same order across processes.
/// Thread-safe via <see cref="Interlocked.Increment(ref long)"/>.
/// </summary>
public sealed class SequentialIdAllocator : IIdAllocator
{
    public const string Ns = "cinema.determinism.id.sequential";

    private readonly byte[] _seedBytes;
    private long _counter;

    public SequentialIdAllocator(string seed)
    {
        if (string.IsNullOrEmpty(seed))
            throw new ArgumentException($"{Ns}|empty-seed", nameof(seed));
        _seedBytes = Encoding.UTF8.GetBytes(seed);
    }

    public Guid NewId()
    {
        var next = Interlocked.Increment(ref _counter);
        Span<byte> material = stackalloc byte[_seedBytes.Length + 8];
        _seedBytes.AsSpan().CopyTo(material);
        BinaryPrimitives.WriteInt64BigEndian(material.Slice(_seedBytes.Length, 8), next);
        var digest = Blake2bHash.Hash(material.ToArray(), digestBytes: 16).Digest;
        return new Guid(digest);
    }
}

/// <summary>
/// Production allocator. Thin wrapper over <c>Guid.NewGuid()</c>. Keeps
/// the substitution debt isolated to ONE class so the Phase V.2 audit
/// can grep for it.
/// </summary>
public sealed class RandomIdAllocator : IIdAllocator
{
    public Guid NewId() => Guid.NewGuid();
}

// ─── Reason helper ────────────────────────────────────────────────────

public static class DeterminismSubstrate
{
    public const string Ns = "cinema.determinism.substrate";
    public static string Reason(string detail) => $"{Ns}|{detail}";
}
