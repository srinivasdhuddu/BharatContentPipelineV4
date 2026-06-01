// Bharat Cinema OS · PilotFence substrate · PF-5 (report).
//
// Reason-trace Ns = "cinema.pf.report".

namespace SharedLibrary.Intelligence.Director.V1.PilotFence;

using System.Collections.Generic;

public sealed record PilotFenceReport(
    string                  Schema,
    string                  ScannedAssembly,
    int                     OffenderCount,
    IReadOnlyList<string>   Offenders,
    bool                    Pass,
    string                  ReportHashBlake2b,
    string                  SignatureHex)
{
    public const string SchemaTag = "cinema.pf.report.v1";
}
