// Bharat Cinema OS Â· E3.C4 â€” Tier C light primitive.
//
// Microunit fixed-point keeps canonical JSON deterministic.
// ColorR/G/B are uint16-range ints [0..65535] for HDR-friendly
// signed-color provenance. IntensityMicro is non-negative.

namespace SharedLibrary.Intelligence.Tiers.C.V1.Rig;

public sealed record TierCLight(
    int Index,
    string KindTag,
    long PosXMicro,
    long PosYMicro,
    long PosZMicro,
    int ColorR,
    int ColorG,
    int ColorB,
    long IntensityMicro);
