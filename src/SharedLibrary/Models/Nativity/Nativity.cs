// NAT.0 — Nativity value object (V1).
// Closes COS-critique Gap #5: across the platform, "language" was a bare enum (Language)
// or string ("hi", "en-IN", "Hindi (हिन्दी)") with no single source of truth. Different
// services had to invent their own per-Language lookup tables (ElevenLabs codes, voice // LAW-6-FALLBACK-OK
// locales, scripts, text-direction, YouTube channel ids…). The Nativity record bundles
// every dimension of a culture into one immutable value, with one canonical registry.
//
// Lifecycle:
//   Caller starts with a Language enum value (the discriminator)
//     → NativityRegistry.For(Language) → Nativity record
//     → caller reads VoiceLocale / Script / TextDirection / NativeName / IsoCode / Region
//
// Existing LanguageConstants helpers (GetCode, GetDisplayName) are preserved as thin
// pass-throughs that delegate to the registry — no callsite churn at this milestone.
using System;
using SharedLibrary.Enums;

namespace SharedLibrary.Models.Nativity;

/// <summary>Glyph direction. Drives Lab UI layout + render-text-overlay defaults.</summary>
public enum TextDirection
{
    LeftToRight = 0,
    RightToLeft = 1
}

/// <summary>
/// One culture / language profile. Immutable value object — equality by ISO code (639-1).
/// </summary>
/// <param name="Language">The pipeline discriminator. One Nativity per Language enum value.</param>
/// <param name="Iso639_1">Two-letter ISO 639-1 code (e.g. "hi", "en"). Must be unique across registry.</param>
/// <param name="Iso639_3">Three-letter ISO 639-3 code (e.g. "hin", "eng"). Must be unique across registry.</param>
/// <param name="EnglishName">Display name in English (e.g. "Hindi", "Tamil").</param>
/// <param name="NativeName">Endonym in the target script (e.g. "हिन्दी", "தமிழ்").</param>
/// <param name="Script">Writing system name (e.g. "Devanagari", "Latin", "Tamil").</param>
/// <param name="VoiceLocale">BCP-47 locale tag for TTS engines (e.g. "hi-IN", "en-US"). Always 5 chars: ll-RR.</param>
/// <param name="Direction">Text direction. None of the 11 seeded languages are RTL — Urdu/Arabic future-proofing.</param>
/// <param name="Region">ISO 3166-1 alpha-2 region code (e.g. "IN", "US"). Drives YouTube targeting.</param>
public sealed record Nativity(
    Language Language,
    string Iso639_1,
    string Iso639_3,
    string EnglishName,
    string NativeName,
    string Script,
    string VoiceLocale,
    TextDirection Direction,
    string Region)
{
    /// <summary>True if this culture writes right-to-left (Arabic, Urdu, Hebrew, …).</summary>
    public bool IsRtl => Direction == TextDirection.RightToLeft;

    /// <summary>Convenience: "hi (Hindi / हिन्दी)" — Lab UI dropdown labels.</summary>
    public string DisplayLabel => $"{Iso639_1} ({EnglishName} / {NativeName})";
}
