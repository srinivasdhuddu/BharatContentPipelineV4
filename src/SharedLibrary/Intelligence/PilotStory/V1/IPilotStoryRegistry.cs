// Bharat Cinema OS · N32.1 · Universal PilotStory substrate · registry interface.
//
// Pilot-AGNOSTIC lookup contract. The universal kernel injects this
// interface and asks "for pilot-story <id>, which CharacterId / BlockingHint
// fills role <key>?". Implementations load signed PilotStoryBindingManifest
// artefacts from disk or memory and expose them through this contract.
//
// Vow-4 fail-closed: TryResolve* return false on unknown pilot-story id,
// unknown role key, or any verification failure — caller MUST handle the
// false branch (no silent fallback to a hardcoded literal).
//
// Reason-trace Ns = "cinema.pilot-story.registry".

namespace SharedLibrary.Intelligence.PilotStory.V1;

public interface IPilotStoryRegistry
{
    bool TryResolveCharacterId(string pilotStoryId, string roleKey, out string characterId);
    bool TryResolveBlockingHint(string pilotStoryId, string roleKey, out string blockingHint);
}
