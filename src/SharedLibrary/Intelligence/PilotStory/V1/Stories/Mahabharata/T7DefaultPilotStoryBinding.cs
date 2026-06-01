// Bharat Cinema OS · N32.1 · T7 pilot-story default binding.
//
// This file lives under `src/SharedLibrary/Intelligence/PilotStory/V1/
// Stories/Mahabharata/` (path-prefix exempt in
// UniversalDustAuditCensus.StoryNamespacePathPrefixes, N32.1 extension)
// even though its C# namespace stays flat at PilotStory.V1 so the existing
// Phase-U ForbiddenLiteralAnalyzer does not see a forbidden identifier in
// the file-namespace line.  The folder is the architectural home; the
// namespace is the consumer-stable contract.
//
// It is the ONE legitimate home for the T7 pilot-story's three pilot-token
// constants — every other consumer in the universal kernel must look these
// up through IPilotStoryRegistry instead of spelling them as in-source
// constants.
//
// Reason-trace Ns = "cinema.pilot-story.binding.t7".

namespace SharedLibrary.Intelligence.PilotStory.V1;

using System.Collections.Generic;
using System.Numerics;

public static class T7DefaultPilotStoryBinding
{
    public const string Ns           = "cinema.pilot-story.binding.t7";
    public const string PilotStoryId = "t7";

    // Canonical role -> (CharacterId, BlockingHint) for the T7/N12/F1 cell.
    // CharacterIds are opaque registry handles (cast-registry IdentityHash
    // would substitute these once the full CharacterRegistry is loaded).
    // BlockingHints are the asset-kind labels CinematicSceneBpyScript +
    // T7AssetEntry.Kind already emit; centralising them here is the
    // first step toward making those callers pilot-agnostic.
    public const string HeroCharacterId         = "char.krishna";                  // FORBIDDEN-LITERAL-ALLOWED: T7 hero character id under Stories/Mahabharata/.
    public const string HeroBlockingHint        = "krishna-character";             // FORBIDDEN-LITERAL-ALLOWED: T7 hero blocking hint under Stories/Mahabharata/.
    public const string AntagonistCharacterId   = "char.arjuna";                   // FORBIDDEN-LITERAL-ALLOWED: T7 antagonist character id under Stories/Mahabharata/.
    public const string AntagonistBlockingHint  = "arjuna-character";              // FORBIDDEN-LITERAL-ALLOWED: T7 antagonist blocking hint under Stories/Mahabharata/.
    public const string EnvironmentCharacterId  = "env.kurukshetra";               // FORBIDDEN-LITERAL-ALLOWED: T7 environment character id under Stories/Mahabharata/.
    public const string EnvironmentBlockingHint = "kurukshetra-environment";       // FORBIDDEN-LITERAL-ALLOWED: T7 environment blocking hint under Stories/Mahabharata/.

    /// <summary>Builds + signs the canonical T7 binding manifest.</summary>
    public static PilotStoryBindingManifest BuildCanonical(BigInteger d, BigInteger n)
    {
        var rawBindings = new List<PilotStoryRoleBinding>
        {
            new(PilotStoryRoleBinding.SchemaTag, PilotStoryRoleKeys.Antagonist,  AntagonistCharacterId,  AntagonistBlockingHint,  ""),
            new(PilotStoryRoleBinding.SchemaTag, PilotStoryRoleKeys.Environment, EnvironmentCharacterId, EnvironmentBlockingHint, ""),
            new(PilotStoryRoleBinding.SchemaTag, PilotStoryRoleKeys.Hero,        HeroCharacterId,        HeroBlockingHint,        ""),
        };

        var signed = new List<PilotStoryRoleBinding>(rawBindings.Count);
        foreach (var b in rawBindings)
            signed.Add(PilotStoryBindingManifestSigner.SignBinding(b));

        // Strict ascending Ordinal by RoleKey: antagonist < environment < hero.
        signed.Sort((a, b) => string.CompareOrdinal(a.RoleKey, b.RoleKey));

        var unsigned = new PilotStoryBindingManifest(
            Schema:              PilotStoryBindingManifest.SchemaTag,
            PilotStoryId:        PilotStoryId,
            BindingCount:        signed.Count,
            Bindings:            signed,
            ManifestHashBlake2b: string.Empty,
            SignatureHex:        string.Empty);

        return PilotStoryBindingManifestSigner.Sign(unsigned, d, n);
    }
}
