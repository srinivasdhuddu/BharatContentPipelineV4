// Tier-C · Phase C6 — TierCStorySpec gate.
//
// Reason-trace under test: tierc.story.spec.<axis>.
//
// Locks the per-story manifest invariants (engine, scriptSource,
// characterBlends, hdriEnv, cyclesShotIndices) for T07/T08/T09 so the
// rules can never drift silently. Self-contained — no docker, no
// FiveTier dep.

using FluentAssertions;
using Xunit;

namespace IntegrationTests.TierC;

public sealed class TierCStorySpecCatalogTests
{
    [Fact]
    public void Catalog_HasExactlyThreeStories_InLockPlanOrder()
    {
        TierCStoryCatalog.All.Should().HaveCount(3);
        TierCStoryCatalog.All.Select(s => s.Story).Should()
            .Equal(TierCStoryId.T07Mythology, TierCStoryId.T08Kids, TierCStoryId.T09Explainer);
    }

    [Fact]
    public void EveryStory_PinsEngineToEeveeNextXvfb_AndSourceToGptFiveTwoChat()
    {
        foreach (var spec in TierCStoryCatalog.All)
        {
            spec.ExpectedEngine.Should().Be("EEVEE-Next-xvfb",
                $"story={spec.Story} engine must match Phase C3 dispatcher");
            spec.ExpectedScriptSource.Should().Be("gpt-5.2-chat",
                $"story={spec.Story} scriptSource must match Phase C4 happy path");
        }
    }

    [Fact]
    public void T07Mythology_Binds_KrishnaArjunaNarrator_OnKurukshetraDawn()
    {
        var spec = TierCStoryCatalog.T07Mythology;
        spec.ExpectedCharacterBlends.Should().BeEquivalentTo(new[]
        {
            "tier-c/rigs/krishna.blend",
            "tier-c/rigs/arjuna.blend",
            "tier-c/rigs/narrator.blend",
        });
        spec.ExpectedHdriEnv.Should().Be("tier-c/hdris/kurukshetra_dawn_2k.hdr");
        spec.StorySlug.Should().Be("t07_mythology");
    }

    [Fact]
    public void T08Kids_Binds_NarratorAndKid_OnSchoolyard()
    {
        var spec = TierCStoryCatalog.T08Kids;
        spec.ExpectedCharacterBlends.Should().BeEquivalentTo(new[]
        {
            "tier-c/rigs/narrator.blend",
            "tier-c/rigs/kid.blend",
        });
        spec.ExpectedHdriEnv.Should().Be("tier-c/hdris/schoolyard_2k.hdr");
        spec.StorySlug.Should().Be("t08_kids");
    }

    [Fact]
    public void T09Explainer_Binds_NarratorOnly_OnWhiteboardStudio()
    {
        var spec = TierCStoryCatalog.T09Explainer;
        spec.ExpectedCharacterBlends.Should().ContainSingle()
            .Which.Should().Be("tier-c/rigs/narrator.blend");
        spec.ExpectedHdriEnv.Should().Be("tier-c/hdris/whiteboard_studio_2k.hdr");
        spec.StorySlug.Should().Be("t09_explainer");
    }

    [Fact]
    public void EveryStory_RouterClamp_AllowsAtMostOneCyclesShot()
    {
        foreach (var spec in TierCStoryCatalog.All)
        {
            spec.MaxCyclesShotIndices.Should().Be(1,
                $"story={spec.Story} Tier-C is EEVEE-first; only 1 hero Cycles shot allowed");
        }
    }
}

public sealed class TierCStorySpecValidatorTests
{
    private const string Ns = "tierc.story.spec";

    private static TierCManifestSnapshot HappyT08() => new(
        Engine:           "EEVEE-Next-xvfb",
        ScriptSource:     "gpt-5.2-chat",
        CharacterBlends:  new[]
        {
            "tier-c/rigs/narrator.blend",
            "tier-c/rigs/kid.blend",
        },
        HdriEnv:          "tier-c/hdris/schoolyard_2k.hdr",
        CyclesShotIndices: Array.Empty<int>());

    [Fact]
    public void Happy_T08Manifest_IsSatisfied()
    {
        var v = TierCStorySpecValidator.Validate(TierCStoryCatalog.T08Kids, HappyT08());
        v.IsSatisfied.Should().BeTrue();
        v.Violations.Should().BeEmpty();
        v.Reason.Should().StartWith($"[{Ns}.satisfied]");
    }

    [Fact]
    public void Detects_WrongEngine()
    {
        var bad = HappyT08() with { Engine = "Cycles" };
        var v = TierCStorySpecValidator.Validate(TierCStoryCatalog.T08Kids, bad);
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().ContainSingle()
            .Which.Should().StartWith($"[{Ns}.engine]");
    }

