// Bharat Cinema OS - Epic CTVE-2 - MotionLivenessReceipt.
// Signed verdict from MotionLivenessGuard. Records the per-pair
// motion energies between consecutive frames plus the aggregate
// floor / liveness ratio. Ns cinema.ctve.motion.

namespace SharedLibrary.Intelligence.Ctve.V1;

public sealed record MotionLivenessReceipt(
    string Schema,
    string BeatId,
    int FrameCount,
    int PairCount,
    double LivenessFloor,
    double MinPairEnergy,
    double MeanPairEnergy,
    int MinPairIndex,
    int RepeatedPairCount,
    bool Pass,
    string Reason,
    string FrameBytesMerkleHashBlake2b,
    string GuardHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ctve.motion.v1";

    /// <summary>
    /// Default liveness floor expressed as the fraction of bytes
    /// that must differ between consecutive frames (averaged
    /// across the sequence). A static slideshow yields 0; real
    /// motion typically yields >> 0.05. Per CTVE DoD #6 a
    /// repeated-frame sequence MUST trip this guard; we also
    /// reject if ANY consecutive pair is byte-identical
    /// regardless of the aggregate floor.
    /// </summary>
    public const double DefaultLivenessFloor = 0.05;
}
