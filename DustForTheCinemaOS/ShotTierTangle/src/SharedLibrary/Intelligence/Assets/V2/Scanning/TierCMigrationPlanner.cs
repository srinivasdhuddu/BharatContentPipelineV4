// AL2 — Tier-C → AL2 migration planner.
//
// Maps the existing Tier-C ledger (docs/TIER_C_ASSET_LEDGER.md JSON block,
// kind ∈ {rig, hdri}, path "tier-c/rigs|hdris/X.{blend|hdr}") onto canonical
// AL1 asset paths under the asset library root.
//
// Default bcp47 mapping (locked):
//   • All Tier-C rigs + HDRIs land under "hi-IN" (Indic baseline for T07
//     Mythology / T08 Kids / T09 Explainer reels).  Drift detector (AL9a)
//     can later propose te-IN / ta-IN / etc. variants from real usage.
//
// Pure-static · stateless · reason-traced Ns="asset.tierc.migration".
// This planner does NOT touch the filesystem — it returns a plan that the
// PS1 wrapper executes.  Tests cover the planning logic.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace SharedLibrary.Intelligence.Assets.V2.Scanning;

/// <summary>One row of the Tier-C ledger (subset of fields we read).</summary>
public sealed record TierCLegacyEntry(
    string Id,
    string Kind,                // "rig" | "hdri"
    string Path,                // "tier-c/rigs/krishna.blend" — relative to ${BHARAT_MEDIA} // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)
    string Status,              // "pinned" | "bootstrap-required"
    string Sha256,              // empty until first stage_assets -RecordSha
    int Revision,
    string? PlaceholderFor);

/// <summary>One planned migration step.</summary>
public sealed record TierCMigrationStep(
    TierCLegacyEntry Source,
    AssetKind3D TargetKind,
    string TargetBcp47,
    string TargetName,
    int TargetRevision,
    string TargetFileName,
    string TargetCanonicalAbsolutePath);

/// <summary>One legacy entry that could not be planned.</summary>
public sealed record TierCMigrationSkip(TierCLegacyEntry Source, string Reason);

/// <summary>Top-level plan returned by <see cref="TierCMigrationPlanner.Plan"/>.</summary>
public sealed record TierCMigrationPlan(
    string AssetLibraryRoot,
    string LegacyMediaRoot,
    string DefaultBcp47,
    IReadOnlyList<TierCMigrationStep> Steps,
    IReadOnlyList<TierCMigrationSkip> Skipped);

/// <summary>Pure-static planner.  Reason-trace Ns="asset.tierc.migration".</summary>
public static class TierCMigrationPlanner
{
    private const string Ns = "asset.tierc.migration";

    /// <summary>Default bcp47 leaf for Tier-C indic baseline assets.</summary>
    public const string DefaultBcp47 = "hi-IN";

