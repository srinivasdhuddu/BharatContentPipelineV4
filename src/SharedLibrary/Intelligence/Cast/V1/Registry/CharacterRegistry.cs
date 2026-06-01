// Bharat Cinema OS · Phase U (Universal Cast Substrate) · skeleton container.
//
// Sealed record holding the full character roster + the registry-level
// canonical hash + signature. Every Half-A call site that previously
// performed string-equality on a character name MUST be refactored to
// look up an IdentityHash from this registry (TASK_PHASE_U §5).
//
// Empty-skeleton state is intentional: the V6n landing lays the
// foundation; per-character entries land as the 150-site refactor
// proceeds (multi-day, not overnight - Law 18 honest).
//
// Schema tag = "cinema.cast.registry.v1".
// Reason-trace Ns = "cinema.cast.registry".

namespace SharedLibrary.Intelligence.Cast.V1.Registry;

using System.Collections.Generic;

public sealed record CharacterRegistry(
    string                                 Schema,
    string                                 RegistryVersion,
    IReadOnlyList<CharacterRegistryEntry>  Entries,
    string                                 RegistryHashBlake2b,
    string                                 SignatureHex)
{
    public const string SchemaTag = "cinema.cast.registry.v1";
}
