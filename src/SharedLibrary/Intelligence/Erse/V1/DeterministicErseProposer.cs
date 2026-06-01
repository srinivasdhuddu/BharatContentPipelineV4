// RCOS-L6 (KAN-352) — Deterministic ERSE proposer.
//
// Pure, stateless static class. Given (jobId, beatIndex, seedHash),
// generates four axis-variant proposals (Pacing / Framing / Silence /
// Scoring) whose variantTag + scoreThousandths are deterministically
// derived from blake2b(seedHash || beatIndex || axisName). The output
// is a signed ErseProposalBundle that mounts the existing E49 signed
// primitive — the bundle verifies under the charter triple (D=2753,
// E=17, N=3233) without any change to ErseSigner.
//
// Reason-trace namespace: cinema.erse.propose (pure axis under E49).

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Erse.V1;

public static class DeterministicErseProposer
{
    public const string Ns = "cinema.erse.propose";

    private static readonly ErseVariantAxis[] CanonicalAxes = new[]
    {
        ErseVariantAxis.Pacing,
        ErseVariantAxis.Framing,
        ErseVariantAxis.Silence,
        ErseVariantAxis.Scoring,
    };

    // Stable per-axis variant tag pool. Selection inside the pool is
    // driven by the per-axis hash so the output is byte-deterministic.
    private static readonly string[] PacingTags  = { "lingering", "brisk", "elastic", "syncopated" };
    private static readonly string[] FramingTags = { "wide-static", "low-tracking", "shoulder-orbit", "close-handheld" };
    private static readonly string[] SilenceTags = { "full-silence", "ambient-bed", "breath-only", "wind-only" };
    private static readonly string[] ScoringTags = { "raga-bhairavi", "tanpura-drone", "kalimba-pulse", "no-score" };

    /// <summary>
    /// Build, sign, and assemble a four-axis <see cref="ErseProposalBundle"/>.
    /// </summary>
    public static ErseProposalBundle BuildAndSign(
        string jobId, int beatIndex, string seedHashBlake2b,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new ArgumentException($"{Ns}: jobId empty", nameof(jobId));
        if (beatIndex < 0) throw new ArgumentOutOfRangeException(nameof(beatIndex), $"{Ns}: beatIndex < 0");
        if (string.IsNullOrWhiteSpace(seedHashBlake2b)) throw new ArgumentException($"{Ns}: seedHash empty", nameof(seedHashBlake2b));

        var builder = ImmutableArray.CreateBuilder<ErseProposal>(CanonicalAxes.Length);
        foreach (var axis in CanonicalAxes)
        {
            (string variantTag, int scoreThousandths) = PerAxisVariant(seedHashBlake2b, beatIndex, axis);
            var assembled = ErseProposalSigner.Assemble(
                beatIndex: beatIndex,
                axis: axis,
                variantTag: variantTag,
                seedHash: seedHashBlake2b,
                scoreThousandths: scoreThousandths);
            var signed = ErseProposalSigner.Sign(assembled, d, eExp, n);
            builder.Add(signed);
        }
        var proposals = builder.ToImmutable();

        var bundle = ErseProposalBundleSigner.Assemble(jobId, beatIndex, proposals, eExp, n);
        return ErseProposalBundleSigner.Sign(bundle, d, eExp, n);
    }

    private static (string variantTag, int scoreThousandths) PerAxisVariant(
        string seedHash, int beatIndex, ErseVariantAxis axis)
    {
        // Hash material: stable, canonical, no clock, no randomness.
        var material = Encoding.UTF8.GetBytes(
            $"{Ns}|{seedHash}|{beatIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)}|{axis}");
        var h = Blake2bHash.Hash(material, 32);

        string[] pool = axis switch
        {
            ErseVariantAxis.Pacing  => PacingTags,
            ErseVariantAxis.Framing => FramingTags,
            ErseVariantAxis.Silence => SilenceTags,
            ErseVariantAxis.Scoring => ScoringTags,
            _ => throw new InvalidOperationException($"{Ns}: unknown axis {axis}"),
        };

        // First byte selects tag inside the 4-tag pool.
        int idx = h.Digest[0] % pool.Length;
        string tag = pool[idx];

        // Next two bytes form a uniform-ish score in [0, 1000].
        int raw = ((h.Digest[1] << 8) | h.Digest[2]);
        int score = (raw * 1000) / 0xFFFF; // 0..1000, deterministic.
        if (score < 0) score = 0;
        if (score > 1000) score = 1000;
        return (tag, score);
    }
}
