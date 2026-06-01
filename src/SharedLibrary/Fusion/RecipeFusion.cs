using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using SharedLibrary.Cognitive;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Fusion;

/// <summary>
/// LEVEL3 Phase 13 — pure, stateless recipe-fusion primitive.
///
/// Combines a deterministic baseline recipe hash with an optional
/// cognitive proposal (<see cref="IntentDelta"/> +
/// <see cref="AdaptiveAction"/>). The deterministic baseline is the
/// SOURCE OF TRUTH; fusion can only NUDGE within
/// <see cref="IntentDelta.MaxAbsDelta"/>.
///
/// Identity contract: <c>Apply(baselineHash, null, null) == baselineHash</c>
/// byte-for-byte. <c>Apply(baselineHash, IntentDelta.Identity, null)</c>
/// also collapses to the baseline so callers don't have to special-case
/// the no-op proposal.
///
/// Reason-trace: every nudge entry's <c>Axis</c> string is namespaced
/// <c>VL.fuse.recipe.&lt;axis&gt;</c> so the determinism contract holds
/// end-to-end.
/// </summary>
public sealed record FusionTraceEntry(string Axis, double OldValue, double NewValue, string Reason);

public sealed record FusedRecipe(
    string FusedRecipeHash,
    IReadOnlyList<FusionTraceEntry> Trace,
    bool IsIdentity);

public static class RecipeFusion
{
    private const string Ns = "VL.fuse.recipe";

    private static readonly IReadOnlyList<FusionTraceEntry> EmptyTrace =
        Array.Empty<FusionTraceEntry>();

    /// <summary>
    /// Apply an optional cognitive proposal on top of a deterministic
    /// baseline recipe hash.
    /// </summary>
    public static FusedRecipe Apply(
        string baselineRecipeHash,
        IntentDelta? delta,
        AdaptiveAction? action)
    {
        if (string.IsNullOrEmpty(baselineRecipeHash))
            throw new ArgumentException("baselineRecipeHash required", nameof(baselineRecipeHash));

        var clamped = delta?.Validated();
        bool deltaIdentity = clamped is null || clamped.IsIdentity;
        bool actionIdentity = action is null || action == AdaptiveAction.Hold;

        if (deltaIdentity && actionIdentity)
        {
            return new FusedRecipe(
                FusedRecipeHash: baselineRecipeHash,
                Trace:           EmptyTrace,
                IsIdentity:      true);
        }

        var trace = new List<FusionTraceEntry>(4);
        if (clamped is not null && clamped.PaceDelta != 0.0)
            trace.Add(new FusionTraceEntry($"{Ns}.pace",
                OldValue: 0.0, NewValue: clamped.PaceDelta,
                Reason:   $"{Ns}.pace nudge={clamped.PaceDelta.ToString("0.000", CultureInfo.InvariantCulture)}"));
        if (clamped is not null && clamped.ToneDelta != 0.0)
            trace.Add(new FusionTraceEntry($"{Ns}.tone",
                OldValue: 0.0, NewValue: clamped.ToneDelta,
                Reason:   $"{Ns}.tone nudge={clamped.ToneDelta.ToString("0.000", CultureInfo.InvariantCulture)}"));
        if (clamped is not null && clamped.EnergyDelta != 0.0)
            trace.Add(new FusionTraceEntry($"{Ns}.energy",
                OldValue: 0.0, NewValue: clamped.EnergyDelta,
                Reason:   $"{Ns}.energy nudge={clamped.EnergyDelta.ToString("0.000", CultureInfo.InvariantCulture)}"));
        if (action is not null && action != AdaptiveAction.Hold)
            trace.Add(new FusionTraceEntry($"{Ns}.action",
                OldValue: 0.0, NewValue: (int)action.Value,
                Reason:   $"{Ns}.action={action.Value}"));

        var fusedHash = ComputeFusedHash(baselineRecipeHash, clamped, action);
        return new FusedRecipe(
            FusedRecipeHash: fusedHash,
            Trace:           trace,
            IsIdentity:      false);
    }

    private static string ComputeFusedHash(
        string baselineRecipeHash,
        IntentDelta? clamped,
        AdaptiveAction? action)
    {
        // Canonical sorted JSON keeps the fused hash determinism-stable.
        var ordered = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["action"]   = action?.ToString() ?? "Hold",
            ["baseline"] = baselineRecipeHash,
            ["energy"]   = (clamped?.EnergyDelta ?? 0.0).ToString("R", CultureInfo.InvariantCulture),
            ["pace"]     = (clamped?.PaceDelta   ?? 0.0).ToString("R", CultureInfo.InvariantCulture),
            ["tone"]     = (clamped?.ToneDelta   ?? 0.0).ToString("R", CultureInfo.InvariantCulture),
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(ordered);
        var digest = Blake2bHash.Hash(bytes, 32).Digest;
        var sb = new StringBuilder(digest.Length * 2);
        foreach (var b in digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}
