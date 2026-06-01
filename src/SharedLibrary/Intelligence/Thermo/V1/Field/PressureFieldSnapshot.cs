// Bharat Cinema OS · E13.T1 — Pressure field snapshot v1.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Thermo.V1.Field;

public sealed record PressureFieldSnapshot(
    string Schema,
    string RunId,
    int StepIndex,
    ImmutableArray<PressureCell> Cells,
    string FieldHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.thermo.field.snapshot.v1";
}
