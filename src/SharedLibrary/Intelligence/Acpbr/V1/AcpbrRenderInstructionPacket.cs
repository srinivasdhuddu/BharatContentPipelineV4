// Bharat Cinema OS · Tier 9.1 · ACPBR Render Instruction Packet record.
// Per-beat render-side parameter packet derived from the signed physics field
// + regen-strategy plan. Bridges the consciousness/physics arc into concrete
// render-engine parameters (Blender-friendly: bloom, ambient warmth, camera
// shake/dolly, frame duration, subject scale pulse).

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrRenderInstruction(
    long                   BeatId,
    double                 FrameDurationMultiplier,  // from time-dilation, [0.25, 4.0]
    double                 BloomStrength,            // [0, 2.0]
    double                 WorldAmbientWarmth,       // [-1, 1] (negative=cool, positive=warm)
    double                 CameraShakeAmplitude,     // [0, 0.5]
    double                 CameraDollyPullFactor,    // [0, 1]
    double                 SubjectScalePulseFactor,  // [0, 0.2]
    string                 PrimaryAction,            // mirrored from regen plan
    IReadOnlyList<string>  AdjunctActions);          // mirrored from regen plan

public sealed record AcpbrRenderInstructionPacket(
    string                                  Schema,
    string                                  MovieId,
    long                                    BeatCount,
    IReadOnlyList<AcpbrRenderInstruction>   Instructions,
    IReadOnlyList<string>                   ReasonTrace,
    string                                  SourceMovieV5HashHex,
    string                                  SourceRegenPlanHashHex,
    string                                  PacketHashBlake2bHex,
    string                                  SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.render.packet.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 4;

    // Per-parameter ranges (locked).
    public static (double lo, double hi) RangeOf(string param) => param switch
    {
        "FrameDurationMultiplier" => (0.25, 4.0),
        "BloomStrength"           => (0.0,  2.0),
        "WorldAmbientWarmth"      => (-1.0, 1.0),
        "CameraShakeAmplitude"    => (0.0,  0.5),
        "CameraDollyPullFactor"   => (0.0,  1.0),
        "SubjectScalePulseFactor" => (0.0,  0.2),
        _                          => (0.0,  0.0),
    };
}
