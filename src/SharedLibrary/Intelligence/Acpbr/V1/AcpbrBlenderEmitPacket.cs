// Bharat Cinema OS · Tier 10.1 · Blender Script Emitter Packet record.
// C#-side emitter that turns a signed AcpbrBeatSceneAssemblyPacket into a
// deterministic Python script string per beat that a Blender headless
// runner can execute. STAGE-1 build only — no real pixel binding.
// The script text + packet hash are signed together so any tamper of either
// side breaks verification.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrBlenderBeatScript(
    long   BeatId,
    string PythonText);

public sealed record AcpbrBlenderEmitPacket(
    string                                Schema,
    string                                MovieId,
    long                                  BeatCount,
    IReadOnlyList<AcpbrBlenderBeatScript> Scripts,
    IReadOnlyList<string>                 ReasonTrace,
    string                                SourceSceneAssemblyHashHex,
    string                                PacketHashBlake2bHex,
    string                                SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.blender.emit.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 3;
}
