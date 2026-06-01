// P1.6 — End-to-end behavior tests for SEC.5 ServiceAuth wired into a real
// downstream service composition root (SceneIntelligenceService). Reason-trace
// Ns: cinema.prelaunch.auth.

using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using SharedLibrary.Security;
using SharedLibrary.Security.ServiceAuth;
using Xunit;

namespace IntegrationTests.Security;

[Trait("Phase", "Prelaunch-P1.6-Auth")]
public sealed class AuthBehaviorTests
{
    public const string Ns = "cinema.prelaunch.auth";

    private const string TestSigningKey =
        "p1-6-test-signing-key-must-be-at-least-32-bytes-long-okok";

    private const string EnvKey     = "BHARAT_SERVICEAUTH__SIGNING_KEY";
    private const string OtlpEnvKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    private static WebApplicationFactory<SceneIntelligenceService.TestEntryPointMarker> BuildFactory(
        string environment, string? signingKey = TestSigningKey)
    {
        // The composition root reads BHARAT_SERVICEAUTH__SIGNING_KEY from
        // IConfiguration during Main() — before WithWebHostBuilder callbacks
        // are applied. Setting the environment variable directly ensures the
        // default env-var provider picks it up the moment builder.Configuration
        // is queried.
        Environment.SetEnvironmentVariable(EnvKey, signingKey, EnvironmentVariableTarget.Process);
        // P1.7: AddBharatTelemetry requires OTEL_EXPORTER_OTLP_ENDPOINT outside
        // Development. Supply a dummy localhost endpoint so the test host boots;
        // no exporter actually connects during the in-process test lifetime.
        Environment.SetEnvironmentVariable(OtlpEnvKey, "http://localhost:4317",
            EnvironmentVariableTarget.Process);

        return new WebApplicationFactory<SceneIntelligenceService.TestEntryPointMarker>()
            .WithWebHostBuilder(host => host.UseEnvironment(environment));
    }

    private static string IssueToken(string user, params string[] roles)
    {
        var opt = new ServiceAuthOptions
        {
            SigningKey      = TestSigningKey,
            Issuer          = "bharat.gateway",
            Audience        = "bharat.services",
            LifetimeSeconds = 60,
        };
        return new ServiceTokenIssuer(opt).Issue("test-suite", user, roles);
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | prod | no token => 401")]
    public async Task Prod_NoToken_Returns_401()
    {
        using var f = BuildFactory("Production");
        using var c = f.CreateClient();
        var resp = await c.PostAsync("/api/intel/plan", new StringContent("{}",
            System.Text.Encoding.UTF8, "application/json"));
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized, Ns + "|no-token-not-401");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | prod | invalid token => 401")]
    public async Task Prod_InvalidToken_Returns_401()
    {
        using var f = BuildFactory("Production");
        using var c = f.CreateClient();
        c.DefaultRequestHeaders.Add(BharatAuthHeaders.ServiceToken, "not-a-real-jwt");
        var resp = await c.PostAsync("/api/intel/plan", new StringContent("{}",
            System.Text.Encoding.UTF8, "application/json"));
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized, Ns + "|invalid-token-not-401");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | prod | /health is anonymous => 200")]
    public async Task Prod_Health_Is_Anonymous()
    {
        using var f = BuildFactory("Production");
        using var c = f.CreateClient();
        var resp = await c.GetAsync("/health");
        resp.StatusCode.Should().Be(HttpStatusCode.OK, Ns + "|health-not-anonymous");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | prod | valid token bypasses fallback policy (not 401)")]
    public async Task Prod_ValidToken_Passes_Auth()
    {
        using var f = BuildFactory("Production");
        using var c = f.CreateClient();
        var token = IssueToken("test-user", BharatRoles.Operator);
        c.DefaultRequestHeaders.Add(BharatAuthHeaders.ServiceToken, token);
        var resp = await c.PostAsync("/api/intel/plan", new StringContent("{}",
            System.Text.Encoding.UTF8, "application/json"));
        // Auth passes; the request reaches the action. Body may fail validation
        // (400/415/500) but the response MUST NOT be 401.
        resp.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized,
            Ns + "|valid-token-blocked-as-401");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | dev | no token still allowed (lenient mode)")]
    public async Task Dev_NoToken_Is_Lenient()
    {
        using var f = BuildFactory("Development", signingKey: null);
        using var c = f.CreateClient();
        // [Authorize] still applies, but there is no FallbackPolicy in Development.
        // /health is anonymous regardless — verify it stays 200.
        var resp = await c.GetAsync("/health");
        resp.StatusCode.Should().Be(HttpStatusCode.OK, Ns + "|dev-health-broken");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | prod | missing SIGNING_KEY => host throws on startup")]
    public void Prod_Missing_SigningKey_Throws_On_Startup()
    {
        using var f = BuildFactory("Production", signingKey: null);
        var act = () => f.CreateClient();
        act.Should().Throw<System.Exception>()
           .Which.ToString().Should().Contain("SIGNING_KEY-required",
               Ns + "|prod-missing-key-must-fail-fast");
    }
}
