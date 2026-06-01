// INTEL.1 — Character Identity System (gap 1).
// Locks every recurring character to a 4-axis fingerprint so a given
// lead character stays consistent across jobs, scenes, and render modes.
//
// Concrete identity-validation execution lives at AI.x (CLIP embedding
// service); this file owns the contract + the cosine-based default validator
// so HARNESS S07_Adaptive can verify the dummy-seed identities round-trip.

namespace SharedLibrary.Intelligence.Identity;

/// <summary>
/// Canonical fingerprint of a recurring character.  Persisted to
/// <c>intel.CharacterIdentities</c>.  All four axes are required — partial
/// identities are illegal (validator rejects).
/// </summary>
public sealed record CharacterIdentity
{
    public Guid Id { get; init; }
    public required string CharacterName { get; init; }       // e.g. "Hero"

    /// <summary>384-d CLIP vector of the locked reference image.</summary>
    public required float[] FaceEmbedding { get; init; }

    /// <summary>
    /// 8-tuple of body-proportion ratios in head-units (locked Vitruvian
    /// schema — see docs/identity-system.md §3).
    /// </summary>
    public required float[] BodyProportions { get; init; }

    /// <summary>Free-text descriptor + ≤ 5 hex codes (e.g. "yellow silk dhoti, feather plume; #FFD700, #1E90FF").</summary>
    public required string CostumeProfile { get; init; }

    /// <summary>SHA-256 of the canonical reference image bytes.</summary>
    public required string StyleHash { get; init; }

    public DateTimeOffset LockedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public int SchemaVersion { get; init; } = 1;
}
