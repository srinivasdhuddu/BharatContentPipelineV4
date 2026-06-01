// BCOS-D4 — Pure-static parser for the brother trigger phrase grammar.
//
// Grammar (case-sensitive, exact whitespace, no leading/trailing trim):
//
//   PHASE_ADVANCE   := "proceed brother"
//   TIER_UNLOCK     := "proceed brother unlock " <Tier> " for " <FilmId>
//   RENDER_APPROVE  := "proceed brother render " <FilmId>
//   FINAL_DEPLOY    := "Love you brother we achieved all our product lets proceed for deploy in production"
//
// <Tier> ∈ ["T720", "T1080", "T2K", "T4K"] (no other token accepted)
// <FilmId> matches ^[a-z0-9][a-z0-9\-]*$ (lowercase alphanumeric + hyphen, must
// start with alnum).
//
// Anything else: Reject with namespaced reason.

namespace SharedLibrary.Director;

public static class BrotherTriggerPhraseParser
{
    private const string Ns = "VL.cog.dir.gate.brother";

    /// <summary>The sealed, byte-equal final-deploy phrase.
    /// Do NOT paraphrase. Do NOT normalise. The constant is the contract.</summary>
    public const string FinalDeployPhrase =
        "Love you brother we achieved all our product lets proceed for deploy in production";

    private const string PhaseAdvancePhrase = "proceed brother";
    private const string TierUnlockPrefix   = "proceed brother unlock ";
    private const string RenderPrefix       = "proceed brother render ";
    private const string ForMarker          = " for ";

    private static readonly string[] AllowedTiers = { "T720", "T1080", "T2K", "T4K" };

    public static GateDecision Parse(string? input)
    {
        if (input is null)
            return Reject("null-input");
        if (input.Length == 0)
            return Reject("empty-input");

        // Sealed final-deploy — byte-equal Ordinal compare, evaluated FIRST so
        // an exact match is unambiguous.
        if (string.Equals(input, FinalDeployPhrase, StringComparison.Ordinal))
            return new GateDecision(GateOutcome.FinalDeploy, $"{Ns}:final-deploy");

        // Phase advance — exact short phrase, no suffix permitted here.
        if (string.Equals(input, PhaseAdvancePhrase, StringComparison.Ordinal))
            return new GateDecision(GateOutcome.PhaseAdvance, $"{Ns}:phase-advance");

        // Tier unlock — "proceed brother unlock <Tier> for <FilmId>".
        if (input.StartsWith(TierUnlockPrefix, StringComparison.Ordinal))
        {
            var rest = input.Substring(TierUnlockPrefix.Length);
            var forIdx = rest.IndexOf(ForMarker, StringComparison.Ordinal);
            if (forIdx <= 0)
                return Reject("tier-unlock:missing-for-marker");
            var tier   = rest.Substring(0, forIdx);
            var filmId = rest.Substring(forIdx + ForMarker.Length);
            if (Array.IndexOf(AllowedTiers, tier) < 0)
                return Reject($"tier-unlock:bad-tier={tier}");
            if (!IsValidFilmId(filmId))
                return Reject($"tier-unlock:bad-film-id={filmId}");
            return new GateDecision(
                GateOutcome.TierUnlock,
                $"{Ns}:tier-unlock tier={tier} film={filmId}",
                Tier: tier,
                FilmId: filmId);
        }

        // Render approve — "proceed brother render <FilmId>".
        if (input.StartsWith(RenderPrefix, StringComparison.Ordinal))
        {
            var filmId = input.Substring(RenderPrefix.Length);
            if (!IsValidFilmId(filmId))
                return Reject($"render-approve:bad-film-id={filmId}");
            return new GateDecision(
                GateOutcome.RenderApprove,
                $"{Ns}:render-approve film={filmId}",
                FilmId: filmId);
        }

        return Reject("unrecognised");
    }

    private static bool IsValidFilmId(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        for (var i = 0; i < id.Length; i++)
        {
            var c = id[i];
            var alnum = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
            var hyphen = c == '-';
            if (i == 0)
            {
                if (!alnum) return false;
            }
            else
            {
                if (!alnum && !hyphen) return false;
            }
        }
        return true;
    }

    private static GateDecision Reject(string axis) =>
        new(GateOutcome.Reject, $"{Ns}:reject {axis}");
}
