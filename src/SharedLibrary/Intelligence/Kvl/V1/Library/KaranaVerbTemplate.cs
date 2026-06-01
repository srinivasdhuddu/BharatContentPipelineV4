// Bharat Cinema OS · N9 sub-step N9.2 · KaranaVerbTemplate.
//
// One row of the signed manifest. Per TASK doc: VerbId,
// IntensityRange, DurationRange, BlendshapeCount,
// SkeletonChannelCount, CulturalLane.
//
// Charter Rule 13: only Step*/Channel*/Count* — no `frame*`.

namespace SharedLibrary.Intelligence.Kvl.V1.Library;

public sealed record KaranaVerbTemplate(
    string VerbId,
    int    IntensityMinBp,
    int    IntensityMaxBp,
    int    DurationMinMilli,
    int    DurationMaxMilli,
    int    BlendshapeCount,
    int    SkeletonChannelCount,
    string CulturalLane);