    /// <summary>
    /// Build a migration plan for every legacy entry.
    /// Skips entries with bootstrap-required status (no bytes on disk yet)
    /// AND entries whose kind is unmappable.
    /// </summary>
    public static TierCMigrationPlan Plan(
        IReadOnlyList<TierCLegacyEntry> legacy,
        string assetLibraryRoot,
        string legacyMediaRoot,
        string? bcp47Override = null)
    {
        if (legacy is null) throw new ArgumentNullException(nameof(legacy));
        if (string.IsNullOrWhiteSpace(assetLibraryRoot))
            throw new ArgumentException($"{Ns}: assetLibraryRoot is null/whitespace", nameof(assetLibraryRoot));
        if (string.IsNullOrWhiteSpace(legacyMediaRoot))
            throw new ArgumentException($"{Ns}: legacyMediaRoot is null/whitespace", nameof(legacyMediaRoot));

        var bcp47 = bcp47Override ?? DefaultBcp47;
        if (!NativityFamily.NativityFamilyTree.IsKnownBcp47(bcp47))
            throw new ArgumentException($"{Ns}: unknown bcp47 override '{bcp47}'", nameof(bcp47Override));

        var steps   = new List<TierCMigrationStep>();
        var skipped = new List<TierCMigrationSkip>();

        foreach (var src in legacy)
        {
            var kind = MapKind(src.Kind);
            if (kind is null)
            {
                skipped.Add(new TierCMigrationSkip(src, $"{Ns}: unknown legacy kind '{src.Kind}'"));
                continue;
            }
            // Only plan entries that have actual bytes.  Bootstrap-required entries
            // are operator-WIP — migrator passes them to honest documentation, not
            // a copy operation.
            if (string.IsNullOrWhiteSpace(src.Sha256))
            {
                skipped.Add(new TierCMigrationSkip(src,
                    $"{Ns}: bootstrap-required (no sha) — operator must run stage_assets -RecordSha first"));
                continue;
            }

            // path "tier-c/rigs/krishna.blend"  →  fileName "krishna.blend" → name "krishna" // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)
            var fileName = System.IO.Path.GetFileName(src.Path);
            var nameStem = System.IO.Path.GetFileNameWithoutExtension(fileName);
            if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrWhiteSpace(nameStem))
            {
                skipped.Add(new TierCMigrationSkip(src, $"{Ns}: cannot derive fileName/name from path '{src.Path}'"));
                continue;
            }
            // Canonical lowercase-snake.
            nameStem = nameStem.ToLowerInvariant().Replace(' ', '_');

            // Tier-C ledger uses revision=0 for fresh-staged; AL1 path contract requires ≥1.
            var targetRev = Math.Max(1, src.Revision);

            var v = AssetPathContract.ValidateInputs(assetLibraryRoot, bcp47, nameStem, targetRev, fileName);
            if (!v.IsValid)
            {
                skipped.Add(new TierCMigrationSkip(src, v.Reason));
                continue;
            }

            var canonical = AssetPathContract.BuildCanonicalPath(
                assetLibraryRoot, kind.Value, bcp47, nameStem, targetRev, fileName);

            steps.Add(new TierCMigrationStep(
                Source: src,
                TargetKind: kind.Value,
                TargetBcp47: bcp47,
                TargetName: nameStem,
                TargetRevision: targetRev,
                TargetFileName: fileName,
                TargetCanonicalAbsolutePath: canonical));
        }

        // Deterministic sort by (kind, name).
        var sortedSteps = steps
            .OrderBy(s => (int)s.TargetKind)
            .ThenBy(s => s.TargetName, StringComparer.Ordinal)
            .ToList();

        var sortedSkips = skipped
            .OrderBy(s => s.Source.Id, StringComparer.Ordinal)
            .ToList();

        return new TierCMigrationPlan(
            AssetLibraryRoot: assetLibraryRoot,
            LegacyMediaRoot: legacyMediaRoot,
            DefaultBcp47: bcp47,
            Steps: sortedSteps,
            Skipped: sortedSkips);
    }

    /// <summary>
    /// Read the JSON block out of <c>docs/TIER_C_ASSET_LEDGER.md</c>.
    /// Looks for the first ```json fenced block; deserialises the entries array.
    /// </summary>
    public static IReadOnlyList<TierCLegacyEntry> ParseLegacyLedgerMarkdown(string markdown)
    {
        if (markdown is null) throw new ArgumentNullException(nameof(markdown));

        const string OpenFence = "```json";
        const string CloseFence = "```";
        var open = markdown.IndexOf(OpenFence, StringComparison.Ordinal);
        if (open < 0)
            throw new InvalidOperationException($"{Ns}: no ```json fence in markdown");
        var bodyStart = open + OpenFence.Length;
        var close = markdown.IndexOf(CloseFence, bodyStart, StringComparison.Ordinal);
        if (close < 0)
            throw new InvalidOperationException($"{Ns}: unterminated ```json fence");
        var json = markdown.Substring(bodyStart, close - bodyStart);

        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("entries", out var entriesEl) ||
            entriesEl.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{Ns}: missing or non-array 'entries'");

        var result = new List<TierCLegacyEntry>(entriesEl.GetArrayLength());
        foreach (var e in entriesEl.EnumerateArray())
        {
            result.Add(new TierCLegacyEntry(
                Id:             e.GetProperty("id").GetString()       ?? "",
                Kind:           e.GetProperty("kind").GetString()     ?? "",
                Path:           e.GetProperty("path").GetString()     ?? "",
                Status:         e.GetProperty("status").GetString()   ?? "",
                Sha256:         e.TryGetProperty("sha256", out var s) ? (s.GetString() ?? "") : "",
                Revision:       e.TryGetProperty("revision", out var r) ? r.GetInt32() : 0,
                PlaceholderFor: e.TryGetProperty("placeholderFor", out var p) ? p.GetString() : null));
        }
        return result;
    }

    private static AssetKind3D? MapKind(string legacyKind) => legacyKind switch
    {
        "rig"  => AssetKind3D.Rig,
        "hdri" => AssetKind3D.EnvHdri,
        _      => null,
    };
}
