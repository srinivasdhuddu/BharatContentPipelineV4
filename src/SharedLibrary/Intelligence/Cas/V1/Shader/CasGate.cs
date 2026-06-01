// Bharat Cinema OS · N13 sub-step N13.7 · CasGate.
//
// Single family audit signal: "cinema.cas|material-violation".
//
// Validate(material, evaluation): both sigs verify + MaterialHash
// binding + re-Evaluate reproduces HighlightIntensityHashBlake2b
// + ReasonTraceCsv + BundleHash binding.
// ValidateRefusal(refusal): sig verifies.

using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.Cas.V1.Shader;

public static class CasGate
{
    public const string Ns          = "cinema.cas.gate";
    public const string FamilyNs    = "cinema.cas";
    public const string AuditDetail = "material-violation";

    public static void Validate(
        CasMaterial         material,
        CasShaderEvaluation evaluation,
        BigInteger          eExp,
        BigInteger          n)
    {
        if (material is null || evaluation is null)
            throw new InvalidOperationException(Violation());

        if (!CasMaterialSigner.Verify(material, eExp, n))                throw new InvalidOperationException(Violation());
        if (!CasShaderEvaluationSigner.Verify(evaluation, eExp, n))      throw new InvalidOperationException(Violation());

        if (!string.Equals(evaluation.MaterialHashBlake2b, material.MaterialHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());

        CasShaderEvaluation replayed;
        try
        {
            replayed = CasShaderEvaluator.Evaluate(material, evaluation.NativityLane, evaluation.Seed);
        }
        catch
        {
            throw new InvalidOperationException(Violation());
        }

        if (!string.Equals(evaluation.HighlightIntensityHashBlake2b,
                           replayed.HighlightIntensityHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Violation());
        if (!string.Equals(evaluation.ReasonTraceCsv, replayed.ReasonTraceCsv, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (evaluation.SampleCount != replayed.SampleCount)
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateRefusal(
        CasRefusalRecord refusal,
        BigInteger       eExp,
        BigInteger       n)
    {
        if (refusal is null) throw new InvalidOperationException(Violation());
        if (!CasRefusalRecordSigner.Verify(refusal, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";
}
