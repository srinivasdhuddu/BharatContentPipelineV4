// Bharat Cinema OS · P-CLEAN S5 — Universal Story Registry seam.
//
// Replaces hard-coded fixed-row story matrices (storyboard, prompt template,
// first-output, story-bundle) in product code.
//
// Any story (legacy fixed-row, customer-supplied, generated) is addressed
// by an opaque `StoryId` string. Beat count and dial values flow as a
// sealed `StorySpec` record. The 9-dial values are referenced by ordinal
// so this seam stays decoupled from the dial enum module.
//
// Default DI binding: `NullStoryRegistry` (returns honest no-data).
//
// Ns: cinema.roster.story

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed record StorySpec(
    string StoryId,
    string Title,
    int BeatCount,
    int GenreOrdinal,
    int AudienceOrdinal,
    int ExperienceOrdinal,
    int FormatOrdinal,
    int DurationOrdinal,
    int LanguageOrdinal,
    int VoiceOrdinal,
    int ChannelOrdinal,
    int CulturalLaneOrdinal,
    System.Collections.Generic.IReadOnlyList<string> LeadCharacterIds,
    System.Collections.Generic.IReadOnlyDictionary<string, string> OpaqueAxes);

public interface IStoryRegistry
{
    System.Collections.Generic.IReadOnlyList<string> AllStoryIds { get; }
    StorySpec? TryGet(string storyId);
    bool Contains(string storyId);
}

public sealed class NullStoryRegistry : IStoryRegistry
{
    public System.Collections.Generic.IReadOnlyList<string> AllStoryIds
        => System.Array.Empty<string>();

    public StorySpec? TryGet(string storyId) => null;

    public bool Contains(string storyId) => false;
}
