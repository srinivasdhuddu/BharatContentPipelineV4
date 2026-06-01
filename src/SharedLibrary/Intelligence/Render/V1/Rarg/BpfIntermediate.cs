// Bharat Cinema OS · N2 sub-step N2.2 · BPF intermediate (preliminary).
//
// Tier-AGNOSTIC scene compile output. Produced once per (scene,seed);
// consumed by RarFinalizer N times for N tiers. This is the
// resolution-independent stage's signed boundary.
//
// N11 (BPF — Bharat Pixel Format full surface) will EXTEND this
// record additively (per-tile reason-trace UV, linear EXR pointers,
// etc.). N2 ships the minimal binding surface that the finalizer
// needs. Forward-compatible (Law 15 — never delete, only add).

namespace SharedLibrary.Intelligence.Render.V1.Rarg;

public sealed record BpfIntermediate(
    string Schema,
    string SceneBundleHashBlake2b,
    int    Seed,
    string IntermediateHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.render.bpf.intermediate.v1";
}