    [Fact]
    public void Detects_HardcodedFallbackScriptSource()
    {
        var bad = HappyT08() with { ScriptSource = "hardcoded-fallback (no-azure-key)" };
        var v = TierCStorySpecValidator.Validate(TierCStoryCatalog.T08Kids, bad);
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().Contain(s => s.StartsWith($"[{Ns}.scriptSource]"));
    }

    [Fact]
    public void Detects_WrongHdri()
    {
        var bad = HappyT08() with { HdriEnv = "tier-c/hdris/kurukshetra_dawn_2k.hdr" };
        var v = TierCStorySpecValidator.Validate(TierCStoryCatalog.T08Kids, bad);
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().Contain(s => s.StartsWith($"[{Ns}.hdriEnv]"));
    }

    [Fact]
    public void Detects_MissingKidRig()
    {
        var bad = HappyT08() with
        {
            CharacterBlends = new[] { "tier-c/rigs/narrator.blend" }
        };
        var v = TierCStorySpecValidator.Validate(TierCStoryCatalog.T08Kids, bad);
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().Contain(s => s.StartsWith($"[{Ns}.characterBlends]"));
    }

    [Fact]
    public void Detects_RouterClampBreach()
    {
        var bad = HappyT08() with { CyclesShotIndices = new[] { 0, 2 } };
        var v = TierCStorySpecValidator.Validate(TierCStoryCatalog.T08Kids, bad);
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().Contain(s => s.StartsWith($"[{Ns}.cyclesShotIndices]"));
    }

    [Fact]
    public void Allows_OneCyclesHeroShot()
    {
        var ok = HappyT08() with { CyclesShotIndices = new[] { 2 } };
        var v = TierCStorySpecValidator.Validate(TierCStoryCatalog.T08Kids, ok);
        v.IsSatisfied.Should().BeTrue();
    }

    [Fact]
    public void Aggregates_MultipleViolations()
    {
        var bad = HappyT08() with
        {
            Engine          = "Cycles",
            ScriptSource    = "hardcoded-fallback (no-azure-key)",
            HdriEnv         = "tier-c/hdris/kurukshetra_dawn_2k.hdr",
            CharacterBlends = Array.Empty<string>(),
        };
        var v = TierCStorySpecValidator.Validate(TierCStoryCatalog.T08Kids, bad);
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().HaveCount(4);
        v.Reason.Should().StartWith($"[{Ns}.violated]").And.Contain("violations=4");
    }

    [Fact]
    public void NullArguments_ThrowFast()
    {
        ((Action)(() => TierCStorySpecValidator.Validate(null!, HappyT08())))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => TierCStorySpecValidator.Validate(TierCStoryCatalog.T08Kids, null!)))
            .Should().Throw<ArgumentNullException>();
    }
}

/// <summary>
/// Cross-check: every spec entry's <c>characterBlends</c> + <c>hdriEnv</c>
/// path must exist as an entry in the docs/TIER_C_ASSET_LEDGER.md ledger.
/// Catches drift between the spec and the ledger (e.g. someone adds a
/// new rig requirement to T08 without registering it in the ledger).
/// </summary>
public sealed class TierCStorySpec_LedgerCrossCheckTests
{
    private const string Ns = "tierc.story.spec.ledger";

    [Fact]
    public void Every_StoryAssetPath_Is_Present_In_AssetLedger()
    {
        var ledgerPaths = LoadLedgerPaths();
        ledgerPaths.Should().NotBeEmpty($"[{Ns}] ledger has zero paths — phase C2 missing");

        foreach (var spec in TierCStoryCatalog.All)
        {
            ledgerPaths.Should().Contain(spec.ExpectedHdriEnv,
                $"[{Ns}.hdri] story={spec.Story} hdri \"{spec.ExpectedHdriEnv}\" is not in the ledger");
            foreach (var rig in spec.ExpectedCharacterBlends)
            {
                ledgerPaths.Should().Contain(rig,
                    $"[{Ns}.rig] story={spec.Story} rig \"{rig}\" is not in the ledger — Phase C2 ledger drift");
            }
        }
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8; i++)
        {
            if (File.Exists(Path.Combine(dir, "BharatContentPipelineV3.slnx")))
                return dir;
            var parent = Directory.GetParent(dir);
            if (parent is null) break;
            dir = parent.FullName;
        }
        return AppContext.BaseDirectory;
    }

    private static HashSet<string> LoadLedgerPaths()
    {
        var ledgerMd = File.ReadAllText(
            Path.Combine(FindRepoRoot(), "docs", "TIER_C_ASSET_LEDGER.md"));
        var match = System.Text.RegularExpressions.Regex.Match(
            ledgerMd, "```json\\s*\\n(?<body>.*?)\\n```",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        match.Success.Should().BeTrue($"[{Ns}] ledger json fence missing");

        using var doc = System.Text.Json.JsonDocument.Parse(match.Groups["body"].Value);
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in doc.RootElement.GetProperty("entries").EnumerateArray())
        {
            paths.Add(entry.GetProperty("path").GetString()!);
        }
        return paths;
    }
}
