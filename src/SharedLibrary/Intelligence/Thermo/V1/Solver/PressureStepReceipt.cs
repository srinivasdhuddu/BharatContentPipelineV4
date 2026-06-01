// Bharat Cinema OS · E13.T3 — Solver step receipt v1.

namespace SharedLibrary.Intelligence.Thermo.V1.Solver;

public sealed record PressureStepReceipt(
    string Schema,
    string RunId,
    int FromStepIndex,
    int ToStepIndex,
    string FluxResultHashBlake2b,
    string SnapshotFromHashBlake2b,
    string SnapshotToHashBlake2b,
    long DtMicro,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.thermo.solver.step.v1";
}
