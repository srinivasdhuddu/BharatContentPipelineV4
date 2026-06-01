// Bharat Cinema OS · Tier 6.5 · E42 SML→Pose bridge (V2 additive).
//
// V1 SmlMotionReceipt is an archetype-statistics receipt only. It cannot drive
// the BodyPoseChannel hooks consumed by PerformanceBundle / ENS today. This V2
// layer (Law 15 additive — V1 untouched) projects an SmlMotionReceipt onto a
// deterministic per-channel bias schedule that downstream pose authoring can
// fold into BodyPoseTrack keyframes.
//
// All math is closed-form (no LLM). Channel ordering is the canonical
// BodyPoseChannel enum 1..12.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Sml.V2;

public sealed record SmlPoseChannelBias(
    int    ChannelOrdinal,   // canonical BodyPoseChannel 1..12
    string ChannelName,
    double Bias)             // [-1.0, +1.0]
{
    public const double BiasMin = -1.0;
    public const double BiasMax = +1.0;
}

public sealed record SmlPoseProjection(
    string                           Schema,
    string                           ShotId,
    string                           EmbodimentId,
    int                              ArchetypeOrdinal,
    double                           ProjectionIntensity,    // [0,1] master gain
    string                           SourceMotionHashHex,    // SmlMotionReceipt.MotionHashBlake2b
    IReadOnlyList<SmlPoseChannelBias> ChannelBiases,         // 12 entries, sorted by ChannelOrdinal
    IReadOnlyList<string>            ReasonTrace,
    string                           ProjectionHashBlake2bHex,
    string                           SignatureHex)
{
    public const string SchemaTag           = "cinema.sml.pose.projection.v2";
    public const int    ChannelCount        = 12;
    public const int    MinReasonTraceCount = 3;
    public const int    HashHexBytes        = 64;
}
