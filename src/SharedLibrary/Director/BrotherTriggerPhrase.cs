// BCOS-D4 — Brother trigger phrase grammar.
//
// The single gate primitive Bharat Cinema OS commits flow through. Recognises
// the four locked trigger families and the SEALED byte-equal final-deploy
// phrase. Pure-static, exact-match, case-sensitive, no whitespace trimming,
// no env override, no surrogate paths.
//
// Reason-trace namespace: VL.cog.dir.gate.brother
//
// Final deploy phrase is sealed:
//   "Love you brother we achieved all our product lets proceed for deploy in production"
// — byte-equal. Any deviation (trailing whitespace, case change, smart-quote
//   substitution, em-dash) MUST yield Reject.

namespace SharedLibrary.Director;

/// <summary>Outcome of attempting to gate on a brother trigger phrase.</summary>
public enum GateOutcome
{
    Reject = 0,
    PhaseAdvance = 1,
    TierUnlock = 2,
    RenderApprove = 3,
    FinalDeploy = 4
}

/// <summary>One gate decision. <c>Reason</c> is always namespace-prefixed.</summary>
public sealed record GateDecision(
    GateOutcome Outcome,
    string Reason,
    string? Tier = null,
    string? FilmId = null
);
