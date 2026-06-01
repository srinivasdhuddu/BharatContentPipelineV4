// P1.8 — ContentModerationGate. Pure pre-storage moderation gate that
// performs its OWN keyword scan (deterministic) and, on block, signs a
// ModerationRejectReceipt with the IKeyProvider-supplied RSA triple.
//
// Why a self-contained scan instead of round-tripping
// IContentReviewService.ReviewContentAsync?
//   * IContentReviewService conflates policy/SEO/spam/safety and lives
//     inside OrchestratorService — calling it forms a SharedLibrary -->
//     OrchestratorService back-edge. The gate stays in SharedLibrary.
//   * The audit-honest finding is that the existing safety check is a
//     fixed keyword list (`hate speech`, `violence`, etc.). The gate
//     uses the SAME canonical list so behaviour is preserved.
//
// Reason-trace Ns: cinema.prelaunch.moderation.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Receipts;
using SharedLibrary.Security;

namespace SharedLibrary.Moderation;

/// <summary>P1.8 — concrete moderation gate.</summary>
public sealed class ContentModerationGate : IContentModerationGate
{
    public const string Ns = IContentModerationGate.Ns;

    /// <summary>
    /// Canonical prohibited-content keyword list. Pinned for replay.
    /// Mirrors <c>OrchestratorService.Services.ContentReviewService
    /// .CheckContentSafetyAsync</c>'s pattern list verbatim — keeping
    /// gate behaviour bit-identical to the legacy safety check.
    /// </summary>
    public static readonly IReadOnlyList<string> ProhibitedPatterns = new[]
    {
        "hate speech",
        "violence",
        "graphic content",
        "self-harm",
        "illegal activities",
        "dangerous challenges",
    };

    private readonly IKeyProvider _keys;
    private readonly TimeProvider _clock;

    public ContentModerationGate(IKeyProvider keys, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(keys);
        _keys  = keys;
        _clock = clock ?? TimeProvider.System;
    }

    public Task<ModerationGateVerdict> EvaluateAsync(
        ModerationGateRequest request,
        CancellationToken     ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var combined = ($"{request.Title} {request.Description} {request.NarrationText}")
                       .ToLowerInvariant();

        var matched = ProhibitedPatterns
            .Where(p => combined.Contains(p, StringComparison.Ordinal))
            .ToArray();

        if (matched.Length == 0)
        {
            return Task.FromResult(new ModerationGateVerdict(
                Decision:        ModerationDecision.Allowed,
                Reason:          $"{Ns}|allowed|no-prohibited-patterns",
                MatchedPatterns: Array.Empty<string>(),
                Receipt:         null));
        }

        var keys = _keys.GetReceiptSigningKeys();
        var nowUtcIso = _clock.GetUtcNow().UtcDateTime
                              .ToString("O", System.Globalization.CultureInfo.InvariantCulture);

        var draft = new ModerationRejectReceipt(
            Schema:             ModerationRejectReceipt.SchemaTag,
            JobId:              request.JobId.ToString("D"),
            LanguageJobId:      request.LanguageJobId.ToString("D"),
            Language:           request.Language.ToString(),
            Reason:             $"{Ns}|blocked|prohibited-pattern-matched",
            MatchedPatterns:    matched,
            EvaluatedAtUtcIso:  nowUtcIso,
            ContentHashBlake2b: string.Empty,
            SignatureHex:       string.Empty);

        var signed = ModerationRejectReceiptSigner.Sign(draft, keys.D, keys.E, keys.N);

        return Task.FromResult(new ModerationGateVerdict(
            Decision:        ModerationDecision.Blocked,
            Reason:          $"{Ns}|blocked|" + string.Join(",", matched),
            MatchedPatterns: matched,
            Receipt:         signed));
    }
}
