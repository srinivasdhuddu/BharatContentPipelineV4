// Bharat Cinema OS · N16 sub-step N16.7 · CclVerifier.
//
// Pure-static. Per-axis deterministic scalar-delta verifier.
// NO learned weights, NO LLM, NO decode — caller supplies
// signed Declaration + signed Observation per (sample, axis).
// Verdicts ordered by (SampleIndex asc, Axis ordinal asc).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SharedLibrary.Intelligence.Ccl.V1.Verifier;

public static class CclVerifier
{
    public const string Ns = "cinema.ccl.verifier";

    public static CclAxisVerdict VerifyAxis(
        CclAxisDeclaration signedDeclaration,
        CclAxisObservation signedObservation)
    {
        ArgumentNullException.ThrowIfNull(signedDeclaration);
        ArgumentNullException.ThrowIfNull(signedObservation);

        if (string.IsNullOrEmpty(signedDeclaration.SignatureHex))
            throw new InvalidOperationException(Reason("declaration-unsigned"));
        if (string.IsNullOrEmpty(signedObservation.SignatureHex))
            throw new InvalidOperationException(Reason("observation-unsigned"));
        if (!string.Equals(signedDeclaration.CompositionRef, signedObservation.CompositionRef, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("declaration-observation-unmatched"));
        if (signedDeclaration.SampleIndex != signedObservation.SampleIndex)
            throw new InvalidOperationException(Reason("declaration-observation-unmatched"));
        if (!string.Equals(signedDeclaration.Axis, signedObservation.Axis, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("declaration-observation-unmatched"));

        var absDelta = Math.Abs(signedObservation.ObservedValueBp - signedDeclaration.ExpectedValueBp);
        var pass     = absDelta <= signedDeclaration.ToleranceBp;
        var tag      = string.Format(
            CultureInfo.InvariantCulture,
            "ccl-axis={0};ccl-sample={1};ccl-expected-bp={2};ccl-observed-bp={3};ccl-abs-delta-bp={4};ccl-tolerance-bp={5};ccl-pass={6}",
            signedDeclaration.Axis,
            signedDeclaration.SampleIndex,
            signedDeclaration.ExpectedValueBp,
            signedObservation.ObservedValueBp,
            absDelta,
            signedDeclaration.ToleranceBp,
            pass ? "true" : "false");

        return CclAxisVerdictSigner.Assemble(
            compositionRef:    signedDeclaration.CompositionRef,
            sampleIndex:       signedDeclaration.SampleIndex,
            axis:              signedDeclaration.Axis,
            expectedValueBp:   signedDeclaration.ExpectedValueBp,
            observedValueBp:   signedObservation.ObservedValueBp,
            toleranceBp:       signedDeclaration.ToleranceBp,
            absDeltaBp:        absDelta,
            pass:              pass,
            reasonTraceTag:    tag);
    }

    public static CclVerificationReport Verify(
        IReadOnlyList<CclAxisDeclaration> signedDeclarations,
        IReadOnlyList<CclAxisObservation> signedObservations,
        string                            compositionRef,
        long                              seed)
    {
        if (string.IsNullOrWhiteSpace(compositionRef))
            throw new InvalidOperationException(Reason("composition-ref-empty"));
        ArgumentNullException.ThrowIfNull(signedDeclarations);
        ArgumentNullException.ThrowIfNull(signedObservations);
        if (signedDeclarations.Count == 0)
            throw new InvalidOperationException(Reason("declarations-empty"));
        if (signedDeclarations.Count != signedObservations.Count)
            throw new InvalidOperationException(Reason("declaration-observation-count-mismatch"));

        // Sort declarations by (SampleIndex asc, Axis ordinal asc).
        var orderedDecls = signedDeclarations
            .OrderBy(d => d.SampleIndex)
            .ThenBy(d  => CclVerificationAxes.OrdinalIndex(d.Axis))
            .ToArray();

        var verdicts = new List<CclAxisVerdict>(orderedDecls.Length);
        foreach (var decl in orderedDecls)
        {
            if (string.IsNullOrEmpty(decl.SignatureHex))
                throw new InvalidOperationException(Reason("declaration-unsigned"));

            // Find matching observation by (CompositionRef, SampleIndex, Axis).
            CclAxisObservation? match = null;
            foreach (var obs in signedObservations)
            {
                if (string.IsNullOrEmpty(obs.SignatureHex))
                    throw new InvalidOperationException(Reason("observation-unsigned"));
                if (string.Equals(obs.CompositionRef, decl.CompositionRef, StringComparison.Ordinal)
                    && obs.SampleIndex == decl.SampleIndex
                    && string.Equals(obs.Axis, decl.Axis, StringComparison.Ordinal))
                {
                    match = obs;
                    break;
                }
            }
            if (match is null)
                throw new InvalidOperationException(Reason("declaration-observation-unmatched"));

            verdicts.Add(VerifyAxis(decl, match));
        }

        var sb = new StringBuilder();
        var passCount   = 0;
        var distinctSamples = new HashSet<int>();
        var distinctAxes    = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < verdicts.Count; i++)
        {
            var v = verdicts[i];
            if (v.Pass) passCount++;
            distinctSamples.Add(v.SampleIndex);
            distinctAxes   .Add(v.Axis);
            if (i > 0) sb.Append(';');
            sb.Append(v.SampleIndex.ToString(CultureInfo.InvariantCulture));
            sb.Append(':'); sb.Append(v.Axis);
            sb.Append(':'); sb.Append(v.ExpectedValueBp.ToString(CultureInfo.InvariantCulture));
            sb.Append(':'); sb.Append(v.ObservedValueBp.ToString(CultureInfo.InvariantCulture));
            sb.Append(':'); sb.Append(v.ToleranceBp   .ToString(CultureInfo.InvariantCulture));
            sb.Append(':'); sb.Append(v.AbsDeltaBp    .ToString(CultureInfo.InvariantCulture));
            sb.Append(':'); sb.Append(v.Pass ? "true" : "false");
        }
        var failCount = verdicts.Count - passCount;

        return CclVerificationReportSigner.Assemble(
            compositionRef: compositionRef,
            sampleCount:    distinctSamples.Count,
            axisCount:      distinctAxes.Count,
            verdictCount:   verdicts.Count,
            passCount:      passCount,
            failCount:      failCount,
            overallPass:    failCount == 0,
            seed:           seed,
            verdictsCsv:    sb.ToString());
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
