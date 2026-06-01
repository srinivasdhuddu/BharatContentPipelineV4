namespace SharedLibrary.Intelligence.Identity;

/// <summary>
/// INTEL.1 — character-identity validator contract.  Real CLIP-embedding
/// implementation lands at AI.x; until then, <see cref="CosineIdentityValidator"/>
/// runs on pre-computed embeddings supplied by callers.
/// </summary>
public interface IIdentityValidator
{
    /// <summary>Validates a candidate identity (typically freshly generated)
    /// against a locked anchor.</summary>
    IdentityValidationResult Validate(CharacterIdentity candidate, CharacterIdentity anchor);
}

/// <summary>
/// Default validator — computes cosine similarity over <see cref="CharacterIdentity.FaceEmbedding"/>
/// and applies the locked thresholds in <see cref="IdentityThresholds"/>.
/// </summary>
public sealed class CosineIdentityValidator : IIdentityValidator
{
    public IdentityValidationResult Validate(CharacterIdentity candidate, CharacterIdentity anchor)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(anchor);

        var reasons = new List<string>();

        if (candidate.FaceEmbedding.Length != anchor.FaceEmbedding.Length)
        {
            reasons.Add($"embedding-dim mismatch ({candidate.FaceEmbedding.Length} vs {anchor.FaceEmbedding.Length})");
            return new IdentityValidationResult(anchor.Id, 0f, IdentityVerdict.Reject, reasons, DateTimeOffset.UtcNow);
        }
        if (!string.Equals(candidate.CharacterName, anchor.CharacterName, StringComparison.OrdinalIgnoreCase))
        {
            reasons.Add($"name mismatch ({candidate.CharacterName} vs {anchor.CharacterName})");
            return new IdentityValidationResult(anchor.Id, 0f, IdentityVerdict.Reject, reasons, DateTimeOffset.UtcNow);
        }

        var score = Cosine(candidate.FaceEmbedding, anchor.FaceEmbedding);

        var verdict = score switch
        {
            >= IdentityThresholds.AcceptCosine                                       => IdentityVerdict.Accept,
            >= IdentityThresholds.RegenerateFloor                                    => IdentityVerdict.RegenerateRequested,
            _                                                                        => IdentityVerdict.Reject,
        };

        reasons.Add($"cosine={score:0.0000} threshold-accept={IdentityThresholds.AcceptCosine} regen-floor={IdentityThresholds.RegenerateFloor}");

        // Style-hash equality bumps an otherwise-borderline candidate up to Accept.
        if (verdict == IdentityVerdict.RegenerateRequested
            && string.Equals(candidate.StyleHash, anchor.StyleHash, StringComparison.Ordinal))
        {
            reasons.Add("style-hash exact match → upgrade RegenerateRequested → Accept");
            verdict = IdentityVerdict.Accept;
        }

        return new IdentityValidationResult(anchor.Id, score, verdict, reasons, DateTimeOffset.UtcNow);
    }

    private static float Cosine(float[] a, float[] b)
    {
        double dot = 0, na = 0, nb = 0;
        for (int i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            na += a[i] * a[i];
            nb += b[i] * b[i];
        }
        var denom = Math.Sqrt(na) * Math.Sqrt(nb);
        return denom < 1e-9 ? 0f : (float)(dot / denom);
    }
}
