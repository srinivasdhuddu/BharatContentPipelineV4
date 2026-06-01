using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ValidationService.Scoring;

/// <summary>
/// BNOS — shared deterministic-scoring helper for the 6 locked stub scorers.
/// </summary>
/// <remarks>
/// <para>
/// Until real ONNX models are wired in (env-configured model path, follow-up commit),
/// each scorer derives its score from a SHA-256 hash of (scorer-salt + artifact path +
/// reference path + prompt + metadata). This guarantees:
/// </para>
/// <list type="bullet">
///   <item><description>Same input ⇒ byte-identical score (mutation-loop reasoning works).</description></item>
///   <item><description>Different scorers see different scores for the same artifact (per-scorer salt).</description></item>
///   <item><description>Test seams can pin specific (artifact, score) pairs without infra.</description></item>
/// </list>
/// </remarks>
internal static class DeterministicScoreHelper
{
    /// <summary>Returns a stable double in [0, 1] for the given scorer + request.</summary>
    public static double ComputeScore(string scorerSalt, ArtifactScoringRequest req)
    {
        var bytes = Encoding.UTF8.GetBytes(string.Join('|',
            scorerSalt,
            req.ArtifactPath ?? string.Empty,
            req.ReferencePath ?? string.Empty,
            req.PromptText ?? string.Empty,
            req.MetadataJson ?? string.Empty));

        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(bytes, hash);
        // Take the first 8 bytes as an unsigned long, normalise to [0, 1].
        ulong head = BitConverter.ToUInt64(hash[..8]);
        return head / (double)ulong.MaxValue;
    }

    /// <summary>Standard diagnostics JSON for the deterministic stub path.</summary>
    public static string DiagnosticsJson(string scorerName, double score, double threshold)
    {
        var doc = new
        {
            scorer = scorerName,
            score = Math.Round(score, 6, MidpointRounding.ToEven),
            threshold,
            implementation = "deterministic-stub-v1",
            note = "Real ONNX inference wired in via env-configured model path; threshold and contract are frozen."
        };
        return JsonSerializer.Serialize(doc);
    }

    /// <summary>Format an invariant-culture double for reproducible diagnostics.</summary>
    public static string Inv(double v) => v.ToString("R", CultureInfo.InvariantCulture);
}
