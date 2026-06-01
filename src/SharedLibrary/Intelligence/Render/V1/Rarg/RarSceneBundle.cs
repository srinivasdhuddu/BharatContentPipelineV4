// Bharat Cinema OS · N2 sub-step N2.2 · Opaque scene-bundle input.
//
// The scene-bundle hash is the canonical reference to the scene
// inputs (geometry, lighting, performance, environment, acoustics).
// N2 treats it as an opaque Blake2b hex — produced upstream by the
// scene assembly layer (later rungs). N2 binds the BPF intermediate
// to this hash + seed only.

namespace SharedLibrary.Intelligence.Render.V1.Rarg;

public sealed record RarSceneBundle(
    string SceneBundleHashBlake2b,
    int    Seed);
