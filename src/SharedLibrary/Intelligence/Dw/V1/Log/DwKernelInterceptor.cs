// Bharat Cinema OS · N15 sub-step N15.4 · DwKernelInterceptor.
//
// Pure-static constructor helper. Honest "not done" — does NOT
// wrap real kernel call sites; caller supplies canonical input
// and output strings.

using System;
using System.IO;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Dw.V1.Log;

public static class DwKernelInterceptor
{
    public const string Ns = "cinema.dw.interceptor";

    public static string CanonicalHashHex(string canonical)
    {
        if (string.IsNullOrEmpty(canonical))
            throw new InvalidOperationException(Reason("canonical-empty"));
        using var ms = new MemoryStream();
        for (var i = 0; i < canonical.Length; i++) ms.WriteByte((byte)canonical[i]);
        return Convert.ToHexString(Blake2bHash.Hash(ms.ToArray(), 32).Digest);
    }

    public static DwMerkleEntry BuildEntry(
        string kernelName,
        string kernelVersion,
        string inputCanonical,
        string outputCanonical,
        long   seed,
        long   logicalTimestamp,
        string prevEntryHashBlake2b)
    {
        var inputHash  = CanonicalHashHex(inputCanonical);
        var outputHash = CanonicalHashHex(outputCanonical);
        return DwMerkleEntrySigner.Assemble(
            kernelName:                 kernelName,
            kernelVersion:              kernelVersion,
            inputCanonicalHashBlake2b:  inputHash,
            outputCanonicalHashBlake2b: outputHash,
            seed:                       seed,
            logicalTimestamp:           logicalTimestamp,
            prevEntryHashBlake2b:       prevEntryHashBlake2b);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
