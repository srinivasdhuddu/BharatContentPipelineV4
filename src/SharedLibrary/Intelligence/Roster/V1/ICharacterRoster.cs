// Bharat Cinema OS · P-CLEAN S5 — Universal Character Roster seam.
//
// Replaces hard-coded mythological-character identity rigs in product code.
// Any character (mythological, modern lead, brand mascot, generated NPC)
// is addressed by an opaque `CharacterId` string; visual / voice / locale
// axes flow as a sealed `CharacterAxioms` record.
//
// The product depends ONLY on this interface. Legacy POC adapters that
// shipped a hard-coded mythological roster live in the quarantine folder
// outside the .sln (extracted in P-CLEAN S6).
//
// Default DI binding: `NullCharacterRoster` (returns honest no-data).
//
// Ns: cinema.roster.character

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed record CharacterAxioms(
    string CharacterId,
    string DisplayName,
    string? VoiceFamilyTag,
    string? VisualReferenceUri,
    string? LocaleTag,
    string? Gender,
    string? AgeBand,
    System.Collections.Generic.IReadOnlyDictionary<string, string> OpaqueAxes);

public interface ICharacterRoster
{
    System.Collections.Generic.IReadOnlyList<string> AllCharacterIds { get; }
    CharacterAxioms? TryGet(string characterId);
    bool Contains(string characterId);
}

public sealed class NullCharacterRoster : ICharacterRoster
{
    public System.Collections.Generic.IReadOnlyList<string> AllCharacterIds
        => System.Array.Empty<string>();

    public CharacterAxioms? TryGet(string characterId) => null;

    public bool Contains(string characterId) => false;
}
