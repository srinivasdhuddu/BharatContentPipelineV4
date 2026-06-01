// Bharat Cinema OS · E13.T2 — Pressure edge (graph topology).

namespace SharedLibrary.Intelligence.Thermo.V1.Flux;

public sealed record PressureEdge(
    string FromNodeId,
    string ToNodeId,
    long ConductanceMicro);
