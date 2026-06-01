// P1.5 — Repo-introspection lint: production code must not reach into
// the charter-triple constants directly. Reason-trace Ns:
// cinema.prelaunch.keys.

using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.Security;

[Trait("Phase", "Prelaunch-P1.5-IKeyProvider")]
public sealed class IKeyProviderLintTests
{
    public const string Ns = "cinema.prelaunch.keys";

    // Files that ARE permitted to hold the charter-triple literal values
    // or to reference ReceiptKeys.{D,E,N,Fixture} symbols. Anything else
    // is a leak.
    private static readonly string[] ApprovedSites = new[]
    {
        "src/SharedLibrary/Receipts/ReceiptKeys.cs",
        "src/SharedLibrary/Security/CharterTripleKeyProvider.cs",
        "src/SharedLibrary/Security/IKeyProvider.cs",
        "src/SharedLibrary/Security/EnvKeyProvider.cs",
        "src/SharedLibrary/Security/KeyProviderServiceCollectionExtensions.cs",
        "src/AssetFactoryService/Program.cs", // comment only
        "src/OrchestratorService/Program.cs",  // comment only
    };

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException(Ns + "|repo-root-not-found");
    }

    private static string[] ProdFiles() =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src"), "*.cs", SearchOption.AllDirectories).ToArray();

    private static string Relative(string p) =>
        Path.GetRelativePath(RepoRoot(), p).Replace('\\', '/');

    private static bool IsApproved(string relPath) =>
        ApprovedSites.Any(s => string.Equals(s, relPath, StringComparison.OrdinalIgnoreCase));

    // Strip C# comments so doc-strings mentioning "(D=2753, E=17, N=3233)"
    // do not trip code-literal lints. Best-effort: removes block comments
    // first, then line comments. Strings containing "//" are extremely
    // rare for our literal triples; the residual risk is acceptable.
    private static string StripComments(string src)
    {
        // Remove /* ... */ blocks (non-greedy, multiline).
        src = Regex.Replace(src, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        // Remove // line comments (anything after // to end-of-line).
        src = Regex.Replace(src, @"//[^\r\n]*", string.Empty);
        return src;
    }

    [Fact]
    public void No_Prod_File_Outside_Approved_Sites_References_ReceiptKeys_Symbol()
    {
        var rx = new Regex(@"\bReceiptKeys\s*\.\s*(D|E|N|Fixture)\b", RegexOptions.Compiled);
        var hits = ProdFiles()
            .Select(p => new { Path = p, Rel = Relative(p) })
            .Where(f => !IsApproved(f.Rel))
            .Where(f => rx.IsMatch(StripComments(File.ReadAllText(f.Path))))
            .Select(f => f.Rel)
            .ToArray();
        hits.Should().BeEmpty(Ns + "|receiptkeys-symbol-leak: " + string.Join(",", hits));
    }

    [Fact]
    public void No_Prod_File_Outside_Approved_Sites_Holds_Literal_BigInteger_2753()
    {
        var rx = new Regex(@"BigInteger\s*\(\s*2753\b|=\s*2753\b", RegexOptions.Compiled);
        var hits = ProdFiles()
            .Select(p => new { Path = p, Rel = Relative(p) })
            .Where(f => !IsApproved(f.Rel))
            .Where(f => rx.IsMatch(StripComments(File.ReadAllText(f.Path))))
            .Select(f => f.Rel)
            .ToArray();
        hits.Should().BeEmpty(Ns + "|charter-triple-literal-leak: " + string.Join(",", hits));
    }

    [Fact]
    public void No_Prod_File_Outside_Approved_Sites_Has_RsaD_RsaE_RsaN_Const()
    {
        var rx = new Regex(@"\b(const|readonly)\b[^=]*\b(RsaD|RsaE|RsaN)\b\s*=", RegexOptions.Compiled);
        var hits = ProdFiles()
            .Select(p => new { Path = p, Rel = Relative(p) })
            .Where(f => !IsApproved(f.Rel))
            .Where(f => rx.IsMatch(StripComments(File.ReadAllText(f.Path))))
            .Select(f => f.Rel)
            .ToArray();
        hits.Should().BeEmpty(Ns + "|rsa-triple-const-leak: " + string.Join(",", hits));
    }

    [Fact]
    public void AssetFactoryService_Program_Registers_AddBharatReceiptKeys()
    {
        var path = Path.Combine(RepoRoot(), "src", "AssetFactoryService", "Program.cs");
        File.ReadAllText(path).Should().Contain("AddBharatReceiptKeys",
            Ns + "|assetfactory-not-registered");
    }

    [Fact]
    public void OrchestratorService_Program_Registers_AddBharatReceiptKeys()
    {
        var path = Path.Combine(RepoRoot(), "src", "OrchestratorService", "Program.cs");
        File.ReadAllText(path).Should().Contain("AddBharatReceiptKeys",
            Ns + "|orchestrator-not-registered");
    }

    [Fact]
    public void ReceiptKeys_Marked_Obsolete_For_Prod_Use()
    {
        var path = Path.Combine(RepoRoot(), "src", "SharedLibrary", "Receipts", "ReceiptKeys.cs");
        var text = File.ReadAllText(path);
        text.Should().Contain("[Obsolete(",
            Ns + "|receiptkeys-not-marked-obsolete");
        text.Should().Contain("IKeyProvider",
            Ns + "|obsolete-message-must-name-IKeyProvider");
    }
}
