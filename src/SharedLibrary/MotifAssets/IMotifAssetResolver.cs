// P1.10 — Resolver surface for the real motif audio library. Maps a
// symbolic MotifId (from CinemaOS.Music.MotifLibrary.Default()) to a
// real on-disk audio asset. Pure read; no playback responsibilities.
// Reason-trace Ns: cinema.prelaunch.motif-library.

using System.Collections.Generic;

namespace SharedLibrary.MotifAssets;

/// <summary>
/// P1.10 — Read-only resolver for the real motif audio library.
/// Pure projection from MotifId → <see cref="MotifAssetEntry"/>.
/// Playback / mixing is downstream (BgmService / VideoLabService).
/// </summary>
public interface IMotifAssetResolver
{
    public const string Ns = "cinema.prelaunch.motif-library";

    /// <summary>
    /// Resolve a single motif. Returns <c>null</c> if the id has no
    /// real audio asset wired yet.
    /// </summary>
    MotifAssetEntry? TryResolve(string motifId);

    /// <summary>
    /// List every canonical MotifId from
    /// <see cref="MotifAssetManifest.CanonicalMotifIds"/> that does
    /// NOT yet have a real audio asset wired.
    /// </summary>
    IReadOnlyList<string> ListMissing();

    /// <summary>Whether every canonical motif id has a real asset.</summary>
    bool IsComplete => ListMissing().Count == 0;
}
