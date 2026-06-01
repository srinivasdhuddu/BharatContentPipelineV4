// Bharat Cinema OS · E14.W3 — Discrete event v1.

namespace SharedLibrary.Intelligence.WorldSim.V1.Event;

public sealed record WorldEvent(
    string Schema,
    string RunId,
    string EventId,
    int AtTick,
    string Kind,
    string TargetEntityId,
    long MoodDeltaMicro,
    string PayloadHashBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.world.sim.event.v1";
}
