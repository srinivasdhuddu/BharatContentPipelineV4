using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// RELI.4 — locked by ADR-0006.  RabbitMQ is the ONLY canonical bus.
/// This test scans every <c>*.csproj</c> + every <c>.cs</c> under <c>src/</c>
/// for banned packages and banned types.  Single match = test failure.
/// </summary>
public sealed class RabbitMqIsTheOnlyBusTests
{
    private static readonly string[] BannedPackages =
    {
        "Azure.Messaging.ServiceBus",
        "MassTransit.Azure.ServiceBus.Core",
        "MassTransit.AmazonSQS",
        "Confluent.Kafka",
        "NServiceBus.Transport.AzureServiceBus",
        "NServiceBus.Transport.SQS",
    };

    /// <summary>
    /// Banned patterns in C# source.  We allow <c>Channel&lt;T&gt;</c> in tests + in SharedLibrary
    /// (intra-process pipelines) — the rule from ADR-0006 is "no cross-service Channel&lt;T&gt;".
    /// We catch the most likely smuggling vector: explicit Service Bus client types.
    /// </summary>
    private static readonly string[] BannedTypePatterns =
    {
        @"\bServiceBusClient\b",
        @"\bServiceBusSender\b",
        @"\bServiceBusReceiver\b",
        @"\bServiceBusProcessor\b",
        @"\bQueueClient\b",
        @"\bTopicClient\b",
        @"\bSubscriptionClient\b",
        @"using\s+Azure\.Messaging\.ServiceBus",
    };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        dir.Should().NotBeNull("repo root marker BharatContentPipelineV3.slnx must be reachable");
        return dir!.FullName;
    }

    [Fact]
    public void NoCsproj_References_BannedBusPackage()
    {
        var src = Path.Combine(FindRepoRoot(), "src");
        var hits = Directory.EnumerateFiles(src, "*.csproj", SearchOption.AllDirectories)
            .SelectMany(csproj =>
            {
                var text = File.ReadAllText(csproj);
                return BannedPackages
                    .Where(pkg => text.Contains($"Include=\"{pkg}\"", StringComparison.OrdinalIgnoreCase))
                    .Select(pkg => $"{Path.GetFileName(csproj)} → {pkg}");
            })
            .ToList();

        hits.Should().BeEmpty(
            "ADR-0006 locks RabbitMQ as the single bus; banned packages: " +
            string.Join(", ", BannedPackages));
    }

    [Fact]
    public void NoCs_Source_Contains_BannedBusType()
    {
        var src = Path.Combine(FindRepoRoot(), "src");
        var regexes = BannedTypePatterns.Select(p => new Regex(p, RegexOptions.Compiled)).ToArray();

        var hits = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(file =>
            {
                var text = File.ReadAllText(file);
                return regexes
                    .Where(rx => rx.IsMatch(text))
                    .Select(rx => $"{Path.GetFileName(file)} matches {rx}");
            })
            .ToList();

        hits.Should().BeEmpty(
            "ADR-0006 forbids cross-service Service-Bus / Kafka client types in production code");
    }

    [Fact]
    public void RabbitMqClient_IsReferenced_BySharedLibrary()
    {
        var sharedLib = Path.Combine(FindRepoRoot(), "src", "SharedLibrary", "SharedLibrary.csproj");
        File.Exists(sharedLib).Should().BeTrue();
        File.ReadAllText(sharedLib).Should().Contain("RabbitMQ.Client",
            "the canonical bus library must be a SharedLibrary dependency (RELI.0)");
    }
}
