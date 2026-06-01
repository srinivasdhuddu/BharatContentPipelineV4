// Bharat Cinema OS · PilotFence substrate · PF-2.
//
// Generic inventory entry. One row per legacy/pilot source file. The
// type carries no product name — Path is just a string, ProjectName
// is just a string. First-Movie / SecondMovie identity lives entirely
// in the PilotFenceRule.PilotId field of the enclosing manifest.
//
// Reason-trace Ns = "cinema.pf.inventory.entry".

namespace SharedLibrary.Intelligence.Director.V1.PilotFence;

public sealed record PilotFenceInventoryEntry(
    string  Schema,
    string  RelativePath,
    string  ProjectName,
    string  SymbolKind)
{
    public const string SchemaTag = "cinema.pf.inventory.entry.v1";
}
