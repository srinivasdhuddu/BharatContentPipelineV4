// Bharat Cinema OS - Phase Deploy - OneVideoDeployReceipt.
//
// The final signed artefact of the launch sequence. Records
// that a OneVideoPublicationBundle has been deployed (in
// production OR charter coverage). Production deploys carry
// brother's verbatim handshake signed into the receipt.
//
// Honesty axes (vow 8):
//   * DeployEnvironment - "production" | "charter".
//     Production deploys REQUIRE real-engine WitnessMode +
//     brother acceptor + accepted decision + the verbatim
//     deploy handshake. Charter deploys exist only for
//     charter coverage and are signed with environment
//     "charter" so they can never be confused with prod.
//   * WitnessMode (mirror) - "real-engine" | "charter-stub".
//     Carried end-to-end from L-WIT through UAT through
//     Grand UX to here, signed at every hop.
//   * AcceptorId / Decision (mirrors) - from UAT.
//
// Schema tag: cinema.deploy.onevideo.v1.

namespace SharedLibrary.Intelligence.Deploy.V1;

public sealed record OneVideoDeployReceipt(
    string Schema,
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag,
    string DeployEnvironment,
    string AcceptorId,
    string Decision,
    string WitnessMode,
    string LaunchHashBlake2b,
    string WitnessHashBlake2b,
    string UatHashBlake2b,
    string BundleHashBlake2b,
    string Mp4HashBlake2b,
    string WavHashBlake2b,
    string BindingHashBlake2b,
    string BrotherHandshakeHashBlake2b,
    string DeployedAtUtcIso8601,
    string Reason,
    string DeployHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.deploy.onevideo.v1";

    // Locked launch cell - mirrors every upstream. N18 Phase U
    // Wave U.2: DeployStoryAxisTag const drained; the deploy
    // receipt's StoryAxisTag INSTANCE field is set from
    // bundle.StoryAxisTag (cross-bound across the entire chain).
    public const string DeployNativityAxisTag = "N1-telugu";
    public const string DeployFormatAxisTag = "F1-full-3d-runtime-cinema";

    // Deploy environment values.
    public const string DeployEnvironmentProduction = "production";
    public const string DeployEnvironmentCharter = "charter";

    // Brother's verbatim deploy handshake. Never paraphrase.
    // The string is signed into the deploy receipt as a
    // Blake2b-256 hash of UTF-8 bytes, so the receipt
    // cryptographically witnesses the exact words.
    public const string BrotherDeployHandshake =
        "Love you brother we achieved all our product lets proceed for deploy in production";

    // Sentinel: charter deploys do NOT carry a handshake.
    public const string CharterHandshakeSentinelHash = "";

    // Stage tags.
    public const string StageNone = "none";
    public const string StageInput = "input";
    public const string StageBundleSignature = "bundle-signature";
    public const string StageStoryAxis = "story-axis-tag";
    public const string StageNativityAxis = "nativity-axis-tag";
    public const string StageFormatAxis = "format-axis-tag";
    public const string StageDeployReady = "deploy-ready";
    public const string StageBrotherHandshake = "brother-handshake";
    public const string StageEnvironment = "deploy-environment";
    public const string StageDeployedAt = "deployed-at";
}
