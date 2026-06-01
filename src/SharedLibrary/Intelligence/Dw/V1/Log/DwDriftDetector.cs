// Bharat Cinema OS · N15 sub-step N15.5 · DwDriftDetector.
//
// Pure-static. Replays each entry against a kernelOf delegate;
// first mismatch returns an unsigned DwDriftRefusal. NOT wired
// to any orchestrator (honest "not done").

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Dw.V1.Log;

public static class DwDriftDetector
{
    public const string Ns = "cinema.dw.detector";

    public static (bool IsDrift, DwDriftRefusal? UnsignedRefusal) Replay(
        IReadOnlyList<DwMerkleEntry>           entries,
        Func<string, string, string, string>   kernelOf)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(kernelOf);

        foreach (var entry in entries)
        {
            if (entry is null)
                throw new InvalidOperationException(Reason("entry-null"));

            var observedCanonical = kernelOf(entry.KernelName, entry.KernelVersion, entry.InputCanonicalHashBlake2b);
            if (string.IsNullOrEmpty(observedCanonical))
                throw new InvalidOperationException(Reason("observed-canonical-empty"));

            var observedHash = DwKernelInterceptor.CanonicalHashHex(observedCanonical);
            if (!string.Equals(observedHash, entry.OutputCanonicalHashBlake2b, StringComparison.OrdinalIgnoreCase))
            {
                var unsignedRefusal = DwDriftRefusalSigner.Assemble(
                    kernelName:                         entry.KernelName,
                    expectedOutputCanonicalHashBlake2b: entry.OutputCanonicalHashBlake2b,
                    observedOutputCanonicalHashBlake2b: observedHash,
                    logicalTimestamp:                   entry.LogicalTimestamp);
                return (true, unsignedRefusal);
            }
        }
        return (false, null);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
