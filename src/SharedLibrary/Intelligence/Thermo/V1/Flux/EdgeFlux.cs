// Bharat Cinema OS · E13.T2 — Computed flux on a single edge.

namespace SharedLibrary.Intelligence.Thermo.V1.Flux;

public sealed record EdgeFlux(
    string FromNodeId,
    string ToNodeId,
    long FluxMicro);
