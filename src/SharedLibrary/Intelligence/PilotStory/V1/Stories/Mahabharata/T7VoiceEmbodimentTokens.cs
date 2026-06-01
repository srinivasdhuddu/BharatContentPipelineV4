// Bharat Cinema OS · N32.2 · T7 pilot-story voice-embodiment tokens.
//
// Lives under `src/SharedLibrary/Intelligence/PilotStory/V1/Stories/
// Mahabharata/` (path-prefix exempt in
// UniversalDustAuditCensus.StoryNamespacePathPrefixes, N32.1 extension).
// Centralises the bare voice-embodiment string tokens that
// EspVoiceVerseRenderer accepted and that downstream signed
// VoiceVerseReceipt instances may store in their `EmbodimentId` field.
//
// Universal kernel sites consume these via T7Voice.AllEmbodiments instead
// of hardcoding the literals.
//
// Reason-trace Ns = "cinema.pilot-story.binding.t7.voice".

namespace SharedLibrary.Intelligence.PilotStory.V1;

using System.Collections.Immutable;

public static class T7VoiceEmbodimentTokens
{
    public const string Ns = "cinema.pilot-story.binding.t7.voice";

    public const string Hero       = "krishna";   // FORBIDDEN-LITERAL-ALLOWED: T7-binding voice-embodiment token under PilotStory exemption path.
    public const string Antagonist = "arjuna";    // FORBIDDEN-LITERAL-ALLOWED: T7-binding voice-embodiment token under PilotStory exemption path.

    /// <summary>Pilot-side tokens (excludes the universal "narrator" embodiment).</summary>
    public static readonly ImmutableArray<string> AllPilotEmbodiments =
        ImmutableArray.Create(Antagonist, Hero);
}
