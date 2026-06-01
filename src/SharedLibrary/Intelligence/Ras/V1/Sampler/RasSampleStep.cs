// Bharat Cinema OS · N12 sub-step N12.2 · RasSampleStep.
//
// Per-step sample carrier. Not individually signed. Folded into
// DispatchHashBlake2b on the manifest.

namespace SharedLibrary.Intelligence.Ras.V1.Sampler;

public readonly record struct RasSampleStep(
    int StepIndex,
    int SampleX,
    int SampleY);
