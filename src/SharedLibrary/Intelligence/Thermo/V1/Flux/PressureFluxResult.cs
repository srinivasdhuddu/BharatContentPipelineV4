// Bharat Cinema OS · E13.T2 — Pressure flux result v1.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Thermo.V1.Flux;

public sealed record PressureFluxResult(
    string Schema,
    string SnapshotHashBlake2b,
    ImmutableArray<EdgeFlux> Fluxes,
    string ResultHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.thermo.flux.result.v1";
}
