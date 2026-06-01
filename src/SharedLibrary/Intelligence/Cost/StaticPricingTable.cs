// COST.2 — StaticPricingTable: config-or-constructor-driven $/unit map. Cold-start.
// Production swap: ConfigurablePricingTable reading Azure App Config with hot reload.
using System;
using System.Collections.Generic;
using SharedLibrary.Interfaces; // CostCategory

namespace SharedLibrary.Intelligence.Cost;

public sealed class StaticPricingTable : IPricingTable
{
    /// <summary>Default cold-start prices (April 2026). Override via constructor for tests / ops.</summary>
    public static IReadOnlyDictionary<(CostCategory, string), decimal> Defaults { get; } =
        new Dictionary<(CostCategory, string), decimal>
        {
            // AzureOpenAI gpt-5.2-chat (April 2026 published pricing)
            { (CostCategory.Script,      "tokens"),         0.000030m },  // $0.030 per 1k tokens (avg input/output)
            { (CostCategory.Translation, "tokens"),         0.000030m },
            { (CostCategory.Translation, "characters"),     0.000020m / 1000 },
            // VoiceService — ElevenLabs / Azure neural TTS // LAW-6-FALLBACK-OK
            { (CostCategory.Voice,       "characters"),     0.000018m },  // $0.018 per 1k chars
            { (CostCategory.Voice,       "audio_seconds"),  0.00400m  },  // ~$0.004 per second
            // CinematicRenderService — wallclock cost approximation (compute + GPU amort)
            { (CostCategory.Video,       "render_seconds"), 0.00150m  },
            // AssetIntelligenceService — gpt-image-1.5
            { (CostCategory.Video,       "images"),         0.04000m  },  // $0.04 per image
            // Storage / bandwidth — Azure Blob hot tier
            { (CostCategory.Storage,     "storage_bytes"),  0.020m / (1024m*1024m*1024m) }, // $0.02/GB-month
            // Flat-rate fallthrough (YouTube upload, etc.)
            { (CostCategory.Other,       "calls"),          0m         },
        };

    private readonly IReadOnlyDictionary<(CostCategory, string), decimal> _prices;

    public StaticPricingTable() : this(Defaults) { }

    public StaticPricingTable(IReadOnlyDictionary<(CostCategory, string), decimal> prices)
    {
        _prices = prices ?? throw new ArgumentNullException(nameof(prices));
    }

    public decimal Price(CostCategory category, string unitType, long units)
    {
        if (units < 0) throw new ArgumentOutOfRangeException(nameof(units));
        if (string.IsNullOrWhiteSpace(unitType)) return 0m;
        return _prices.TryGetValue((category, unitType), out var perUnit)
            ? perUnit * units
            : 0m;
    }

    public bool HasPriceFor(CostCategory category, string unitType) =>
        _prices.ContainsKey((category, unitType));
}
