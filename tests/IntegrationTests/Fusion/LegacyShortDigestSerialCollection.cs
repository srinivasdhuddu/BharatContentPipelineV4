using Xunit;

namespace IntegrationTests;

/// <summary>
/// LEVEL3 Phase 15/16 — serialize tests that touch the
/// <see cref="SharedLibrary.Cognitive.CognitiveBinding.LegacyShortDigest"/>
/// process-wide static toggle. Without this collection xUnit runs test
/// classes in parallel, which can cause a flow under one toggle state
/// to read the other class's toggle.
/// </summary>
[CollectionDefinition("LegacyShortDigestSerial", DisableParallelization = true)]
public sealed class LegacyShortDigestSerialCollection
{
}
