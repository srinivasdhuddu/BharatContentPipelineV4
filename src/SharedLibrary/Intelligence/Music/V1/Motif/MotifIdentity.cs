// Bharat Cinema OS · E7.M1 — Motif identity (signed).
//
// One signed identity record per owned-IP motif. Schema v1. Pure
// data; signed via MotifIdentitySigner.
//
// The identity is the deterministic primitive that feeds M2 (procedural
// orchestrator), M3 (stem renderer), M4 (mixer) and is echoed by M5
// (music receipt) as a verified provenance fact.

namespace SharedLibrary.Intelligence.Music.V1.Motif;

public sealed record MotifIdentity(
    string Schema,
    string MotifId,
    string Name,
    string Raga,
    string Tala,
    string MoodTag,
    string IntentTag,
    string SourceFamily,
    string NotesCanonical,
    string MotifHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.music.motif.identity.v1";
}
