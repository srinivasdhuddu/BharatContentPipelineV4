// P1.6 — Repo-introspection lint for SEC.5 auth wiring + SEC.8 per-tenant
// rate-limit policy. Reason-trace Ns: cinema.prelaunch.auth.

using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using SharedLibrary.Security;
using SharedLibrary.Security.ServiceAuth;
using Xunit;

namespace IntegrationTests.Security;

[Trait("Phase", "Prelaunch-P1.6-Auth")]
public sealed class AuthLintTests
{
    public const string Ns = "cinema.prelaunch.auth";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException(Ns + "|repo-root-not-found");
    }

    private static string[] ControllerFiles()
    {
        var src = Path.Combine(RepoRoot(), "src");
        return Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(p => p.IndexOf(Path.DirectorySeparatorChar + "Controllers" + Path.DirectorySeparatorChar,
                                  StringComparison.OrdinalIgnoreCase) >= 0)
            .Where(p => File.ReadAllText(p).Contains("[ApiController]"))
            .ToArray();
    }

    private static string[] ServiceProgramFiles()
    {
        // Every src/<Service>Service/Program.cs (excludes ApiGateway, which has its own wiring).
        var src = Path.Combine(RepoRoot(), "src");
        return Directory.EnumerateDirectories(src)
            .Where(d => d.EndsWith("Service", StringComparison.Ordinal))
            .Select(d => Path.Combine(d, "Program.cs"))
            .Where(File.Exists)
            .ToArray();
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | every ApiController carries [Authorize] XOR [AllowAnonymous]")]
    public void Every_Controller_Has_Authorize_Or_AllowAnonymous()
    {
        var files = ControllerFiles();
        files.Should().NotBeEmpty(Ns + "|no-controllers-discovered");

        var missing = new List<string>();
        foreach (var f in files)
        {
            var src = File.ReadAllText(f);
            var hasAuthorize     = Regex.IsMatch(src, @"\[Authorize[\s\(\]]");
            var hasAllowAnon     = Regex.IsMatch(src, @"\[AllowAnonymous[\s\(\]]");
            if (!hasAuthorize && !hasAllowAnon)
                missing.Add(f);
            if (hasAuthorize && hasAllowAnon)
                missing.Add(f + " (BOTH)");
        }
        missing.Should().BeEmpty(Ns + "|controllers-missing-authz: " + string.Join(", ", missing));
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | every service Program.cs calls AddBharatServiceAuth")]
    public void Every_Service_Calls_AddBharatServiceAuth()
    {
        var files = ServiceProgramFiles();
        files.Should().NotBeEmpty(Ns + "|no-service-program-discovered");

        var missing = files
            .Where(f => !File.ReadAllText(f).Contains("AddBharatServiceAuth("))
            .ToArray();
        missing.Should().BeEmpty(Ns + "|services-missing-AddBharatServiceAuth: " + string.Join(", ", missing));
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | every service calls UseAuthentication() BEFORE UseAuthorization()")]
    public void UseAuthentication_Precedes_UseAuthorization()
    {
        var files = ServiceProgramFiles();
        var bad = new List<string>();
        foreach (var f in files)
        {
            var src = File.ReadAllText(f);
            var idxAuthn = src.IndexOf("UseAuthentication(", StringComparison.Ordinal);
            var idxAuthz = src.IndexOf("UseAuthorization(", StringComparison.Ordinal);
            if (idxAuthn < 0) bad.Add(f + " (no UseAuthentication)");
            else if (idxAuthz < 0) bad.Add(f + " (no UseAuthorization)");
            else if (idxAuthn > idxAuthz) bad.Add(f + " (order reversed)");
        }
        bad.Should().BeEmpty(Ns + "|authn-authz-order-violations: " + string.Join(", ", bad));
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | ApiGateway Program.cs wires all 6 SEC.5/SEC.8 calls")]
    public void Gateway_Wires_All_Six_Calls()
    {
        var gatewayProgram = Path.Combine(RepoRoot(), "src", "ApiGateway", "Program.cs");
        File.Exists(gatewayProgram).Should().BeTrue(Ns + "|gateway-program-missing");

        var src = File.ReadAllText(gatewayProgram);
        var required = new[]
        {
            "AddBharatGatewayAuth",
            "AddBharatRateLimiting",
            "UseAuthentication(",
            "UseAuthorization(",
            "UseBharatDownstreamHeaders",
            "UseRateLimiter(",
        };
        var missing = required.Where(r => !src.Contains(r)).ToArray();
        missing.Should().BeEmpty(Ns + "|gateway-missing-wiring: " + string.Join(", ", missing));
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | BharatAuthHeaders.Tenant constant has expected value")]
    public void BharatAuthHeaders_Tenant_Is_Wired()
    {
        BharatAuthHeaders.Tenant.Should().Be("X-Bharat-Tenant", Ns + "|tenant-header-name");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | TenantPolicy + non-Dev signing-key requirement exist")]
    public void Rate_Limit_Policy_And_Prod_Key_Surface_Are_Present()
    {
        // Per-tenant rate-limit policy constant lives in the ApiGateway assembly;
        // assert by source-text presence to avoid an extra project reference.
        var rl = Path.Combine(RepoRoot(), "src", "ApiGateway", "RateLimiting.cs");
        File.ReadAllText(rl).Should().Contain("TenantPolicy", Ns + "|rate-limit-tenant-policy-missing");

        // AddBharatServiceAuth must throw in non-Development when SIGNING_KEY is blank.
        var ext = Path.Combine(RepoRoot(), "src", "SharedLibrary", "Security", "ServiceAuth",
                               "AddBharatServiceAuthExtensions.cs");
        var src = File.ReadAllText(ext);
        src.Should().Contain("SIGNING_KEY-required", Ns + "|prod-key-surface-missing");
        src.Should().Contain("FallbackPolicy", Ns + "|non-dev-fallback-policy-missing");

        // Ns sanity.
        AddBharatServiceAuthExtensions.Ns.Should().Be(Ns);
    }
}
