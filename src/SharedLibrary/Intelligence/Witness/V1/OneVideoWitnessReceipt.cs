// Bharat Cinema OS - Phase L-WIT - OneVideoWitnessReceipt.
//
// Binds an L6 OneVideoLaunchReceipt to the actual on-disk
// mp4 + wav artefacts produced by the real engine layer
// (Blender 5.1 EEVEE-Next + ffmpeg + ESP wav synth).
//
// Honesty axis (vow 8): the WitnessMode field is set from the
// RUN_REAL_RENDER env var AT WITNESS TIME:
//   * WitnessModeRealEngine  - RUN_REAL_RENDER=1 was set when
//                              Witness(...) was invoked. The
//                              hashed bytes are presumed to be
//                              real engine output and gate the
//                              UAT / Grand UX / Deploy paths.
//   * WitnessModeCharterStub - RUN_REAL_RENDER was NOT "1".
//                              The hashed bytes are deterministic
//                              stubs (the charter coverage mode).
//                              UAT MUST refuse a charter-stub
//                              witness; the production-gate
//                              primitive RequireRealEngineWitness
//                              encodes that rule.
// Witness(...) NEVER silently substitutes a real-engine label
// for charter bytes - the env var alone decides, and the field
// is signed.
//
// Schema tag: cinema.witness.onevideo.v1.

namespace SharedLibrary.Intelligence.Witness.V1;

public sealed record OneVideoWitnessReceipt(
    string Schema,
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag,
    string WitnessMode,
    string LaunchHashBlake2b,
    string Mp4Path,
    long Mp4SizeBytes,
    string Mp4HashBlake2b,
    string WavPath,
    long WavSizeBytes,
    string WavHashBlake2b,
    string BindingHashBlake2b,
    string Reason,
    string WitnessHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.witness.onevideo.v1";

    // Locked launch cell - mirrors L6. N18 Phase U Wave U.2:
    // WitnessStoryAxisTag const drained; the witness receipt's
    // StoryAxisTag INSTANCE field is set from launch.StoryAxisTag
    // (cross-bound by the L6 Authorise gate via AxisCell).
    public const string WitnessNativityAxisTag = "N1-telugu";
    public const string WitnessFormatAxisTag = "F1-full-3d-runtime-cinema";

    // Honesty axis values.
    public const string WitnessModeRealEngine = "real-engine";
    public const string WitnessModeCharterStub = "charter-stub";

    // Stage tags (used by OneVideoWitnessFailedException.Stage).
    public const string StageNone = "none";
    public const string StageInput = "input";
    public const string StageLaunchSignature = "launch-signature";
    public const string StageLaunchPass = "launch-pass";
    public const string StageStoryAxis = "story-axis-tag";
    public const string StageNativityAxis = "nativity-axis-tag";
    public const string StageFormatAxis = "format-axis-tag";
    public const string StageMp4 = "mp4-artefact";
    public const string StageWav = "wav-artefact";
    public const string StageMode = "witness-mode";
}
