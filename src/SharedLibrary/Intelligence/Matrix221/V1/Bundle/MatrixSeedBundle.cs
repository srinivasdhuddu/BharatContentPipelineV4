// Bharat Cinema OS · E10.M2 — Matrix seed bundle.
// AXIS-FIX 2026-05-12: story=13 (categories), nativity=17 (language lanes).

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Matrix221.V1.Bundle;

public sealed record MatrixSeedBundle(
    string Schema,
    long MasterSeedMicro,
    ImmutableArray<string> StoryAxes,
    ImmutableArray<string> NativityAxes,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.matrix.221.bundle.v1";
    public const int RequiredStoryCount = 13;
    public const int RequiredNativityCount = 17;
    public const int RequiredCellCount = RequiredStoryCount * RequiredNativityCount; // 221
}
