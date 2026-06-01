// Bharat Cinema OS · Movie V1 Composition (universal — any movie).
//
// Signed receipt binding every Cinema-OS pillar artifact for one movie
// (NES arc + DCA schedule + ETS timeline + Beauty frames + Resonance links +
// Performance bundles + ENS env snapshots + RVI emissions + EmergentScore
// directives + CrossGenreVerdict + ErseSync).

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Movie.V1;

public sealed record MovieComposition(
    string                                  Schema,
    string                                  MovieId,
    string                                  NesArcHashHex,
    string                                  DcaScheduleHashHex,
    string                                  EtsTimelineHashHex,
    IReadOnlyList<string>                   PerformanceBundleHashes,
    IReadOnlyList<string>                   EnvironmentSnapshotHashes,
    IReadOnlyList<string>                   RviEmissionHashes,
    IReadOnlyList<string>                   EmergentScoreDirectiveHashes,
    string                                  CrossGenreVerdictHashHex,
    string                                  ErseEpisodicRootHex,
    int                                     BeatCount,
    IReadOnlyList<string>                   ReasonTrace,
    string                                  CompositionHashBlake2bHex,
    string                                  SignatureHex)
{
    public const string SchemaTag           = "cinema.movie.composition.v1";
    public const int    MinReasonTraceCount = 6;
    public const int    MinBeatCount        = 1;
    public const int    HashHexBytes        = 64;
}
