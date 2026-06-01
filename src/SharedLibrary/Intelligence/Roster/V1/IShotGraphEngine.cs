// Bharat Cinema OS · P-CLEAN S5 — Universal Shot Graph seam.
//
// Replaces legacy shot-tier-keyed routing in product code.
//
// Engine selection is now driven by the 9-dial taxonomy (FormatOrdinal +
// DurationOrdinal + ChannelOrdinal), not by hard-coded enum tiers. The
// returned `EngineSelection` carries an opaque engine id; the engine
// registry resolves the implementation.
//
// Default DI binding: `NullShotGraphEngine` (returns honest "no-engine").
//
// Ns: cinema.shotgraph.engine

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed record EngineSelection(
    string EngineId,
    bool IsHonestDefault,
    string ReasonNs);

public interface IShotGraphEngine
{
    EngineSelection SelectEngine(
        int formatOrdinal,
        int durationOrdinal,
        int channelOrdinal);
}

public sealed class NullShotGraphEngine : IShotGraphEngine
{
    private const string Ns = "cinema.shotgraph.engine";

    public EngineSelection SelectEngine(
        int formatOrdinal,
        int durationOrdinal,
        int channelOrdinal)
        => new EngineSelection(
            EngineId: string.Empty,
            IsHonestDefault: true,
            ReasonNs: $"{Ns}|null-roster|no-engine-registered");
}
