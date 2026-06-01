// Bharat Cinema OS · N32 Wave N32.1 — Universal Cinema-OS Pilot-Story Registry substrate.
//
// Sealed record carrying ONE role->identity binding for a pilot story cell.
// The kernel only sees opaque strings here; the literal values are supplied
// by a manifest that lives under the story-namespace exemption path.
//
// Schema tag    = "cinema.pilot-story.role-binding.v1"
// Reason-trace Ns = "cinema.pilot-story.role-binding"

namespace SharedLibrary.Intelligence.PilotStory.V1;

public sealed record PilotStoryRoleBinding(
    string Schema,
    string RoleKey,
    string CharacterId,
    string BlockingHint,
    string EntryHashBlake2b)
{
    public const string SchemaTag = "cinema.pilot-story.role-binding.v1";
}
