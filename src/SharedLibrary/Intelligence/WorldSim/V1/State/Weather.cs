// Bharat Cinema OS · E14.W2 — Weather primitive.

namespace SharedLibrary.Intelligence.WorldSim.V1.State;

public sealed record Weather(
    string KindTag,
    long IntensityMicro,
    long TempCMicro);
