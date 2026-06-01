// Bharat Cinema OS · E6.A2 — Asset dedup verdict.

namespace SharedLibrary.Intelligence.Assets.V2.Dedup;

/// <summary>
/// Outcome of <see cref="AssetDedupAuditor.Audit"/>.
/// </summary>
public sealed record AssetDedupVerdict(string Verdict, string Key, string Reason)
{
    /// <summary>Incoming key already present with identical sha — safe reuse.</summary>
    public const string VerdictReuse = "Reuse";

    /// <summary>Incoming key not present — new asset, register it.</summary>
    public const string VerdictNewAsset = "NewAsset";

    /// <summary>
    /// Same key appears twice in the existing registry with different
    /// shas — this should be impossible by construction and signals a
    /// registry corruption.
    /// </summary>
    public const string VerdictCollision = "Collision";
}
