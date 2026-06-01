// Bharat Cinema OS · Phase U sub-step U.4 · Roslyn analyzer.
//
// Lifts the Phase U.2/U.3 scanner rule to build-time. Walks every
// SyntaxTree's source text line-by-line and reports diagnostic
// BCO001 on any line that contains a forbidden proper-noun literal
// as a whole word, UNLESS:
//   (a) the SyntaxTree's file path starts with an allowed prefix, OR
//   (b) the line carries one of the allowed comment tags.
//
// Parity contract (enforced by PhaseURoslynAnalyzerLockGate):
//   - Forbidden literal list MUST equal the signed manifest's list.
//   - Allowed comment-tag tokens MUST equal the signed manifest's list.
//   - Allowed path prefixes MUST equal the signed manifest's list.
//   - Word-boundary semantics MUST equal ForbiddenLiteralScanner.
//
// This file is constructed so as to never spell any of the forbidden
// literals itself — tokens are built from char codepoints inside
// BuildForbiddenLiterals(), mirroring ForbiddenLiteralManifestSigner.
//
// Reason-trace Ns = "cinema.cast.analyzer.forbidden".
// Diagnostic id  = "BCO001".

namespace Cinema.Cast.Analyzers;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ForbiddenLiteralAnalyzer : DiagnosticAnalyzer
{
    public const string Ns           = "cinema.cast.analyzer.forbidden";
    public const string DiagnosticId = "BCO001";

    private static readonly LocalizableString Title       = "Forbidden character literal";
    private static readonly LocalizableString MessageFmt  = "Forbidden proper-noun literal '{0}' must not appear in source code outside the signed allow-list. Use the signed CharacterRegistry or add an allow-tag (AIM-REF: / FORBIDDEN-LITERAL-ALLOWED: / QUARANTINE-PILOT:) on this line. Reason-trace Ns=" + Ns;
    private static readonly LocalizableString Description = "Charter Rule 13: proper-noun character literals are only permitted inside the signed registry, behind allow-tagged comments, or under the FirstMovie quarantine. This rule mirrors the Phase U.2 / U.3 scanner.";
    private const string Category = "BharatCinema.Cast";

    // U.6 hardening (2026-05-30): severity raised Warning -> Error.
    // After Phase U.3 closed at leak-count=0, the green state is now
    // permanently defended at compile time. Any future drift produces
    // a build break, not a soft warning. Pinned by G_PHU4_9.
    private static readonly DiagnosticDescriptor Rule = new(
        id:                  DiagnosticId,
        title:               Title,
        messageFormat:       MessageFmt,
        category:            Category,
        defaultSeverity:     DiagnosticSeverity.Error,
        isEnabledByDefault:  true,
        description:         Description,
        helpLinkUri:         "");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
        => ImmutableArray.Create(Rule);

    public static IReadOnlyList<string> ForbiddenLiterals { get; } = BuildForbiddenLiterals();

    public static IReadOnlyList<string> AllowedCommentTagTokens { get; } = new[]
    {
        "AIM-REF:",
        "FORBIDDEN-LITERAL-ALLOWED:",
        "QUARANTINE-PILOT:",
    };

