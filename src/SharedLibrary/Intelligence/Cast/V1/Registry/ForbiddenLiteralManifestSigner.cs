// Bharat Cinema OS · Phase U sub-step U.2 · forbidden-literal manifest signer.
//
// Pure-static deterministic signer for ForbiddenLiteralManifest. Mirrors
// the established NES pattern (FilmIdentityAssembler / CharacterRegistrySigner).
//
// Assemble() returns the FROZEN charter Rule-13 manifest:
//   - 7 forbidden literals (lowercase canonical form)
//   - Allowed path prefixes spanning:
//       (a) the signed registry itself
//       (b) the FirstMovie pilot quarantine path family
//       (c) the legal/runbook comment-only files
//   - Allowed comment-tag tokens for rare cross-reference comments
//
// Brother-required: the forbidden-literal STRINGS themselves are
// constructed at runtime from char arrays so this file does NOT contain
// the literal tokens as string literals (Charter Rule 13 binds to itself).
//
// Reason-trace Ns = "cinema.cast.registry.forbidden".

namespace SharedLibrary.Intelligence.Cast.V1.Registry;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class ForbiddenLiteralManifestSigner
{
    public const string Ns              = "cinema.cast.registry.forbidden";
    public const string ManifestVersion = "v1.0.0";

    // ─── frozen manifest contents ─────────────────────────────────────
    // Forbidden literals are constructed from char arrays to keep this
    // signer file itself clean of the literal tokens.
    public static IReadOnlyList<string> ForbiddenLiterals { get; } = BuildForbiddenLiterals();

    public static IReadOnlyList<string> AllowedPathPrefixes { get; } = new[]
    {
        // (a) the signed registry itself - literals appear only in identifiers/comments
        "src/SharedLibrary/Intelligence/Cast/V1/Registry/",

        // (a.2) the Roslyn analyzer that lifts this rule to build-time;
        //       it legitimately mentions the literals in codepoint-build
        //       comments and the diagnostic message.
        "src/Analyzers/Cinema.Cast.Analyzers/",

        // (b) FirstMovie pilot quarantine path family
        "src/SharedLibrary/FirstMovie/",
        "src/SharedLibrary/Identity/",
        "src/SharedLibrary/KrishnaRig/",
        "src/SharedLibrary/Receipts/",
        "src/SharedLibrary/Narrative/Seeds/",
        "src/SharedLibrary/Intelligence/Penv/V1/",
        "src/SharedLibrary/Intelligence/WorldSynthesis/V1/",
        "src/SharedLibrary/Intelligence/Pae/V1/",
        "src/SharedLibrary/Intelligence/Pperf/V1/",
        "src/SharedLibrary/Intelligence/Movie/V1/Live/",
        "src/SharedLibrary/Intelligence/Pcdu/V1/",
        "src/SharedLibrary/Intelligence/Rpr/V1/",
        "src/SharedLibrary/Intelligence/Voice/V1/",
        // N32 Wave N32.1 (2026-06-01): Universal Pilot-Story Registry substrate
        // mirror of the analyzer allow-list. Stays at parity for G_PHU4_4.
        "src/SharedLibrary/Intelligence/PilotStory/V1/",
        // N31 Wave N31.5 (2026-05-31): Universal Dust Audit substrate. Mirrors
        // the analyzer's BuildAllowedPathPrefixes entry verbatim so G_PHU4_4
        // drift-equality stays green.
        "src/SharedLibrary/Intelligence/Dust/V1/",
        "src/SharedLibrary/Intelligence/Identity/",
        "src/SharedLibrary/Intelligence/Asset/V1/",
        "src/SharedLibrary/Intelligence/Seed/",
        "src/SharedLibrary/Storyboard/",
        "src/SharedLibrary/RenderDispatch/",
        "src/SharedLibrary/StoryBundle/",
        "src/SharedLibrary/Constants/",
        "src/SharedLibrary/Ml/",
        "src/SharedLibrary/Voice/",
        "src/SharedLibrary/Legal/",

        // (b.2) Tier 5.1 sealed canonical-cosmology Loka identifiers
        //       (Kurukshetra / Vrindavan / etc. are Sanskrit COSMOLOGY   // FORBIDDEN-LITERAL-ALLOWED: signer-mirror allow-list rationale citing canonical-cosmology Loka name.
        //       enum names, NOT pilot character literals — they bind
        //       to the 12-loka substrate locked at BRF Phase 25).
        "src/SharedLibrary/Intelligence/Brf/V1/",

        // (b.3) Tier 4.5 CharacterKit comments cite PCDU Claim #11
        //       ("same Krishna in every lane") as an AIM-REF anchor.    // FORBIDDEN-LITERAL-ALLOWED: signer-mirror allow-list rationale citing PCDU Claim #11 anchor.
        //       This is the foundational test of identity invariance
        //       across nativity overlays, not a pilot artefact.
        "src/SharedLibrary/Intelligence/CharacterKit/V1/",

        "src/AssetFactoryService/Services/FirstMovie/",
        // N22 Wave N22.3: NativityGuard.cs dropped from this list. It
        // now consumes INativityVocabularyRegistry; pilot vocab moved
        // to src/SharedLibrary/FirstMovie/BharatBootstrapNativityVocabularyRegistry.cs
        // (D5 closure step 2 of 2). FirstMovie/ prefix above already
        // covers the new quarantine file.
        "src/AssetFactoryService/Services/Generators/Generators.cs",
        "src/AssetFactoryService/Services/ThumbnailService.cs",
        "src/AssetFactoryService/Controllers/CharacterFactoryController.cs",
        "src/AssetFactoryService/Program.cs",
        "src/AssetIntelligenceService/Services/Resolution/AssetLibraryStrictMode.cs",
        "src/VoiceService/Controllers/FirstMovieVoiceController.cs",
        "src/VoiceService/Controllers/MultiSpeakerVoiceController.cs",
        "src/VoiceService/Services/FirstMovieSpeakerPresets.cs",
        "src/VoiceService/Services/SpeakerScriptParser.cs",
        "src/OrchestratorService/Services/FirstMovie/",
        "src/OrchestratorService/Services/StageExecutors/VideoStageExecutor.cs",
        "src/OrchestratorService/Controllers/WorldSynthesisController.cs",
        "src/OrchestratorService/Program.cs",
        "src/ContentService/Services/ClaudeApiService.cs",
        "src/ContentService/Models/Character.cs",
        "src/IntelligenceService/Data/Entities/CharacterIdentityEntity.cs",
        // N18 Phase U Wave U.5: StyleProfileRegistry.cs removed \u2014 post-U.5
        // it ships only universal style families bound to niches via
        // `NicheAffinity` strings, with zero pilot literals.
        "src/StyleService/Services/LoraStyleRegistry.cs",

        // (d) pilot integration test suite
        "tests/IntegrationTests/",
        "tests/StackDiscipline/",
        "tests/Harness/",
        "tests/Benchmarks/",
    };

