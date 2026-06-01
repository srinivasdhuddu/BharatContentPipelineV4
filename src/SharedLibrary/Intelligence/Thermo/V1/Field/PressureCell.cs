// Bharat Cinema OS · E13.T1 — Pressure cell primitive.
//
// PressureMicro and CapacityMicro are microunit fixed-point (long)
// to keep canonical JSON deterministic. RasaTag is a free-form
// string tag (e.g. "shanta", "veera"). NodeId uniquely identifies
// a scene-graph node in the run.

namespace SharedLibrary.Intelligence.Thermo.V1.Field;

public sealed record PressureCell(
    string NodeId,
    long PressureMicro,
    string RasaTag,
    long CapacityMicro);
