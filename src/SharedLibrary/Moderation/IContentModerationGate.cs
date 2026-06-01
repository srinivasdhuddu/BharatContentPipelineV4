// P1.8 — IContentModerationGate. Single-purpose safety surface that
// wraps the existing IContentReviewService to expose ONLY the
// allow/block verdict and, on block, a signed receipt.
//
// Reason-trace Ns: cinema.prelaunch.moderation.
//
// Why a separate interface (and not reuse IContentReviewService
// directly)?
//   * IContentReviewService conflates policy / SEO / spam / safety
//     into one verdict. Storage-write callers don't need the SEO
//     warnings; they need a hard yes/no.
//   * The signed receipt is per-moderation, not per-review.
//   * Pre-storage callsites (UploadStageExecutor) get a narrower
//     contract: ask the gate, persist the receipt on block.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Enums;
using SharedLibrary.Receipts;

namespace SharedLibrary.Moderation;

/// <summary>P1.8 — verdict surface for the moderation gate.</summary>
public enum ModerationDecision
{
    Allowed = 0,
    Blocked = 1,
}

/// <summary>P1.8 — request payload for the moderation gate.</summary>
public sealed record ModerationGateRequest(
    Guid     JobId,
    Guid     LanguageJobId,
    Language Language,
    string   Title,
    string   Description,
    string   NarrationText);

/// <summary>
/// P1.8 — gate verdict. When <see cref="Decision"/> is
/// <see cref="ModerationDecision.Blocked"/>, <see cref="Receipt"/> is
/// the signed <see cref="ModerationRejectReceipt"/>. When
/// <see cref="ModerationDecision.Allowed"/>, <see cref="Receipt"/> is
/// <c>null</c>.
/// </summary>
public sealed record ModerationGateVerdict(
    ModerationDecision        Decision,
    string                    Reason,
    IReadOnlyList<string>     MatchedPatterns,
    ModerationRejectReceipt?  Receipt)
{
    public bool IsAllowed => Decision == ModerationDecision.Allowed;
    public bool IsBlocked => Decision == ModerationDecision.Blocked;
}

/// <summary>
/// P1.8 — content moderation gate. Production OneVideo pipeline calls
/// <see cref="EvaluateAsync"/> BEFORE any storage write / upload step.
/// </summary>
public interface IContentModerationGate
{
    /// <summary>Reason-trace namespace for the gate.</summary>
    public const string Ns = "cinema.prelaunch.moderation";

    /// <summary>Evaluate content for moderation. Pure read; no DB writes.</summary>
    Task<ModerationGateVerdict> EvaluateAsync(
        ModerationGateRequest request,
        CancellationToken     ct = default);
}
