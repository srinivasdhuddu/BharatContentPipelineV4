// Bharat Cinema OS - Epic CTVE-3 - LipsyncTruthReceipt.
// Signed verdict from LipsyncTruthGuard. Records the alignment
// between phoneme onset times and mouth-shape transition times.
// Ns cinema.ctve.lipsync.

namespace SharedLibrary.Intelligence.Ctve.V1;

public sealed record LipsyncTruthReceipt(
    string Schema,
    string BeatId,
    int PhonemeCount,
    int MouthShapeCount,
    int TransitionCount,
    double ToleranceMs,
    double MaxDesyncMs,
    int MaxDesyncPhonemeIndex,
    double MeanDesyncMs,
    bool Pass,
    string Reason,
    string TrackHashBlake2b,
    string GuardHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ctve.lipsync.v1";

    /// <summary>
    /// Default tolerance in milliseconds. A phoneme is considered
    /// in-sync if its onset is within this many ms of the nearest
    /// mouth-shape transition. Per CTVE DoD #6 a track whose
    /// phonemes are desynced by 200 ms or more MUST trip this
    /// guard; tolerance below 200 enforces that.
    /// </summary>
    public const double DefaultToleranceMs = 120.0;
}
