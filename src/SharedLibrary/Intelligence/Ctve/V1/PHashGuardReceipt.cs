// Bharat Cinema OS - Epic CTVE-1 - PHashGuardReceipt.
// Signed verdict from PlaceholderPHashGuard. Each frame's
// 64-bit deterministic perceptual fingerprint is compared
// (Hamming distance) against a registry of KNOWN FAKE
// placeholder fingerprints (procedural gradients, the Phase F
// fixture payload, solid colours). If any frame's minimum
// distance falls below the rejection threshold, Pass=false
// and the offending frame index + matching registry entry
// are recorded in the reason string. Ns cinema.ctve.phash.

namespace SharedLibrary.Intelligence.Ctve.V1;

public sealed record PHashGuardReceipt(
    string Schema,
    string BeatId,
    int FrameCount,
    int RegistryEntryCount,
    int RejectionThreshold,
    int MinObservedDistance,
    int MinObservedFrameIndex,
    string MinObservedRegistryLabel,
    bool Pass,
    string Reason,
    string FrameBytesMerkleHashBlake2b,
    string RegistryHashBlake2b,
    string GuardHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ctve.phash.v1";

    /// <summary>
    /// 64 bits of fingerprint; a distance of 8 or below is treated
    /// as a near-match to a known placeholder. The roadmap calls
    /// out "Phase F placeholder bytes must trip PHashGuard"
    /// (negative-path requirement) which this default satisfies.
    /// </summary>
    public const int DefaultRejectionThreshold = 8;
}
