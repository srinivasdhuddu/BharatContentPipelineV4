// P1.7 — Repo-introspection lint for OBS.1/OBS.2 telemetry wiring:
// AddBharatTelemetry registration on every service + ApiGateway, /metrics
// route exposure via MapBharatMetrics, Prometheus scrape config covers every
// container, strict-prod / lenient-dev contract. Reason-trace Ns:
// cinema.prelaunch.telemetry.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharedLibrary.Diagnostics;
using Xunit;

namespace IntegrationTests.Diagnostics;

[Trait("Phase", "Prelaunch-P1.7-Telemetry")]
public sealed class TelemetryLintTests
{
    public const string Ns = "cinema.prelaunch.telemetry";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException(Ns + "|repo-root-not-found");
    }

    private static string[] ServiceProgramFiles()
    {
        var src = Path.Combine(RepoRoot(), "src");
        return Directory.EnumerateDirectories(src)
            .Where(d => d.EndsWith("Service", StringComparison.Ordinal))
            .Select(d => Path.Combine(d, "Program.cs"))
            .Where(File.Exists)
            .ToArray();
    }

    private static string GatewayProgram()
        => Path.Combine(RepoRoot(), "src", "ApiGateway", "Program.cs");

    [Fact(DisplayName = "cinema.prelaunch.telemetry | every service Program.cs calls AddBharatTelemetry")]
    public void Every_Service_Calls_AddBharatTelemetry()
    {
        var services = ServiceProgramFiles();
        services.Should().HaveCount(19, Ns + "|service-count-drift");

        var missing = services
            .Where(f => !File.ReadAllText(f).Contains("AddBharatTelemetry("))
            .Select(Path.GetFileName)
            .ToArray();

        missing.Should().BeEmpty(Ns + "|services-missing-AddBharatTelemetry: " +
                                 string.Join(", ", missing));
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | ApiGateway Program.cs calls AddBharatTelemetry")]
    public void Gateway_Calls_AddBharatTelemetry()
    {
        File.ReadAllText(GatewayProgram())
            .Should().Contain("AddBharatTelemetry(", Ns + "|gateway-missing-AddBharatTelemetry");
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | every service passes its own name to AddBharatTelemetry")]
    public void Every_Service_Passes_Self_Name()
    {
        var bad = new List<string>();
        foreach (var f in ServiceProgramFiles())
        {
            var svcName = Path.GetFileName(Path.GetDirectoryName(f))!;
            var src = File.ReadAllText(f);
            if (!src.Contains("AddBharatTelemetry(builder.Configuration, builder.Environment, \""
                              + svcName + "\")", StringComparison.Ordinal))
                bad.Add(svcName);
        }
        bad.Should().BeEmpty(Ns + "|service-name-drift: " + string.Join(", ", bad));
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | every service Program.cs calls MapBharatMetrics")]
    public void Every_Service_Calls_MapBharatMetrics()
    {
        var missing = ServiceProgramFiles()
            .Where(f => !File.ReadAllText(f).Contains("MapBharatMetrics("))
            .Select(Path.GetFileName)
            .ToArray();
        missing.Should().BeEmpty(Ns + "|services-missing-MapBharatMetrics: " +
                                 string.Join(", ", missing));
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | ApiGateway calls MapBharatMetrics")]
    public void Gateway_Calls_MapBharatMetrics()
    {
        File.ReadAllText(GatewayProgram())
            .Should().Contain("MapBharatMetrics(", Ns + "|gateway-missing-MapBharatMetrics");
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | /metrics path matches MetricsEndpointExtensions.MetricsPath")]
    public void Metrics_Path_Constant_Is_Pinned()
    {
        MetricsEndpointExtensions.MetricsPath.Should().Be("/metrics",
            Ns + "|metrics-path-drift");
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | AddBharatTelemetry throws outside Dev when OTLP endpoint is missing")]
    public void Prod_Missing_Otlp_Endpoint_Throws()
    {
        var services = new ServiceCollection();
        var config   = new ConfigurationBuilder().Build();          // no key set
        var env      = new TestHostEnv("Production");

        var act = () => services.AddBharatTelemetry(config, env, "TestService");

        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*" + Ns + "|prod|OTEL_EXPORTER_OTLP_ENDPOINT-required*");
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | AddBharatTelemetry is lenient in Development when OTLP endpoint is missing")]
    public void Dev_Missing_Otlp_Endpoint_Is_Lenient()
    {
        var services = new ServiceCollection();
        var config   = new ConfigurationBuilder().Build();
        var env      = new TestHostEnv("Development");

        var act = () => services.AddBharatTelemetry(config, env, "TestService");

        act.Should().NotThrow(Ns + "|dev-should-not-throw");
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | AddBharatTelemetry rejects null/empty service name")]
    public void Rejects_Null_Or_Empty_Service_Name()
    {
        var services = new ServiceCollection();
        var config   = new ConfigurationBuilder().Build();
        var env      = new TestHostEnv("Development");

        ((Action)(() => services.AddBharatTelemetry(config, env, "")))
            .Should().Throw<ArgumentException>(Ns + "|empty-service-name");
        ((Action)(() => services.AddBharatTelemetry(config, env, "   ")))
            .Should().Throw<ArgumentException>(Ns + "|whitespace-service-name");
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | infra/observability/prometheus.yml has bharat-services job")]
    public void Prometheus_Has_Bharat_Services_Job()
    {
        var promYml = Path.Combine(RepoRoot(), "infra", "observability", "prometheus.yml");
        File.Exists(promYml).Should().BeTrue(Ns + "|prometheus-yml-missing");

        var text = File.ReadAllText(promYml);
        text.Should().Contain("job_name: bharat-services", Ns + "|bharat-services-job-missing");
        text.Should().Contain("metrics_path: /metrics",     Ns + "|metrics-path-missing-from-yml");
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | prometheus.yml lists every .NET service container")]
    public void Prometheus_Lists_All_Service_Containers()
    {
        var promYml = Path.Combine(RepoRoot(), "infra", "observability", "prometheus.yml");
        var text    = File.ReadAllText(promYml);

        var requiredContainers = new[]
        {
            "bharat_apigateway", "bharat_orchestrator", "bharat_content",
            "bharat_translation", "bharat_bgm", "bharat_youtube",
            "bharat_script", "bharat_scriptanalyzer", "bharat_motiondirector",
            "bharat_voice", "bharat_style", "bharat_factory",
            "bharat_assetintel", "bharat_timeline", "bharat_render",
            "bharat_intelligence", "bharat_lab", "bharat_narrative",
            "bharat_validation", "bharat_intel",
        };

        var missing = requiredContainers.Where(c => !text.Contains(c)).ToArray();
        missing.Should().BeEmpty(Ns + "|prometheus-missing-target: " + string.Join(", ", missing));
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | TelemetryExtensions exposes Ns constant cinema.prelaunch.telemetry")]
    public void Ns_Constant_Is_Pinned()
    {
        TelemetryExtensions.Ns.Should().Be(Ns, Ns + "|ns-constant-drift");
        TelemetryExtensions.OtlpEndpointKey.Should().Be("OTEL_EXPORTER_OTLP_ENDPOINT",
            Ns + "|otlp-key-drift");
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | every service Program.cs imports SharedLibrary.Diagnostics")]
    public void Every_Program_Imports_SharedLibrary_Diagnostics()
    {
        var bad = new List<string>();
        foreach (var f in ServiceProgramFiles().Append(GatewayProgram()))
        {
            if (!File.ReadAllText(f).Contains("using SharedLibrary.Diagnostics"))
                bad.Add(Path.GetFileName(Path.GetDirectoryName(f))!);
        }
        bad.Should().BeEmpty(Ns + "|programs-missing-diagnostics-using: " + string.Join(", ", bad));
    }

    [Fact(DisplayName = "cinema.prelaunch.telemetry | service .csproj transitively depends on Prometheus exporter")]
    public void Prometheus_Exporter_Package_Is_Referenced()
    {
        var shared = Path.Combine(RepoRoot(), "src", "SharedLibrary", "SharedLibrary.csproj");
        File.ReadAllText(shared)
            .Should().Contain("OpenTelemetry.Exporter.Prometheus.AspNetCore",
                              Ns + "|prometheus-package-missing");
    }

    private sealed class TestHostEnv(string envName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = envName;
        public string ApplicationName { get; set; } = "TestApp";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
            = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
