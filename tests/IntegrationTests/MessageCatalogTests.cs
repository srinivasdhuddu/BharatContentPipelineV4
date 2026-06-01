using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Contracts._Catalog;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// WIRE.3 — guards the AMQP message catalog at <c>SharedLibrary/Contracts/_Catalog/MessageCatalog.cs</c>.
///
/// Asserts every <see cref="MessageContract"/> entry:
///   • Has a non-null <see cref="MessageContract.Payload"/> CLR type that resolves at runtime.
///   • Targets one of the six locked exchanges (per ADR-0006 §2).
///   • Has a non-empty <see cref="MessageContract.RoutingKey"/> matching <c>{ctx}.{name}[.{detail}]</c>.
///   • Names a real <see cref="MessageContract.Producer"/> from <c>ServiceNames</c>.
///   • Lists at least one consumer (an event with no consumers is dead code).
///   • Schema version is &gt; 0.
///
/// Catalog uniqueness — no two entries share the same (PayloadType × RoutingKey) tuple.
/// </summary>
public sealed class MessageCatalogTests
{
    private static readonly HashSet<string> AllowedExchanges = new(StringComparer.Ordinal)
    {
        MessageCatalog.Exchanges.Asset,
        MessageCatalog.Exchanges.Render,
        MessageCatalog.Exchanges.Blender,
        MessageCatalog.Exchanges.Voice,
        MessageCatalog.Exchanges.VideoLab,
        MessageCatalog.Exchanges.Feedback,
        MessageCatalog.Exchanges.Cost,
        MessageCatalog.Exchanges.Job,
    };

    private static readonly HashSet<string> KnownServices = new(StringComparer.Ordinal)
    {
        "ScriptService", "TranslationService", "VoiceService", "BgmService",
        "AssetFactoryService", "TimelineService", "CinematicRenderService",
        "SceneIntelligenceService", "StyleService", "ContentService",
        "YouTubeService", "LabService", "OrchestratorService", "WorldService",
        "AssetIntelligenceService", "VideoLabService",
        // BL.6 — Python-based Blender renderer; not a .NET service but is a
        // legitimate AMQP producer/consumer on the "blender" exchange.
        "BlenderWorker",
    };

    [Fact]
    public void Catalog_HasEntries() =>
        MessageCatalog.Entries.Length.Should().BeGreaterThan(0, "WIRE.3 seeds the catalog with the 11 CL.9 events.");

    [Fact]
    public void EveryEntry_HasRequiredShape()
    {
        foreach (var c in MessageCatalog.Entries)
        {
            c.Payload.Should().NotBeNull();
            AllowedExchanges.Should().Contain(c.Exchange,
                $"entry for {c.Payload.Name} targets unknown exchange '{c.Exchange}'.");
            c.RoutingKey.Should().MatchRegex(@"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$",
                $"entry for {c.Payload.Name} has malformed routing key '{c.RoutingKey}'.");
            KnownServices.Should().Contain(c.Producer,
                $"entry for {c.Payload.Name} names unknown producer '{c.Producer}'.");
            c.Consumers.Should().NotBeEmpty(
                $"entry for {c.Payload.Name} has no consumers — dead-letter candidate.");
            foreach (var consumer in c.Consumers)
                KnownServices.Should().Contain(consumer,
                    $"entry for {c.Payload.Name} lists unknown consumer '{consumer}'.");
            c.SchemaVersion.Should().BeGreaterThan(0);
        }
    }

    [Fact]
    public void NoDuplicate_PayloadTypeAndRoutingKey()
    {
        var dupes = MessageCatalog.Entries
            .GroupBy(c => (c.Payload, c.RoutingKey))
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key.Payload.Name} @ {g.Key.RoutingKey} ×{g.Count()}")
            .ToList();
        dupes.Should().BeEmpty();
    }
}
