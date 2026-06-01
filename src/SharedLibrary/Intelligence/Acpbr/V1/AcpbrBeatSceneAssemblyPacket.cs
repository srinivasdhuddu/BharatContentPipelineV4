// Bharat Cinema OS · Tier 9.4 · BeatSceneAssemblyPacket record.
// One signed unit per beat = render-instruction + lighting-directive + fog-directive.
// The "ready-to-execute" envelope a Blender consumer reads to know
// EVERYTHING needed to render one beat without consulting upstream packets.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrBeatScene(
    long                          BeatId,
    AcpbrRenderInstruction        Render,
    AcpbrLightingDirective        Lighting,
    AcpbrWorldFogDirective        Fog);

public sealed record AcpbrBeatSceneAssemblyPacket(
    string                              Schema,
    string                              MovieId,
    long                                BeatCount,
    IReadOnlyList<AcpbrBeatScene>       Scenes,
    IReadOnlyList<string>               ReasonTrace,
    string                              SourceRenderPacketHashHex,
    string                              SourceLightingPacketHashHex,
    string                              SourceFogPacketHashHex,
    string                              PacketHashBlake2bHex,
    string                              SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.beat.scene.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 4;
}
