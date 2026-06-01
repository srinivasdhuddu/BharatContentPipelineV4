// Bharat Cinema OS - Phase Grand UX - OneVideoPublicationBundle.
//
// The final operator-facing surface. Composes {L6 launch,
// L-WIT witness, UAT acceptance} into a single signed
// publication bundle ready for deploy.
//
// Honesty axes (vow 8) - all mirrors carried end-to-end and
// signed onto the bundle:
//   * WitnessMode  (mirror of OneVideoWitnessReceipt.WitnessMode)
//                  "real-engine" | "charter-stub".
//   * AcceptorId   (mirror of OneVideoUatReceipt.AcceptorId).
//   * Decision     (mirror of OneVideoUatReceipt.Decision).
//
// The Compose(...) kernel signs the three upstream verdicts
// verbatim - charter-stub bundles ARE signable so charter
// coverage works end-to-end. The deploy gate
// OneVideoPublicationComposer.RequireDeployReady(bundle)
// independently re-checks the SIGNED bundle for
// (real-engine && brother && accepted). Deploy MUST call it.
//
// Schema tag: cinema.grandux.onevideo.v1.

namespace SharedLibrary.Intelligence.GrandUx.V1;

public sealed record OneVideoPublicationBundle(
    string Schema,
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag,
    string AcceptorId,
    string Decision,
    string WitnessMode,
    string LeadBeatId,
    int BeatCount,
    double DurationSeconds,
    double RequiredSeconds,
    string Mp4Path,
    long Mp4SizeBytes,
    string Mp4HashBlake2b,
    string WavPath,
    long WavSizeBytes,
    string WavHashBlake2b,
    string BindingHashBlake2b,
    string LaunchHashBlake2b,
    string WitnessHashBlake2b,
    string UatHashBlake2b,
    string Reason,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.grandux.onevideo.v1";

    // Locked launch cell - mirrors L6 + L-WIT + UAT. N18 Phase U
    // Wave U.2: PublicationStoryAxisTag const drained; the bundle's
    // StoryAxisTag INSTANCE field is set from launch.StoryAxisTag
    // (cross-bound across launch+witness+uat by the composer).
    public const string PublicationNativityAxisTag = "N1-telugu";
    public const string PublicationFormatAxisTag = "F1-full-3d-runtime-cinema";

    // Stage tags.
    public const string StageNone = "none";
    public const string StageInput = "input";
    public const string StageLaunchSignature = "launch-signature";
    public const string StageWitnessSignature = "witness-signature";
    public const string StageUatSignature = "uat-signature";
    public const string StageStoryAxis = "story-axis-tag";
    public const string StageNativityAxis = "nativity-axis-tag";
    public const string StageFormatAxis = "format-axis-tag";
    public const string StageLaunchPass = "launch-pass";
    public const string StageLaunchBinding = "launch-binding";
    public const string StageWitnessBinding = "witness-binding";
    public const string StageMp4Binding = "mp4-binding";
    public const string StageWavBinding = "wav-binding";
    public const string StageMediaBinding = "media-binding";
    public const string StageWitnessModeBinding = "witness-mode-binding";
    public const string StageBundleSignature = "bundle-signature";
    public const string StageWitnessMode = "witness-mode";
    public const string StageAcceptor = "acceptor";
    public const string StageAcceptance = "acceptance";
}
