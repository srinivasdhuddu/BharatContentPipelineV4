// Bharat Cinema OS · N1 sub-step N1.2 · RenderTierPermission record.
//
// Sealed record, primary-constructor only. Hash-only surface — no
// pixel / byte / frame / video field (Charter Rule 13 surveillance
// asserted by G-N1-12). Permission is a token, not a render output.

namespace SharedLibrary.Intelligence.Render.V1.Tier;

public sealed record RenderTierPermission(
    string Schema,
    string Tier,
    string TriggerPhrase,
    string UnlockedAtUtcIso,
    string FilmId,
    string PermissionHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.render.tier.v1";
}
