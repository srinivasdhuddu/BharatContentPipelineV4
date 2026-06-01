// ALS2-7 — Asset Library Stage-2 · Strict-mode primitive.
//
// Synthetic gate that future librarian / dispatcher call-sites can
// invoke to refuse hand-staged asset paths when the operator opts in
// via env flag `ASSET_LIBRARY_STRICT=1`.
//
// HONEST CALL-OUT (locked into the ALS2-7 commit body):
// ------------------------------------------------------
// This primitive ships standalone.  It is NOT yet wired into
// IGlobalLibrarian.ResolveBatch or any production dispatcher,
// because:
//
//   1. The current GlobalLibrarian (V2) does not have a silent
//      fall-through branch — Blocked / FactoryRefused outcomes
//      already propagate honestly into ResolutionTrace, and
//      DispatcherAssetResolver.Resolve already throws
//      AssetResolutionRefusedException when AllOk=false.
//
//   2. Hand-staged paths (the actual placeholder regression
//      vector) live in dispatcher code outside the librarian:
//      pilot Cinematic3D dispatchers and the FiveTier
//      tests.  Those files are operator-WIP per the ALS2-7 plan and
//      MAY NOT be edited in this phase.
//
// When Tier C C5..C7 (TIER_C_REAL_LOCK_PLAN.md) seal real
// lead/companion mp4s, a follow-up phase will wire
// `AssetLibraryStrictMode.RefuseIfStrict(...)` into the dispatcher
// call-sites that today accept hand-staged paths.  Until that wiring
// lands, parent ASSET_LIBRARY_LOCK_PLAN.md Stage-2 column stays at
// 🟢 gate-sealed (development), NOT 🟢 epic-verified.
//
// Reason-trace Ns="asset.strict.mode" echoed in every refusal.

using System;

namespace AssetIntelligenceService.Services.Resolution;

/// <summary>
/// Pure-static strict-mode contract surface.  Reads the
/// <c>ASSET_LIBRARY_STRICT</c> environment variable on first access
/// and caches the verdict for the process lifetime — strict mode is
/// not meant to flip mid-run, charter rule #11 (deterministic).
/// </summary>
public static class AssetLibraryStrictMode
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "asset.strict.mode";

    /// <summary>Env variable name read by <see cref="IsEnabled"/>.</summary>
    public const string EnvVar = "ASSET_LIBRARY_STRICT";

    private static readonly Lazy<bool> s_enabled = new(ReadEnvOnce, isThreadSafe: true);

    /// <summary>
    /// True when <c>ASSET_LIBRARY_STRICT=1</c> (or "true"/"yes",
    /// case-insensitive) at first access.  Cached for the lifetime
    /// of the process.  Tests use the explicit
    /// <see cref="EvaluateForTesting(string?)"/> seam instead.
    /// </summary>
    public static bool IsEnabled => s_enabled.Value;

    /// <summary>
    /// Refuse a hand-staged asset path when strict mode is on.
    /// In non-strict mode this is a silent no-op (preserves the
    /// pre-Stage-2 behaviour that today's dispatcher tests rely on).
    /// In strict mode it throws <see cref="AssetLibraryStrictModeRefusal"/>
    /// carrying the reason verbatim.
    /// </summary>
    /// <param name="handStagedPath">The path the caller is about to use
    /// without going through <c>IGlobalLibrarian.ResolveBatch</c>.</param>
    /// <param name="callerReason">Free-text reason from the caller for
    /// diagnostics — echoed in the exception message and reason-trace.</param>
    public static void RefuseIfStrict(string handStagedPath, string callerReason)
    {
        if (string.IsNullOrWhiteSpace(handStagedPath))
            throw new ArgumentException($"{Ns}: handStagedPath must not be empty.", nameof(handStagedPath));
        if (string.IsNullOrWhiteSpace(callerReason))
            throw new ArgumentException($"{Ns}: callerReason must not be empty.", nameof(callerReason));

        if (!IsEnabled) return;

        var reason = $"{Ns}: refused hand-staged path '{handStagedPath}' (caller: {callerReason})";
        throw new AssetLibraryStrictModeRefusal(reason, handStagedPath, callerReason);
    }

    /// <summary>
    /// Test seam — evaluate strict-ness against an explicit env value
    /// instead of the cached process-wide flag.  Pure; does not
    /// mutate <see cref="IsEnabled"/>.  Same parsing rule as the
    /// production reader.
    /// </summary>
    public static bool EvaluateForTesting(string? envValue) =>
        ParseEnv(envValue);

    /// <summary>
    /// Test seam — explicit refusal that uses the caller-supplied
    /// strict flag instead of the cached process-wide flag.  Lets
    /// integration tests prove both branches without polluting
    /// process env state.
    /// </summary>
    public static void RefuseIfStrictExplicit(bool strict, string handStagedPath, string callerReason)
    {
        if (string.IsNullOrWhiteSpace(handStagedPath))
            throw new ArgumentException($"{Ns}: handStagedPath must not be empty.", nameof(handStagedPath));
        if (string.IsNullOrWhiteSpace(callerReason))
            throw new ArgumentException($"{Ns}: callerReason must not be empty.", nameof(callerReason));

        if (!strict) return;

        var reason = $"{Ns}: refused hand-staged path '{handStagedPath}' (caller: {callerReason})";
        throw new AssetLibraryStrictModeRefusal(reason, handStagedPath, callerReason);
    }

    private static bool ReadEnvOnce() => ParseEnv(Environment.GetEnvironmentVariable(EnvVar));

    private static bool ParseEnv(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var t = raw.Trim();
        return string.Equals(t, "1", StringComparison.Ordinal)
            || string.Equals(t, "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(t, "yes",  StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Thrown by <see cref="AssetLibraryStrictMode.RefuseIfStrict"/> /
/// <see cref="AssetLibraryStrictMode.RefuseIfStrictExplicit"/> when
/// strict mode is on.  Never caught silently — propagates to the
/// dispatcher / test boundary.
/// </summary>
public sealed class AssetLibraryStrictModeRefusal : Exception
{
    public string HandStagedPath { get; }
    public string CallerReason   { get; }

    public AssetLibraryStrictModeRefusal(string message, string handStagedPath, string callerReason)
        : base(message)
    {
        HandStagedPath = handStagedPath ?? throw new ArgumentNullException(nameof(handStagedPath));
        CallerReason   = callerReason   ?? throw new ArgumentNullException(nameof(callerReason));
    }
}
