// Bharat Cinema OS · N17 sub-step N17.7 · BuUpscaler.
//
// Pure-static deterministic dimension + consistency verifier.
// NO actual upscaling, NO GPU, NO kernel math — kernel name is a
// labelled tag the caller asserts and the gate replays verbatim.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SharedLibrary.Intelligence.Bu.V1.Upscaler;

public static class BuUpscaler
{
    public const string Ns = "cinema.bu.upscaler";

    public static BuUpscaleVerdict VerifySample(
        BuUpscaleRequest signedRequest,
        BuUpscaleOutcome signedOutcome)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        ArgumentNullException.ThrowIfNull(signedOutcome);

        if (string.IsNullOrEmpty(signedRequest.SignatureHex))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(signedOutcome.SignatureHex))
            throw new InvalidOperationException(Reason("outcome-unsigned"));
        if (!string.Equals(signedRequest.JobRef, signedOutcome.JobRef, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("request-outcome-unmatched"));
        if (signedRequest.SampleIndex != signedOutcome.SampleIndex)
            throw new InvalidOperationException(Reason("request-outcome-unmatched"));

        // Consistency invariant: TargetW*10000 == SourceW*ScaleBp; same for H.
        var widthConsistent  = (long)signedRequest.TargetWidth  * 10000L
                               == (long)signedRequest.SourceWidth  * (long)signedRequest.ScaleFactorBp;
        var heightConsistent = (long)signedRequest.TargetHeight * 10000L
                               == (long)signedRequest.SourceHeight * (long)signedRequest.ScaleFactorBp;
        var dimsMatch = signedOutcome.ActualTargetWidth  == signedRequest.TargetWidth
                     && signedOutcome.ActualTargetHeight == signedRequest.TargetHeight;
        var pass = widthConsistent && heightConsistent && dimsMatch;

        var tag = string.Format(
            CultureInfo.InvariantCulture,
            "bu-kernel={0};bu-sample={1};bu-expected-target={2}x{3};bu-actual-target={4}x{5};bu-scale-bp={6};bu-pass={7}",
            signedRequest.Kernel,
            signedRequest.SampleIndex,
            signedRequest.TargetWidth, signedRequest.TargetHeight,
            signedOutcome.ActualTargetWidth, signedOutcome.ActualTargetHeight,
            signedRequest.ScaleFactorBp,
            pass ? "true" : "false");

        return BuUpscaleVerdictSigner.Assemble(
            jobRef:               signedRequest.JobRef,
            sampleIndex:          signedRequest.SampleIndex,
            kernel:               signedRequest.Kernel,
            expectedTargetWidth:  signedRequest.TargetWidth,
            expectedTargetHeight: signedRequest.TargetHeight,
            actualTargetWidth:    signedOutcome.ActualTargetWidth,
            actualTargetHeight:   signedOutcome.ActualTargetHeight,
            pass:                 pass,
            reasonTraceTag:       tag);
    }

    public static BuUpscaleReport Verify(
        IReadOnlyList<BuUpscaleRequest> signedRequests,
        IReadOnlyList<BuUpscaleOutcome> signedOutcomes,
        string                          jobRef,
        long                            seed)
    {
        if (string.IsNullOrWhiteSpace(jobRef))
            throw new InvalidOperationException(Reason("job-ref-empty"));
        ArgumentNullException.ThrowIfNull(signedRequests);
        ArgumentNullException.ThrowIfNull(signedOutcomes);
        if (signedRequests.Count == 0)
            throw new InvalidOperationException(Reason("requests-empty"));
        if (signedRequests.Count != signedOutcomes.Count)
            throw new InvalidOperationException(Reason("request-outcome-count-mismatch"));

        var orderedReqs = signedRequests
            .OrderBy(r => r.SampleIndex)
            .ThenBy(r  => BuUpscaleKernels.OrdinalIndex(r.Kernel))
            .ToArray();

        var verdicts = new List<BuUpscaleVerdict>(orderedReqs.Length);
        foreach (var req in orderedReqs)
        {
            if (string.IsNullOrEmpty(req.SignatureHex))
                throw new InvalidOperationException(Reason("request-unsigned"));

            BuUpscaleOutcome? match = null;
            foreach (var outcome in signedOutcomes)
            {
                if (string.IsNullOrEmpty(outcome.SignatureHex))
                    throw new InvalidOperationException(Reason("outcome-unsigned"));
                if (string.Equals(outcome.JobRef, req.JobRef, StringComparison.Ordinal)
                    && outcome.SampleIndex == req.SampleIndex)
                {
                    match = outcome;
                    break;
                }
            }
            if (match is null)
                throw new InvalidOperationException(Reason("request-outcome-unmatched"));

            verdicts.Add(VerifySample(req, match));
        }

        var sb = new StringBuilder();
        var passCount       = 0;
        var distinctSamples = new HashSet<int>();
        var distinctKernels = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < verdicts.Count; i++)
        {
            var v = verdicts[i];
            if (v.Pass) passCount++;
            distinctSamples.Add(v.SampleIndex);
            distinctKernels.Add(v.Kernel);
            if (i > 0) sb.Append(';');
            sb.Append(v.SampleIndex.ToString(CultureInfo.InvariantCulture));
            sb.Append(':'); sb.Append(v.Kernel);
            sb.Append(':'); sb.Append(v.ExpectedTargetWidth .ToString(CultureInfo.InvariantCulture));
            sb.Append(':'); sb.Append(v.ExpectedTargetHeight.ToString(CultureInfo.InvariantCulture));
            sb.Append(':'); sb.Append(v.ActualTargetWidth   .ToString(CultureInfo.InvariantCulture));
            sb.Append(':'); sb.Append(v.ActualTargetHeight  .ToString(CultureInfo.InvariantCulture));
            sb.Append(':'); sb.Append(v.Pass ? "true" : "false");
        }
        var failCount = verdicts.Count - passCount;

        return BuUpscaleReportSigner.Assemble(
            jobRef:       jobRef,
            sampleCount:  distinctSamples.Count,
            kernelCount:  distinctKernels.Count,
            verdictCount: verdicts.Count,
            passCount:    passCount,
            failCount:    failCount,
            overallPass:  failCount == 0,
            seed:         seed,
            verdictsCsv:  sb.ToString());
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
