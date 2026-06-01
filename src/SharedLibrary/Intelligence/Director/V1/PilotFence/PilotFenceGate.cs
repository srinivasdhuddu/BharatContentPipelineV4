// Bharat Cinema OS · PilotFence substrate · PF-8 (gate composer).
//
// Pure-static gate. Composes:
//   * PilotFenceManifestSigner.Verify  (manifest binding)
//   * PilotFenceScanner.Scan           (assembly inspection)
//
// Pilot-AGNOSTIC. Adding a new pilot = adding a PilotFenceRule row to
// the signed manifest JSON; no code change required here.
//
// Reason-trace Ns = "cinema.pf.gate"; FamilyNs = "cinema.pf".

namespace SharedLibrary.Intelligence.Director.V1.PilotFence;

using System;
using System.IO;
using System.Numerics;

public static class PilotFenceGate
{
    public const string Ns       = "cinema.pf.gate";
    public const string FamilyNs = "cinema.pf";

    public static string Reason(string detail) => $"{Ns}|{detail}";

    public static PilotFenceReport Verify(
        PilotFenceManifest signedManifest,
        string             assemblyPath,
        BigInteger         eExp,
        BigInteger         n)
    {
        ArgumentNullException.ThrowIfNull(signedManifest);
        if (string.IsNullOrWhiteSpace(assemblyPath))
            throw new ArgumentException(Reason("assembly-path-empty"), nameof(assemblyPath));
        if (!File.Exists(assemblyPath))
            throw new FileNotFoundException(Reason("assembly-not-found"), assemblyPath);
        if (!PilotFenceManifestSigner.Verify(signedManifest, eExp, n))
            throw new InvalidOperationException(Reason("manifest-signature-invalid"));

        var offenders = PilotFenceScanner.Scan(assemblyPath, signedManifest);
        return new PilotFenceReport(
            Schema:            PilotFenceReport.SchemaTag,
            ScannedAssembly:   Path.GetFileName(assemblyPath),
            OffenderCount:     offenders.Length,
            Offenders:         offenders,
            Pass:              offenders.Length == 0,
            ReportHashBlake2b: string.Empty,
            SignatureHex:      string.Empty);
    }
}
