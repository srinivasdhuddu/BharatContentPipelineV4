// Bharat Cinema OS · Stage-1 Development · E1.A6 (D6) — Tier-A
// Lab-Surface story catalog. Three frozen named stories that
// drive T1 News, T2 Devotional, T3 Motivational through the
// existing D4 voiced+BGM producer + D5 cache wrapper.
//
// Charter rules honoured:
//   #4 determinism : story Id + duration + dimensions + axis
//                    hint are all immutable + canonicalised
//                    so derived hashes are reproducible.
//   #6 sealed record primary-ctor only.
//   #12 honest scope: Lab-Surface only. Audio is procedural
//                     sine; video is procedural gradient. Real
//                     gpt-image-1.5 + real TTS arrive at E11.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Lab.TierA.Stories;

/// <summary>
/// One Tier-A Lab-Surface story spec. Three frozen entries live
/// in <see cref="Catalog"/>. The id maps to the on-disk mp4 name
/// in the gated end-to-end test.
/// </summary>
public sealed record TierALabStory(
    string Id,
    string Title,
    string DominantFieldAxisHint,
    int DurationSeconds,
    int WidthPx,
    int HeightPx,
    int Fps,
    string Reason);

/// <summary>
/// Frozen Tier-A Lab-Surface story catalog. Order is stable; tests
/// must not rely on enumeration order for hashing but each entry's
/// Id is the canonical handle.
/// </summary>
public static class TierALabStoryCatalog
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.story";

    /// <summary>T1 — News short-form lab story.</summary>
    public static readonly TierALabStory T1News = new(
        Id: "T1_news",
        Title: "Tier-A Lab · T1 News short-form",
        DominantFieldAxisHint: "Resolve",
        DurationSeconds: 2,
        WidthPx: 480,
        HeightPx: 270,
        Fps: 24,
        Reason: $"{Ns}.T1_news.short-form.urgent");

    /// <summary>T2 — Devotional reel lab story.</summary>
    public static readonly TierALabStory T2Devotional = new(
        Id: "T2_devotional",
        Title: "Tier-A Lab · T2 Devotional reel",
        DominantFieldAxisHint: "Hope",
        DurationSeconds: 3,
        WidthPx: 480,
        HeightPx: 270,
        Fps: 24,
        Reason: $"{Ns}.T2_devotional.reel.mantric");

    /// <summary>T3 — Motivational reel lab story.</summary>
    public static readonly TierALabStory T3Motivational = new(
        Id: "T3_motivational",
        Title: "Tier-A Lab · T3 Motivational reel",
        DominantFieldAxisHint: "Hope",
        DurationSeconds: 2,
        WidthPx: 640,
        HeightPx: 360,
        Fps: 30,
        Reason: $"{Ns}.T3_motivational.reel.uplifting");

    /// <summary>All three frozen stories.</summary>
    public static readonly ImmutableArray<TierALabStory> All =
        ImmutableArray.Create(T1News, T2Devotional, T3Motivational);
}
