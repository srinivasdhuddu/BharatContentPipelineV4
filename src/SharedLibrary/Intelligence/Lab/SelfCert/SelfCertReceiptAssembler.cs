// Bharat Cinema OS · Stage-1 Development · E0.5.S6 — Receipt assembler.
//
// Combines the 13 axis verdicts (from S2/S3/S4 probes) with the
// aggregator output (from S5) and the mp4 SHA-256 into an unsigned
// `SelfCertReceipt`. The caller signs.
//
// Charter §5 Ns in Reason; §6 sealed-record output (receipt is
// already sealed); §7 pure-static.

using System;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

public static class SelfCertReceiptAssembler
{
    public const string Ns = "cinema.dev.selfcert.assembler";

    public static SelfCertReceipt Assemble(
        string jobId,
        string stageId,
        long seed,
        ImmutableArray<SelfCertVerdict> perAxis,
        SelfCertAggregateResult aggregate,
        string mp4Sha256Hex)
    {
        ArgumentNullException.ThrowIfNull(jobId);
        ArgumentNullException.ThrowIfNull(stageId);
        ArgumentNullException.ThrowIfNull(aggregate);
        ArgumentNullException.ThrowIfNull(mp4Sha256Hex);
        if (perAxis.IsDefault) throw new ArgumentNullException(nameof(perAxis));

        // RegenAttempts on the receipt reflects the *outgoing* attempt
        // count after this aggregation. If the aggregator asks for a
        // regen, that means one more attempt was just consumed; for
        // Pass/Fail/Frozen it stays at whatever the caller decides via
        // the aggregate.Reason (which carries attempt=k/N for Regen).
        // Since the receipt schema is v1 (locked S1), we surface only
        // the verdict + reason here and let the caller pass the
        // canonical RegenAttempts count via aggregate inputs.
        var reason = $"{Ns}|jobId={jobId}|stageId={stageId}|seed={seed}|" +
                     $"agg={aggregate.Reason}";

        return new SelfCertReceipt(
            Schema: SelfCertReceipt.SchemaTag,
            JobId: jobId,
            StageId: stageId,
            Seed: seed,
            PerAxis: perAxis,
            RegenAttempts: ExtractAttemptCount(aggregate),
            FinalVerdict: aggregate.FinalVerdict,
            Mp4Sha256Hex: mp4Sha256Hex,
            ContentHashBlake2b: "",
            SignatureHex: "",
            Reason: reason);
    }

    /// <summary>
    /// Pulls the attempt number out of an aggregator reason of the form
    /// "...attempt=k/N|..." for RegenAxis; returns 0 otherwise. This
    /// keeps the receipt's RegenAttempts honest without inventing data.
    /// </summary>
    private static int ExtractAttemptCount(SelfCertAggregateResult aggregate)
    {
        if (aggregate.FinalVerdict != SelfCertAxis.AggregateRegenAxis) return 0;
        const string marker = "attempt=";
        int i = aggregate.Reason.IndexOf(marker, StringComparison.Ordinal);
        if (i < 0) return 0;
        int slash = aggregate.Reason.IndexOf('/', i);
        if (slash < 0) return 0;
        var numStr = aggregate.Reason.AsSpan(i + marker.Length, slash - i - marker.Length);
        return int.TryParse(numStr, out var n) ? n : 0;
    }
}