    public static IReadOnlyList<string> AllowedPathPrefixes { get; } = BuildAllowedPathPrefixes();

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxTreeAction(AnalyzeTree);
    }

    private static void AnalyzeTree(SyntaxTreeAnalysisContext context)
    {
        var tree = context.Tree;
        var path = tree.FilePath ?? string.Empty;
        if (IsAllowedPath(path)) return;

        var text = tree.GetText(context.CancellationToken);
        for (int lineIdx = 0; lineIdx < text.Lines.Count; lineIdx++)
        {
            var line     = text.Lines[lineIdx];
            var lineText = line.ToString();
            if (HasAllowedTag(lineText)) continue;

            foreach (var literal in ForbiddenLiterals)
            {
                int found = IndexOfWholeWord(lineText, literal);
                if (found < 0) continue;

                var span     = new TextSpan(line.Start + found, literal.Length);
                var location = Location.Create(tree, span);
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, literal));
            }
        }
    }

    // ─── path allow-list ─────────────────────────────────────────────
    // Path comparison: normalise the file path to forward-slash, strip
    // everything up to the literal "src/" segment, then prefix-match
    // case-insensitively against AllowedPathPrefixes. We do not require
    // knowledge of the repo root on disk — the marker is the segment
    // "src/" anywhere in the path.
    private static bool IsAllowedPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var norm = path.Replace('\\', '/');

        int srcIdx   = norm.IndexOf("/src/",   StringComparison.OrdinalIgnoreCase);
        int testsIdx = norm.IndexOf("/tests/", StringComparison.OrdinalIgnoreCase);
        int anchor;
        if (srcIdx >= 0 && testsIdx >= 0)   anchor = Math.Min(srcIdx, testsIdx);
        else if (srcIdx >= 0)               anchor = srcIdx;
        else if (testsIdx >= 0)             anchor = testsIdx;
        else                                anchor = -1;

        string rel;
        if (anchor >= 0)
        {
            rel = norm.Substring(anchor + 1); // "src/..." or "tests/..."
        }
        else if (norm.StartsWith("src/",   StringComparison.OrdinalIgnoreCase) ||
                 norm.StartsWith("tests/", StringComparison.OrdinalIgnoreCase))
        {
            rel = norm;
        }
        else
        {
            return false;
        }

        foreach (var prefix in AllowedPathPrefixes)
        {
            if (rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static bool HasAllowedTag(string line)
    {
        foreach (var tag in AllowedCommentTagTokens)
        {
            if (line.IndexOf(tag, StringComparison.Ordinal) >= 0) return true;
        }
        return false;
    }

    // ASCII-letter word-boundary search. Returns index or -1.
    private static int IndexOfWholeWord(string line, string token)
    {
        if (string.IsNullOrEmpty(token)) return -1;
        int i = 0;
        while (i <= line.Length - token.Length)
        {
            int idx = line.IndexOf(token, i, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return -1;
            bool leftOk  = idx == 0 || !IsAsciiLetter(line[idx - 1]);
            int  endIdx  = idx + token.Length;
            bool rightOk = endIdx == line.Length || !IsAsciiLetter(line[endIdx]);
            if (leftOk && rightOk) return idx;
            i = idx + 1;
        }
        return -1;
    }

    private static bool IsAsciiLetter(char c)
        => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

    // ─── codepoint-built forbidden literals (file stays clean) ───────
    // Produces, in order: krishna, arjuna, kurukshetra, mahabharata,   // FORBIDDEN-LITERAL-ALLOWED: kernel self-documentation of the 7-token output order.
    // bhagavad, rama, sita. Must match ForbiddenLiteralManifestSigner. // FORBIDDEN-LITERAL-ALLOWED: kernel self-documentation (continued) of the 7-token output order.
    private static IReadOnlyList<string> BuildForbiddenLiterals()
    {
        var literals = new List<string>
        {
            FromCodes(0x6B, 0x72, 0x69, 0x73, 0x68, 0x6E, 0x61),                         // k r i s h n a
            FromCodes(0x61, 0x72, 0x6A, 0x75, 0x6E, 0x61),                               // a r j u n a
            FromCodes(0x6B, 0x75, 0x72, 0x75, 0x6B, 0x73, 0x68, 0x65, 0x74, 0x72, 0x61), // k u r u k s h e t r a
            FromCodes(0x6D, 0x61, 0x68, 0x61, 0x62, 0x68, 0x61, 0x72, 0x61, 0x74, 0x61), // m a h a b h a r a t a
            FromCodes(0x62, 0x68, 0x61, 0x67, 0x61, 0x76, 0x61, 0x64),                   // b h a g a v a d
            FromCodes(0x72, 0x61, 0x6D, 0x61),                                           // r a m a
            FromCodes(0x73, 0x69, 0x74, 0x61),                                           // s i t a
        };
        return literals.AsReadOnly();
    }

    private static string FromCodes(params int[] codes)
    {
        var chars = new char[codes.Length];
        for (int i = 0; i < codes.Length; i++) chars[i] = (char)codes[i];
        return new string(chars);
    }

    // ─── path prefix allow-list (mirrors the signed manifest exactly) ─
    // Source of truth: ForbiddenLiteralManifestSigner.AllowedPathPrefixes
    // in SharedLibrary. The PhaseURoslynAnalyzerLockGate's G_PHU4_4 test
    // catches drift between these two lists.
    private static IReadOnlyList<string> BuildAllowedPathPrefixes() => new[]
    {
        // (a) registry self-allow
        "src/SharedLibrary/Intelligence/Cast/V1/Registry/",

        // (a.2) the analyzer itself (this file)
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
        // N32 Wave N32.1 (2026-06-01): Universal Pilot-Story Registry substrate.
        // The factory under the Stories/<story-id>/ exemption path legitimately   // FORBIDDEN-LITERAL-ALLOWED: allow-list rationale text — not a pilot identifier.
        // names the T7 pilot tokens once; every other consumer routes through
        // IPilotStoryRegistry.
        "src/SharedLibrary/Intelligence/PilotStory/V1/",
        // N31 Wave N31.5 (2026-05-31): Universal Dust Audit substrate. The
        // census file MUST mention the 7 pilot tokens to count them and
        // names the 27 baseline file paths verbatim. Mirror of the
        // Cast/V1/Registry/ analyzer-self-allow above.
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
        //       (Kurukshetra / Vrindavan / etc. are Sanskrit COSMOLOGY   // FORBIDDEN-LITERAL-ALLOWED: allow-list rationale citing canonical-cosmology Loka name.
        //       enum names, NOT pilot character literals — they bind
        //       to the 12-loka substrate locked at BRF Phase 25).
        "src/SharedLibrary/Intelligence/Brf/V1/",

        // (b.3) Tier 4.5 CharacterKit comments cite PCDU Claim #11
        //       ("same Krishna in every lane") as an AIM-REF anchor.    // FORBIDDEN-LITERAL-ALLOWED: allow-list rationale citing PCDU Claim #11 anchor.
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
        // N18 Phase U Wave U.5: `StyleProfileRegistry.cs` dropped from
        // this allow-list. Post-U.5 it ships only universal style
        // families (warm rural cartoon, noir ink, mythic painterly,
        // kids storybook, documentary realist) bound to niches via
        // `NicheAffinity` strings \u2014 no pilot literals remain.
        //
        // `LoraStyleRegistry.cs` stays allow-listed for ONE reason: it
        // cites a Wikipedia Commons URL of Raja Ravi Varma's real
        // painting "Shri Krishna as Ambassador" as a sample image for   // FORBIDDEN-LITERAL-ALLOWED: allow-list rationale citing a public-domain Raja Ravi Varma painting title.
        // the Ravi-Varma LoRA bundle. This is documentary citation of
        // a real artwork in the public domain (same justification
        // class as U.4's HinduScriptureLongForm niche-vocab), NOT a
        // pilot artefact. Any future pilot-narrative literal added
        // here is debt and must be drained.
        "src/StyleService/Services/LoraStyleRegistry.cs",

        // (d) pilot integration test suite — tests that exercise
        //     FirstMovie / pilot scenarios legitimately mention the
        //     pilot character names as test data. Tests are not
        //     production code; Charter Rule 13's quarantine scope
        //     covers pilot test fixtures by extension.
        "tests/IntegrationTests/",
        "tests/StackDiscipline/",
        "tests/Harness/",
        "tests/Benchmarks/",
    };

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
