// =============================================================================
//  DATA.9 — Seed packs.  Locked by ADR-0010.
//
//  Each seed implements ISeed<TContext> and is idempotent.  Registered via:
//    services.AddScoped<ISeed<MyDbContext>, LanguageMasterSeed>();
//  Then invoked automatically by app.Services.MigrateAndSeedAsync<MyDbContext>().
//
//  These five packs are reference implementations.  Each owning service may
//  extend with its own seeds; the rule (idempotent, single-schema target)
//  applies to all.
// =============================================================================

using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace SharedLibrary.Data.Seeds;

/// <summary>
/// 11 supported languages × locale codes × default Sarvam/Azure voice IDs.
/// Target: provenance/audit-agnostic — typically referenced by ContentService
/// and TranslationService.  This stub records what data MUST be present;
/// concrete table targeting is service-specific (each service implements
/// <see cref="ISeed{TContext}"/> with its own <c>TContext</c>).
/// </summary>
public static class LanguageMasterSeedData
{
    public static readonly (string Code, string Locale, string DisplayName, string DefaultVoice)[] Languages =
    {
        ("hi", "hi-IN", "Hindi",     "meera"),
        ("ta", "ta-IN", "Tamil",     "pavithra"),
        ("te", "te-IN", "Telugu",    "anushka"),
        ("kn", "kn-IN", "Kannada",   "amol"),
        ("ml", "ml-IN", "Malayalam", "diya"),
        ("mr", "mr-IN", "Marathi",   "arvind"),
        ("bn", "bn-IN", "Bengali",   "neel"),
        ("gu", "gu-IN", "Gujarati",  "amol"),
        ("pa", "pa-IN", "Punjabi",   "amol"),
        ("or", "or-IN", "Odia",      "neel"),
        ("en", "en-IN", "English",   "alloy"),
    };
}

/// <summary>BGM mood vocabulary — 24 locked tokens (target: <c>bgm</c> schema).</summary>
public static class BgmMoodVocabularySeedData
{
    public static readonly string[] Moods =
    {
        "epic-rise", "tense-dread", "joyful-village", "tragic-loss",
        "sacred-hymn", "victory-march", "introspective-night", "festive-bazaar",
        "warrior-charge", "lullaby", "monsoon-melancholy", "patriotic-anthem",
        "mystic-temple", "cinematic-reveal", "comic-skip", "peaceful-river",
        "industrial-bustle", "cosmic-wonder", "rural-dawn", "regal-court",
        "battle-aftermath", "love-yearning", "spiritual-arati", "credits-soft",
    };
}

/// <summary>
/// Render-mode capabilities — anchors ADR-0002.  Each engine declares the
/// features it supports; planner consumes this at RM.5.
/// </summary>
public static class RenderModeCapabilitiesSeedData
{
    public sealed record EngineCapability(
        string EngineId,
        bool SupportsParallax,
        bool Supports3DCharacters,
        bool SupportsCameraMoves,
        bool SupportsLipSync,
        int MaxScenesPerVideo,
        double CostPerMinuteUsd);

    public static readonly EngineCapability[] Capabilities =
    {
        new("Parallax2_5DEngine",       SupportsParallax: true,  Supports3DCharacters: false, SupportsCameraMoves: true,  SupportsLipSync: false, MaxScenesPerVideo: 60, CostPerMinuteUsd: 0.18),
        new("SlideshowEngine",           SupportsParallax: false, Supports3DCharacters: false, SupportsCameraMoves: false, SupportsLipSync: false, MaxScenesPerVideo: 80, CostPerMinuteUsd: 0.05),
        new("BlenderParametricEngine",   SupportsParallax: true,  Supports3DCharacters: true,  SupportsCameraMoves: true,  SupportsLipSync: true,  MaxScenesPerVideo: 40, CostPerMinuteUsd: 0.55),
        new("BlenderAutoDirectedEngine", SupportsParallax: true,  Supports3DCharacters: true,  SupportsCameraMoves: true,  SupportsLipSync: true,  MaxScenesPerVideo: 30, CostPerMinuteUsd: 0.85),
    };

    private static EngineCapability New(string id, bool Parallax, bool CharsIn3D, bool Cam, bool Lip, int MaxScenes, double Cost)
        => new(id, Parallax, CharsIn3D, Cam, Lip, MaxScenes, Cost);
}

/// <summary>
/// Channel variants — Bharat (full), Regional (per-language), Shorts (vertical 60 s),
/// Reels (vertical 30 s).  Consumed by orchestrator + YouTubeService.
/// </summary>
public static class ChannelVariantMapSeedData
{
    public sealed record VariantMap(string ChannelKey, string AspectRatio, int MaxDurationSeconds, bool RequiresVerticalCrop);

    public static readonly VariantMap[] Variants =
    {
        new("bharat",   "16:9",  900, false),
        new("regional", "16:9",  900, false),
        new("shorts",   "9:16",   60, true),
        new("reels",    "9:16",   30, true),
    };
}

/// <summary>
/// 8 emotion classes for MLN.5 emotion-arc validator.  Target: <c>mlmodels</c>
/// schema (read-only across services).
/// </summary>
public static class EmotionClassSeedData
{
    public static readonly string[] Classes =
    {
        "joy", "trust", "fear", "surprise",
        "sadness", "disgust", "anger", "anticipation",
    };
}
