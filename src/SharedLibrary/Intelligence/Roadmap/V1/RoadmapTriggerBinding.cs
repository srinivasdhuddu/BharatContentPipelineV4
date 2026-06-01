// Bharat Cinema OS · Roadmap trigger-phrase binding (signed).
//
// Each binding pins ONE roadmap phase from
// BharatCinemaOSAIM/09_ROADMAP.md to:
//
//   - RoadmapCode    : "A", "A.B", "A.B+", "A.C", "A.D", "A.E", "A.F",
//                      "B", "C", "D", or "DEPLOY".
//   - PhaseLabel     : short human-readable phase label (no pilot
//                      literals).
//   - TriggerPhrase  : the exact trigger phrase (charter rule #2),
//                      or "PENDING" when the phase trigger is
//                      not yet specified by brother.
//   - Specified      : true iff TriggerPhrase is the locked exact
//                      phrase; false iff TriggerPhrase == "PENDING".
//
// Charter contract being pinned (vow rule #2):
//   "Trigger phrases only. User-supplied exact phrases gate
//    transitions" — any drift in any pinned trigger phrase
//    tampers this binding's signature.
//
// NES pattern: canonical JSON -> Blake2b-256 -> textbook RSA
// modular sign.  Schema = "rcos.roadmap.trigger.binding.v1".
//
// Reason-trace Ns = "rcos.roadmap.trigger.binding".

namespace SharedLibrary.Intelligence.Roadmap.V1;

public sealed record RoadmapTriggerBinding(
    string Schema,
    string RoadmapCode,
    string PhaseLabel,
    string TriggerPhrase,
    bool   Specified,
    string BindingHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag       = "rcos.roadmap.trigger.binding.v1";
    public const string PendingSentinel  = "PENDING";
}
