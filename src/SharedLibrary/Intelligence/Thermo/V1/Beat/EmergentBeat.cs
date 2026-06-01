// Bharat Cinema OS · E13.T4 — Emergent beat (signed primitive).

namespace SharedLibrary.Intelligence.Thermo.V1.Beat;

public sealed record EmergentBeat(
    string Schema,
    string RunId,
    int AtStepIndex,
    string NodeIdSource,
    string NodeIdTarget,
    long PressureDeltaMicro,
    string RasaSource,
    string RasaTarget,
    string ReasonTrace,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.thermo.beat.v1";
}
