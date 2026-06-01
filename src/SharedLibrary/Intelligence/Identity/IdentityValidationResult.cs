namespace SharedLibrary.Intelligence.Identity;

/// <summary>Verdict returned by <see cref="IIdentityValidator"/>.</summary>
public enum IdentityVerdict
{
    /// <summary>Cosine ≥ accept threshold and all hard checks passed.</summary>
    Accept,

    /// <summary>Inside the regenerate band — caller should retry generation.</summary>
    RegenerateRequested,

    /// <summary>Below the floor — drop the candidate.</summary>
    Reject,
}

/// <summary>Outcome of validating a candidate against a locked anchor identity.</summary>
public sealed record IdentityValidationResult(
    Guid AnchorId,
    float Score,                       // cosine(candidate.FaceEmbedding, anchor.FaceEmbedding) ∈ [-1, 1]
    IdentityVerdict Verdict,
    IReadOnlyList<string> Reasons,
    DateTimeOffset EvaluatedAtUtc);

/// <summary>
/// INTEL.1 — locks the canonical thresholds.  Hard-coded *only* here; every
/// other site reads through the validator so values can never drift.
/// </summary>
public static class IdentityThresholds
{
    /// <summary>Cosine ≥ this → <see cref="IdentityVerdict.Accept"/>.</summary>
    public const float AcceptCosine = 0.95f;

    /// <summary>Cosine in [<see cref="RegenerateFloor"/>, <see cref="AcceptCosine"/>) → regenerate.</summary>
    public const float RegenerateFloor = 0.85f;
}
