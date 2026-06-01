// P1.10 — Stub resolver for Development. Returns no entries so every
// canonical motif id is reported as "missing" — honest signal that
// the real audio library is musician-deliverable + not yet wired.
// Reason-trace Ns: cinema.prelaunch.motif-library.

using System.Collections.Generic;

namespace SharedLibrary.MotifAssets;

/// <summary>
/// P1.10 — Development binding for <see cref="IMotifAssetResolver"/>.
/// Empty by design: surfaces the gap so charter lint / tests can
/// assert that prod must be wired before deploy.
/// </summary>
public sealed class StubMotifAssetResolver : IMotifAssetResolver
{
    public const string SourceTag = "stub";

    public MotifAssetEntry? TryResolve(string motifId) => null;

    public IReadOnlyList<string> ListMissing()
        => MotifAssetManifest.CanonicalMotifIds;
}
