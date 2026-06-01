// Bharat Cinema OS · Stage-1 Development · E1.A2 (D2) — sealed
// primary-ctor record describing a deterministic ffmpeg invocation.
//
// Charter rule #6 (sealed records, primary-ctor only). Pure data.
//
// Args MUST be ordered exactly as ffmpeg would receive them. The
// canonical hash is taken over the joined args string, the filter
// graph string, and the output file name — all deterministic.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

/// <summary>
/// Deterministic, immutable description of one ffmpeg invocation.
/// Built by <see cref="FfmpegKenBurnsPlanner"/> and consumed by
/// <see cref="IFfmpegProcessRunner"/> (real) or by tests (no spawn).
/// </summary>
public sealed record FfmpegInvocation(
    ImmutableArray<string> Args,
    string FilterGraph,
    string OutputFileName,
    string Reason);
