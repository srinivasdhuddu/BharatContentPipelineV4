// Bharat Cinema OS · N6 sub-step N6.6 · BseConductorGate.
//
// Single audit signal: "cinema.bse.conductor|score-violation".
//
// Contract rules (all must hold):
//   (a) grammar signature verifies.
//   (b) taste   signature verifies.
//   (c) bundle  signature verifies.
//   (d) bundle.GrammarHashBlake2b   == grammar.GrammarHashBlake2b.
//   (e) bundle.TasteHashBlake2b     == taste.TasteHashBlake2b.
//   (f) bundle.AttentionHashBlake2b == provided attentionHash.
//   (g) bundle.BeatsHashBlake2b     == provided beatsHash.
//   (h) bundle.DominantRasa == argmax(taste.RasaWeightsCsv).
//   (i) bundle.RagaUsed     == grammar.primary-for(DominantRasa).
//   (j) every parsed beat tick has a ScoreEvent with that exact
//       StartTickMilli, Role="vadi", and Semitone==grammar.VadiSemi.

using System;
using System.Numerics;
using SharedLibrary.Intelligence.Aad.V1.Director;

namespace SharedLibrary.Intelligence.Bse.V1.Conductor;

public static class BseConductorGate
{
    public const string Ns          = "cinema.bse.conductor.gate";
    public const string FamilyNs    = "cinema.bse.conductor";
    public const string AuditDetail = "score-violation";

    public static void Validate(
        RasaRagaGrammar  grammar,
        AadTasteVector   taste,
        string           attentionHashBlake2b,
        string           beatTicksMilliCsv,
        string           beatsHashBlake2b,
        BseScoreBundle   bundle,
        BigInteger       eExp,
        BigInteger       n)
    {
        if (grammar is null || taste is null || bundle is null)
            throw new InvalidOperationException(ScoreViolation());

        if (!RasaRagaGrammarSigner.Verify(grammar, eExp, n))
            throw new InvalidOperationException(ScoreViolation());
        if (!AadTasteVectorSigner.Verify(taste, eExp, n))
            throw new InvalidOperationException(ScoreViolation());
        if (!BseScoreBundleSigner.Verify(bundle, eExp, n))
            throw new InvalidOperationException(ScoreViolation());

        if (!string.Equals(bundle.GrammarHashBlake2b, grammar.GrammarHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(ScoreViolation());
        if (!string.Equals(bundle.TasteHashBlake2b, taste.TasteHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(ScoreViolation());
        if (!string.Equals(bundle.AttentionHashBlake2b, attentionHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(ScoreViolation());
        if (!string.Equals(bundle.BeatsHashBlake2b, beatsHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(ScoreViolation());

        var dominant = BseConductor.ArgmaxRasa(taste.RasaWeightsCsv);
        if (!string.Equals(bundle.DominantRasa, dominant, StringComparison.Ordinal))
            throw new InvalidOperationException(ScoreViolation());

        if (!RasaRagaGrammarSigner.TryLookup(grammar, dominant, out var entry))
            throw new InvalidOperationException(ScoreViolation());
        if (!string.Equals(bundle.RagaUsed, entry.Raga, StringComparison.Ordinal))
            throw new InvalidOperationException(ScoreViolation());
        if (!string.Equals(bundle.TalaUsed, entry.Tala, StringComparison.Ordinal))
            throw new InvalidOperationException(ScoreViolation());

        // Parse events for beat-alignment check.
        if (!BseScoreBundleSigner.TryParseEvents(bundle.ScoreEventsCanonicalCsv, out var events))
            throw new InvalidOperationException(ScoreViolation());

        var beatTicks = BseConductor.ParseBeatTicks(beatTicksMilliCsv);
        foreach (var beatTick in beatTicks)
        {
            var found = false;
            for (var i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.StartTickMilli == beatTick &&
                    ev.Role == BseScoreBundleSigner.RoleVadi &&
                    ev.Semitone == entry.VadiSemi)
                {
                    found = true;
                    break;
                }
            }
            if (!found) throw new InvalidOperationException(ScoreViolation());
        }
    }

    private static string ScoreViolation() => $"{FamilyNs}|{AuditDetail}";

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
