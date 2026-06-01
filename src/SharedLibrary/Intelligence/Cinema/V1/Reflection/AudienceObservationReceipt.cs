// Bharat Cinema OS - Phase E. Audience simulator receipt.
// Six simultaneous observer layers per roadmap DoD #2: conscious,
// emotional, subconscious, instinctive, philosophical, memory.
// Reason-trace cinema.reflect.audience.

namespace SharedLibrary.Intelligence.Cinema.V1.Reflection;

public sealed record AudienceObservationReceipt(
    string Schema,
    string JobId,
    double ConsciousResonance,
    double EmotionalResonance,
    double SubconsciousResonance,
    double InstinctiveResonance,
    double PhilosophicalResonance,
    double MemoryResonance,
    double AggregateResonance,
    string SourceCritiqueHashBlake2b,
    string SourceTensorHashBlake2b,
    string SourceRequestHashBlake2b,
    string ObservationHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.reflect.audience.v1";
}