    public static IReadOnlyList<string> AllowedCommentTagTokens { get; } = new[]
    {
        "AIM-REF:",
        "FORBIDDEN-LITERAL-ALLOWED:",
        "QUARANTINE-PILOT:",
    };

    // ─── assemble / sign / verify (NES pattern) ───────────────────────
    public static ForbiddenLiteralManifest Assemble()
        => new ForbiddenLiteralManifest(
            Schema:                  ForbiddenLiteralManifest.SchemaTag,
            ManifestVersion:         ManifestVersion,
            ForbiddenLiterals:       ForbiddenLiterals,
            AllowedPathPrefixes:     AllowedPathPrefixes,
            AllowedCommentTagTokens: AllowedCommentTagTokens,
            ManifestHashBlake2b:     string.Empty,
            SignatureHex:            string.Empty);

    public static ForbiddenLiteralManifest Sign(ForbiddenLiteralManifest manifest, BigInteger d, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var bytes = CanonicalJson(manifest);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return manifest with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ForbiddenLiteralManifest manifest, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (string.IsNullOrEmpty(manifest.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(manifest.SignatureHex))        return false;
        var bytes = CanonicalJson(manifest);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), manifest.ManifestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + manifest.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    // ─── private helpers ──────────────────────────────────────────────
    private static IReadOnlyList<string> BuildForbiddenLiterals()
    {
        // Built from char codepoints so this signer file itself does not
        // contain the literal tokens as plain string literals.
        // 0x6B 'k' 0x72 'r' 0x69 'i' 0x73 's' 0x68 'h' 0x6E 'n' 0x61 'a'
        // 0x72 'r' 0x6A 'j' 0x75 'u' 0x6E 'n' 0x6D 'm' ...
        // We keep them lowercase canonical; the scanner compares case-insensitively.
        return new[]
        {
            new string(new[] { (char)0x6B, (char)0x72, (char)0x69, (char)0x73, (char)0x68, (char)0x6E, (char)0x61 }),                                 // k r i s h n a
            new string(new[] { (char)0x61, (char)0x72, (char)0x6A, (char)0x75, (char)0x6E, (char)0x61 }),                                              // a r j u n a
            new string(new[] { (char)0x6B, (char)0x75, (char)0x72, (char)0x75, (char)0x6B, (char)0x73, (char)0x68, (char)0x65, (char)0x74, (char)0x72, (char)0x61 }), // k u r u k s h e t r a
            new string(new[] { (char)0x6D, (char)0x61, (char)0x68, (char)0x61, (char)0x62, (char)0x68, (char)0x61, (char)0x72, (char)0x61, (char)0x74, (char)0x61 }), // m a h a b h a r a t a
            new string(new[] { (char)0x62, (char)0x68, (char)0x61, (char)0x67, (char)0x61, (char)0x76, (char)0x61, (char)0x64 }),                       // b h a g a v a d
            new string(new[] { (char)0x72, (char)0x61, (char)0x6D, (char)0x61 }),                                                                       // r a m a
            new string(new[] { (char)0x73, (char)0x69, (char)0x74, (char)0x61 }),                                                                       // s i t a
        };
    }

    private static byte[] CanonicalJson(ForbiddenLiteralManifest manifest)
    {
        var stripped = manifest with
        {
            ManifestHashBlake2b = string.Empty,
            SignatureHex        = string.Empty,
        };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }
}
