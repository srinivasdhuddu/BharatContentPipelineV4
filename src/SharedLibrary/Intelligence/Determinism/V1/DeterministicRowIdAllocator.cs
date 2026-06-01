// Bharat Cinema OS — N31 Wave N31.2 — Deterministic RowId Allocator.
//
// Purpose
// -------
// Phase-V Cat-B determinism remediation. Replaces `Guid.NewGuid()` row-id
// allocations inside IntelSeed composers (T7/T8/T9/T14 + future stories)
// with a deterministic content-derived allocator.
//
// Charter Rule 4 ("all randomness through SeedService") was nominally
// violated by the existing IntelSeed composers, which used `Guid.NewGuid()`
// for `AssetPriorityNode.RowId`, `DecisionTrainingExample.RowId`, and
// `LabFeedbackEvent.RowId`. The drift was OBSERVATIONAL — the rendered film
// bytes are unaffected because the row content (face embedding, body
// proportions, costume profile, training labels, etc.) is fully deterministic
// via `IntelSeedData.SyntheticEmbedding(seed:N, dim:K)`. However, the RowIds
// themselves were non-deterministic, breaking byte-identical replay of
// signed seed bundles.
//
// This allocator closes the gap: same (scope, key) → byte-identical Guid
// across re-runs, machines, and processes.
//
// Design
// ------
// - Pure-static. No state. No I/O. No randomness.
// - `Derive(scope, key)`: Blake2b-256(scope || '|' || key) → first 16 bytes
//   reshaped into a Guid via `new Guid(ReadOnlySpan<byte>)`.
// - Scope MUST identify the producing story + collection (e.g.
//   "t8/asset", "t8/training", "t8/feedback"). Key MUST uniquely identify
//   the row within that scope (e.g. asset key, decision-head + scene
//   ordinal, feedback ordinal).
//
// Ns: cinema.determinism.rowid

using System;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Determinism.V1;

public static class DeterministicRowIdAllocator
{
    public const string Ns = "cinema.determinism.rowid";

    /// <summary>
    /// Derive a deterministic Guid from a (scope, key) pair. Same inputs
    /// always produce the same Guid across re-runs, machines, processes.
    /// </summary>
    /// <param name="scope">
    /// Stable scope identifier (e.g. "t8/asset", "t8/training", "t8/feedback").
    /// Must not be null/empty.
    /// </param>
    /// <param name="key">
    /// Row-unique key within the scope. Must not be null/empty.
    /// </param>
    /// <returns>Deterministic Guid (first 16 bytes of Blake2b-256(scope|key)).</returns>
    public static Guid Derive(string scope, string key)
    {
        if (string.IsNullOrEmpty(scope))
            throw new ArgumentException($"{Ns}:scope-required", nameof(scope));
        if (string.IsNullOrEmpty(key))
            throw new ArgumentException($"{Ns}:key-required", nameof(key));

        var input = System.Text.Encoding.UTF8.GetBytes(scope + "|" + key);
        var digest = Blake2bHash.Hash(input, 32).Digest;
        return new Guid(digest.AsSpan(0, 16));
    }
}
