// Bharat Cinema OS · E14.W5 — World run timeline receipt.

namespace SharedLibrary.Intelligence.WorldSim.V1.Run;

public sealed record WorldRunTimelineReceipt(
    string Schema,
    string RunId,
    int FromTick,
    int ToTick,
    string TicksMerkleHashBlake2b,
    int TickCount,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.world.sim.run.v1";
}
