// Bharat Cinema OS · E14.W1 — Living world entity.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.WorldSim.V1.Entity;

public sealed record WorldEntity(
    string EntityId,
    string Kind,
    long AgeMicro,
    long MoodMicro,
    ImmutableArray<MemoryFragment> Memory,
    string EntityHashBlake2b,
    string SignatureHex);
