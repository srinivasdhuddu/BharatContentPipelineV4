// Bharat Cinema OS · Phase U sub-step U.2 · forbidden-literal manifest.
//
// Sealed signed record listing:
//   - The forbidden character / world / corpus literals (Charter Rule 13).
//   - The repo-relative path prefixes where those literals are PERMITTED
//     (FirstMovie pilot quarantine + the signed registry itself + tagged
//     legal/runbook comments).
//   - The comment-tag tokens that legitimise an isolated occurrence
//     inside otherwise-clean code (rare — only for AIM cross-reference
//     comments, e.g. "// AIM-REF: 13_INTERACTIVE_WORLDS §2.5 (krishna...)").
//
// The manifest is signed with the charter RSA triple (D=2753 E=17 N=3233)
// using the same NES pattern as FilmIdentityReceipt and CharacterRegistry.
//
// The scanner (ForbiddenLiteralScanner) walks the src/ tree, applies the
// manifest, and returns a stable list of LEAK sites (occurrences outside
// the allow-list). The Phase U U.2 lock gate signs the manifest, runs
// the scanner, and PINS the current leak count - making any future
// regression visible.
//
// Schema tag = "cinema.cast.registry.forbidden-literal-manifest.v1".
// Reason-trace Ns = "cinema.cast.registry.forbidden".

namespace SharedLibrary.Intelligence.Cast.V1.Registry;

using System.Collections.Generic;

public sealed record ForbiddenLiteralManifest(
    string                Schema,
    string                ManifestVersion,
    IReadOnlyList<string> ForbiddenLiterals,
    IReadOnlyList<string> AllowedPathPrefixes,
    IReadOnlyList<string> AllowedCommentTagTokens,
    string                ManifestHashBlake2b,
    string                SignatureHex)
{
    public const string SchemaTag = "cinema.cast.registry.forbidden-literal-manifest.v1";
}
