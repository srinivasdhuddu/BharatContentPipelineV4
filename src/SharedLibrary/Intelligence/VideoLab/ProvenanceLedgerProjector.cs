// ============================================================================
// ProvenanceLedgerProjector — Innovation 5.9al
// ============================================================================
// 60TH FUSION. The PROVENANCE-LEDGER axis. Given an ordered list of
// projection steps — each with a step name, an input fingerprint, and
// an output fingerprint — produce a hash-chain ledger where each
// entry's ChainHash = stable hash of (PrevChainHash | StepName |
// InputHash | OutputHash). The chain is valid iff each step's
// InputHash equals the prior step's OutputHash.
//
// Pure: no I/O, no clock, no DI. Uses a deterministic FNV-1a 64-bit
// hash so output is reproducible and platform-independent.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ProvenanceStep(string StepName, string InputHash, string OutputHash);

public sealed record LedgerEntry(
    int Index,
    string StepName,
    string InputHash,
    string OutputHash,
    string ChainHash,
    bool LinkValid);

public sealed record ProvenanceLedgerReport(
    IReadOnlyList<LedgerEntry> Entries,
    int StepCount,
    bool ChainValid,
    string FinalChainHash,
    string Reason);

public static class ProvenanceLedgerProjector
{
    private const string Ns = "VL.cog.provenance";
    private const ulong FnvOffset = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;

    public static ProvenanceLedgerReport Project(IReadOnlyList<ProvenanceStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);

        var entries = new List<LedgerEntry>(steps.Count);
        string prevChain = string.Empty;
        string prevOutput = string.Empty;
        bool chainValid = true;

        for (int i = 0; i < steps.Count; i++)
        {
            var s = steps[i];
            if (s is null) throw new ArgumentException("Step is null.", nameof(steps));
            string name = s.StepName ?? string.Empty;
            string inHash = s.InputHash ?? string.Empty;
            string outHash = s.OutputHash ?? string.Empty;

            bool link = i == 0 ? true : string.Equals(inHash, prevOutput, StringComparison.Ordinal);
            if (!link) chainValid = false;

            string chain = Hash($"{prevChain}|{name}|{inHash}|{outHash}");
            entries.Add(new LedgerEntry(i, name, inHash, outHash, chain, link));
            prevChain = chain;
            prevOutput = outHash;
        }

        return new ProvenanceLedgerReport(
            Entries: entries,
            StepCount: steps.Count,
            ChainValid: chainValid,
            FinalChainHash: prevChain,
            Reason: $"{Ns}: {steps.Count} step(s); chainValid={chainValid}; finalHash={(prevChain.Length > 0 ? prevChain : "<empty>")}.");
    }

    private static string Hash(string input)
    {
        ulong h = FnvOffset;
        for (int i = 0; i < input.Length; i++)
        {
            h ^= input[i];
            h *= FnvPrime;
        }
        return h.ToString("x16");
    }
}
