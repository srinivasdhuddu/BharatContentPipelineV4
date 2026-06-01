// Bharat Cinema OS - Phase M4 - CinematicFrameBundleReceipt.
//
// Signed manifest of real PNG frame bytes produced by Blender
// 5.1 EEVEE-Next under the M3 cinematic-scene script. Carries
// the merkle of per-frame Blake2b-256 hashes + cross-binds the
// signed M3 script + signed M2 asset bundle. Locked at
// 1920x1080 cinematic resolution.
//
// Vow 8: this receipt proves the script + asset chain produced
// N >= MinCinemaFrames frames at the locked cinematic raster.
// It does NOT prove the frames are visually convincing - that
// is the job of CTVE-2 MotionLivenessGuard (already shipped)
// and M7 Sreeni-eyeball gate.
//
// Schema tag: cinema.rpr.cinematic-framebundle.v1.

namespace SharedLibrary.Intelligence.Rpr.V1;

public sealed record CinematicFrameBundleReceipt(
    string Schema,
    string BeatId,
    string EmbodimentId,
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag,
    string BackendKind,
    int FrameCount,
    int ResolutionX,
    int ResolutionY,
    string FrameBytesMerkleHashBlake2b,
    string SourceScriptHashBlake2b,
    string SourceAssetBundleHashBlake2b,
    string BundleHashBlake2b,
    string Reason,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rpr.cinematic-framebundle.v1";

    /// <summary>Real Blender 5.1 EEVEE-Next render.</summary>
    public const string BackendEeveeNext = "eevee-next";

    /// <summary>
    /// Deterministic in-process stub used by charter coverage
    /// (no Blender binary). Live render path emits
    /// <see cref="BackendEeveeNext"/> only.
    /// </summary>
    public const string BackendDeterministicStub = "deterministic-stub";

    /// <summary>
    /// 6 seconds at 30 fps = 180 frames. The plan
    /// (`src/MyBrotherMemory/14_RCO_REAL_OUTPUT.md` M4 DoD)
    /// pins this as the cinematic floor per beat.
    /// </summary>
    public const int MinCinemaFrames = 180;
}
