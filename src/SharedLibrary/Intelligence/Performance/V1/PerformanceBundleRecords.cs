// Bharat Cinema OS · Tier 6.1 · Stream03 PerformanceBundle.
//
// Pulls together (CharacterKit, lipsync schedule, body-pose track) into
// a single signed bundle so the renderer has ONE provenance hash to
// verify before issuing the render job.
//
// Law 15 additive — does NOT modify CharacterKit (Tier 4.5) or Lipsync
// (Tier 4.7); they're referenced by hash.

namespace SharedLibrary.Intelligence.Performance.V1;

/// <summary>
/// Locked body-pose channels. Bharatanatyam-derived skeleton anchors.
/// Each channel carries a normalized [-1,1] scalar per keyframe.
/// </summary>
public enum BodyPoseChannel
{
    SpineTilt           = 1,
    SpineRotation       = 2,
    HipsTranslation     = 3,
    LeftArmExtension    = 4,
    RightArmExtension   = 5,
    LeftHandMudra       = 6,
    RightHandMudra      = 7,
    HeadTilt            = 8,
    HeadRotation        = 9,
    EyeGazeYaw          = 10,
    EyeGazePitch        = 11,
    JawOpen             = 12,
}

public sealed record BodyPoseKeyframe(
    long             TimeMs,
    BodyPoseChannel  Channel,
    int              ChannelOrdinal,
    double           Value)
{
    public const double ValueMin = -1.0;
    public const double ValueMax = +1.0;
    public const long   TimeMin  =  0L;
    public const long   TimeMax  =  600_000L;  // 10 min hard cap per beat
}

public sealed record BodyPoseTrack(
    string                                                       Schema,
    string                                                       CharacterIdentityHashHex,
    long                                                         BeatIndex,
    System.Collections.Generic.IReadOnlyList<BodyPoseKeyframe>   Keyframes,
    long                                                         TotalDurationMs,
    string                                                       TrackHashBlake2bHex,
    string                                                       SignatureHex)
{
    public const string SchemaTag        = "cinema.performance.pose.track.v1";
    public const int    HashHexBytes     = 64;
    public const int    MinKeyframeCount = 2;     // need at least two to interpolate
    public const int    ChannelCount     = 12;
}

public sealed record PerformanceBundle(
    string                                                       Schema,
    string                                                       BeatId,
    long                                                         BeatIndex,
    string                                                       CharacterIdentityHashHex,
    string                                                       KitHashHex,
    string                                                       LipsyncScheduleContentIdHex,
    string                                                       PoseTrackHashHex,
    long                                                         TotalDurationMs,
    System.Collections.Generic.IReadOnlyList<string>             ReasonTrace,
    string                                                       BundleHashBlake2bHex,
    string                                                       SignatureHex)
{
    public const string SchemaTag           = "cinema.performance.bundle.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 3;  // kit + lipsync + pose
    public const long   DurationToleranceMs = 100; // lipsync vs pose drift cap
}
