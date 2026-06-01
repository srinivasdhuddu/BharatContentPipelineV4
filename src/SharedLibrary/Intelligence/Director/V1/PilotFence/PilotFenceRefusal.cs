// Bharat Cinema OS · PilotFence substrate · PF-4 (refusal).
//
// Reason-trace Ns = "cinema.pf.refusal".

namespace SharedLibrary.Intelligence.Director.V1.PilotFence;

public sealed record PilotFenceRefusal(
    string  Schema,
    string  PilotId,
    string  ScannedAssembly,
    string  OffendingTypeFqn,
    string  RefusalReason,
    string  RecordHashBlake2b,
    string  SignatureHex)
{
    public const string SchemaTag = "cinema.pf.refusal.v1";
}
