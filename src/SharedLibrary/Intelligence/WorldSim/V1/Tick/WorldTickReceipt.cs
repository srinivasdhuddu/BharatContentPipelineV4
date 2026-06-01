// Bharat Cinema OS · E14.W4 — World tick receipt.

namespace SharedLibrary.Intelligence.WorldSim.V1.Tick;

public sealed record WorldTickReceipt(
    string Schema,
    string RunId,
    int FromTick,
    int ToTick,
    string FromStateHashBlake2b,
    string ToStateHashBlake2b,
    string EventsMerkleHashBlake2b,
    int EventCount,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.world.sim.tick.v1";
}
