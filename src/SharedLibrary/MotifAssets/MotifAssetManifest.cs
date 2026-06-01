// P1.10 — Manifest entry + container for the real motif audio library.
// Pairs each owned symbolic MotifId (from CinemaOS.Music.MotifLibrary.
// Default()) with a real audio file on disk + provenance metadata
// (hash, duration, license). Reason-trace Ns: cinema.prelaunch.motif-library.

using System;
using System.Collections.Generic;

namespace SharedLibrary.MotifAssets;

/// <summary>
/// P1.10 — One real audio motif asset. Pairs an owned symbolic
/// <c>MotifId</c> (see <c>CinemaOS.Music.MotifLibrary.Default()</c>)
/// with a real audio file + provenance metadata.
/// </summary>
public sealed record MotifAssetEntry(
    string MotifId,
    string RelativePath,
    string Blake2bHashHex,
    double DurationSeconds,
    double MeasuredBpm,
    string LicenseTag);

/// <summary>
/// P1.10 — Container for the real motif audio library. The 8 owned
/// motif ids from <c>MotifLibrary.Default()</c> are pinned via
/// <see cref="CanonicalMotifIds"/>; the prod resolver enforces that
/// every id is mapped.
/// </summary>
public sealed record MotifAssetManifest(
    string Version,
    string GeneratedAtUtcIso,
    IReadOnlyList<MotifAssetEntry> Entries)
{
    public const string SchemaTag = "cinema.bgm.motif-manifest.v1";

    /// <summary>
    /// Pinned set of owned motif ids (mirrors
    /// <c>CinemaOS.Music.MotifLibrary.Default()</c>). Any prod manifest
    /// MUST contain a real audio asset per id.
    /// </summary>
    public static readonly IReadOnlyList<string> CanonicalMotifIds = new[]
    {
        "anger.brass",
        "calm.river",
        "fear.tremor",
        "grief.still",
        "hope.dawn",
        "joy.bound",
        "tension.coil",
        "wonder.arc",
    };
}
