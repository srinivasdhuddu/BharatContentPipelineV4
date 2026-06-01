// VL.cog.fingerprint — Innovation 4.2: Cinematic DNA Fingerprint.
//
// "Two jobs whose creative DNA is identical should share a single rendered
// MP4." Devotional channels post the same prayer slideshow nightly; series
// creators iterate on copy while the visual DNA stays put. Without a
// fingerprint we re-render the same bytes every time. With one we look up
// the prior MP4 and (in a follow-on patch) skip the render entirely.
//
// This file is pure projection + storage interface. The *render-skip*
// decision (what the orchestrator does when a hit comes back) is delegated
// to its own controller surface — kept small so we can iterate cleanly.
//
// Locked properties (test-pinned):
//
//   1. PURE — Compute() is referentially transparent. Same inputs, same
//      64-char lowercase hex SHA-256. No I/O, no clock, no RNG.
//   2. DETERMINISTIC ORDERING — every list is sorted by a stable key
//      before hashing, so input-order does NOT change the fingerprint.
//   3. VERSIONED PREFIX — the canonical string starts with "v1|" so a
//      future schema change is an explicit re-fingerprint event, not a
//      silent drift.
//   4. INPUT-TIGHT — the inputs are the FIVE creative-DNA dimensions
//      that the spec calls out: (modeProfile, assetSlots, voice presence,
//      bgm presence, scene order). NOTHING ELSE. The cognitive plan's
//      ETA, routing, learnedAdjustments etc. all change between runs of
//      the same script — they are deliberately excluded.
//   5. UPSERT-BY-FINGERPRINT — the cache store overwrites on duplicate
//      (latest successful render wins). Matches the journal contract.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Deterministic hash of a job's creative DNA. Two jobs with the same
/// fingerprint are expected to produce byte-identical (or near-identical
/// at the perceptual level) rendered MP4s.
/// </summary>
public static class CinematicDnaFingerprint
{
    /// <summary>Schema version. Bump when changing any canonicalisation rule.</summary>
    public const string Version = "v1";

    /// <summary>
    /// Project the five creative-DNA dimensions into a single 64-char
    /// lowercase hex SHA-256. Pure.
    /// </summary>
    /// <param name="scriptHash">Hash of the locked script text — anchors the linguistic content.</param>
    /// <param name="intent">User render intent — the style envelope.</param>
    /// <param name="dominantMode">JobRenderModeProfile.DominantMode — the visual envelope.</param>
    /// <param name="slotBindings">Asset slot bindings post-AssetPlanProjector. Order-independent.</param>
    /// <param name="sceneIntents">Per-scene narrative intents. ORDER MATTERS — scene order is part of the DNA.</param>
    public static string Compute(
        string scriptHash,
        UserRenderIntent intent,
        RenderMode dominantMode,
        IReadOnlyList<AssetSlotBinding> slotBindings,
        IReadOnlyList<SceneAssetIntent> sceneIntents)
    {
        if (string.IsNullOrWhiteSpace(scriptHash))
            throw new ArgumentException("scriptHash required.", nameof(scriptHash));
        ArgumentNullException.ThrowIfNull(slotBindings);
        ArgumentNullException.ThrowIfNull(sceneIntents);

        var canonical = BuildCanonicalString(scriptHash, intent, dominantMode, slotBindings, sceneIntents);
        return Sha256Hex(canonical);
    }

    /// <summary>Convenience overload that pulls the inputs out of a fully-projected plan.</summary>
    public static string Compute(
        string scriptHash,
        UserRenderIntent intent,
        JobCognitivePlan plan,
        IReadOnlyList<SceneAssetIntent> sceneIntents)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Compute(
            scriptHash,
            intent,
            plan.Profile.DominantMode,
            plan.AssetPlan.Bindings,
            sceneIntents);
    }

    // ─── Canonicalisation ────────────────────────────────────────────────

    internal static string BuildCanonicalString(
        string scriptHash,
        UserRenderIntent intent,
        RenderMode dominantMode,
        IReadOnlyList<AssetSlotBinding> slotBindings,
        IReadOnlyList<SceneAssetIntent> sceneIntents)
    {
        var sb = new StringBuilder(256);

        // Header — versioned anchor.
        sb.Append(Version).Append('|')
          .Append(scriptHash).Append('|')
          .Append(intent).Append('|')
          .Append(dominantMode);

        // Asset slots — sorted by (Role, Identity, MediaForm, SlotId) so
        // input-order doesn't change the hash. Scene numbers within a slot
        // are sorted ascending; voice/bgm slots are included (presence is
        // part of the DNA).
        var sortedSlots = slotBindings
            .OrderBy(b => b.Role,     StringComparer.Ordinal)
            .ThenBy(b => b.Identity, StringComparer.Ordinal)
            .ThenBy(b => b.MediaForm)
            .ThenBy(b => b.SlotId,   StringComparer.Ordinal)
            .ToArray();

        sb.Append("|slots:").Append(sortedSlots.Length);
        foreach (var s in sortedSlots)
        {
            var scenes = string.Join(",",
                (s.SceneNumbers ?? Array.Empty<int>())
                    .OrderBy(n => n)
                    .Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            sb.Append('|')
              .Append(s.Role).Append(':')
              .Append(s.Identity).Append(':')
              .Append(s.MediaForm).Append(':')
              .Append(scenes);
        }

        // Scenes — ordered by SceneNumber ascending. Order IS part of the DNA.
        var sortedScenes = sceneIntents.OrderBy(s => s.SceneNumber).ToArray();
        sb.Append("|scenes:").Append(sortedScenes.Length);
        foreach (var sc in sortedScenes)
        {
            var chars = string.Join(",",
                (sc.CharacterIds ?? Array.Empty<string>())
                    .Where(c => !string.IsNullOrEmpty(c))
                    .Select(c => c.ToLowerInvariant())
                    .OrderBy(c => c, StringComparer.Ordinal));
            var props = string.Join(",",
                (sc.PropIds ?? Array.Empty<string>())
                    .Where(p => !string.IsNullOrEmpty(p))
                    .Select(p => p.ToLowerInvariant())
                    .OrderBy(p => p, StringComparer.Ordinal));
            var bg = (sc.BackgroundId ?? string.Empty).ToLowerInvariant();
            sb.Append('|')
              .Append(sc.SceneNumber).Append(':')
              .Append(chars).Append(':')
              .Append(props).Append(':')
              .Append(bg).Append(':')
              .Append(sc.NeedsVoice ? 'v' : '-')
              .Append(sc.NeedsBgm   ? 'b' : '-');
        }

        return sb.ToString();
    }

    private static string Sha256Hex(string canonical)
    {
        var bytes = Encoding.UTF8.GetBytes(canonical);
        var hash = SHA256.HashData(bytes);
        // 64-char lowercase hex (no separators).
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    // ─── Innovation 4.7 — Structural fingerprint ─────────────────────────
    //
    // The full DNA fingerprint = hash(scriptHash + visual recipe). The
    // STRUCTURAL fingerprint = hash(visual recipe ONLY) — i.e. everything
    // about the render EXCEPT the linguistic content.
    //
    // Two jobs with the same structural fingerprint share the entire
    // visual recipe (slots, mode, scene order, voice/bgm presence) but
    // may differ in script. That's exactly the surface for:
    //
    //   • Voice-only re-render — copy A's visuals, only re-render voice
    //     + audio mix. Typically 60-80% wall-time saving.
    //   • Translation cache — Hindi original + Tamil dub share visual
    //     structure; reuse all video assets.
    //   • A/B copy testing — try 3 scripts on one paid-for visual.
    //
    // Pinned: separate "v1s|" header so structural and full DNA
    // fingerprints can NEVER collide, even mathematically.

    /// <summary>Schema version for the structural fingerprint.</summary>
    public const string StructuralVersion = "v1s";

    /// <summary>
    /// Hash of the VISUAL recipe only (no scriptHash). Two jobs with the
    /// same structural fingerprint share all rendering except the words.
    /// </summary>
    public static string ComputeStructural(
        UserRenderIntent intent,
        RenderMode dominantMode,
        IReadOnlyList<AssetSlotBinding> slotBindings,
        IReadOnlyList<SceneAssetIntent> sceneIntents)
    {
        ArgumentNullException.ThrowIfNull(slotBindings);
        ArgumentNullException.ThrowIfNull(sceneIntents);

        var canonical = BuildStructuralCanonicalString(intent, dominantMode, slotBindings, sceneIntents);
        return Sha256Hex(canonical);
    }

    internal static string BuildStructuralCanonicalString(
        UserRenderIntent intent,
        RenderMode dominantMode,
        IReadOnlyList<AssetSlotBinding> slotBindings,
        IReadOnlyList<SceneAssetIntent> sceneIntents)
    {
        var sb = new StringBuilder(256);

        // Header — separate "v1s" anchor so structural never collides with full DNA.
        sb.Append(StructuralVersion).Append('|')
          .Append(intent).Append('|')
          .Append(dominantMode);

        // Asset slots — same canonicalisation as full DNA.
        var sortedSlots = slotBindings
            .OrderBy(b => b.Role,     StringComparer.Ordinal)
            .ThenBy(b => b.Identity, StringComparer.Ordinal)
            .ThenBy(b => b.MediaForm)
            .ThenBy(b => b.SlotId,   StringComparer.Ordinal)
            .ToArray();

        sb.Append("|slots:").Append(sortedSlots.Length);
        foreach (var s in sortedSlots)
        {
            var scenes = string.Join(",",
                (s.SceneNumbers ?? Array.Empty<int>())
                    .OrderBy(n => n)
                    .Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            sb.Append('|')
              .Append(s.Role).Append(':')
              .Append(s.Identity).Append(':')
              .Append(s.MediaForm).Append(':')
              .Append(scenes);
        }

        // Scenes — same canonicalisation as full DNA.
        var sortedScenes = sceneIntents.OrderBy(s => s.SceneNumber).ToArray();
        sb.Append("|scenes:").Append(sortedScenes.Length);
        foreach (var sc in sortedScenes)
        {
            var chars = string.Join(",",
                (sc.CharacterIds ?? Array.Empty<string>())
                    .Where(c => !string.IsNullOrEmpty(c))
                    .Select(c => c.ToLowerInvariant())
                    .OrderBy(c => c, StringComparer.Ordinal));
            var props = string.Join(",",
                (sc.PropIds ?? Array.Empty<string>())
                    .Where(p => !string.IsNullOrEmpty(p))
                    .Select(p => p.ToLowerInvariant())
                    .OrderBy(p => p, StringComparer.Ordinal));
            var bg = (sc.BackgroundId ?? string.Empty).ToLowerInvariant();
            sb.Append('|')
              .Append(sc.SceneNumber).Append(':')
              .Append(chars).Append(':')
              .Append(props).Append(':')
              .Append(bg).Append(':')
              .Append(sc.NeedsVoice ? 'v' : '-')
              .Append(sc.NeedsBgm   ? 'b' : '-');
        }

        return sb.ToString();
    }
}

/// <summary>
/// One row of the render-output cache: the bridge from a fingerprint to
/// the JobId whose render produced the canonical MP4 for that DNA.
/// </summary>
public sealed record RenderOutputCacheEntry(
    string Fingerprint,
    Guid SourceJobId,
    string ScriptHash,
    UserRenderIntent Intent,
    RenderMode DominantMode,
    int TotalSceneCount,
    long ActualWallTimeMs,
    DateTimeOffset CompletedAtUtc,
    int HitCount = 0);

/// <summary>
/// The fingerprint → MP4 cache. Persistence-layer agnostic — see
/// <c>EfRenderOutputCacheStore</c> for production and
/// <see cref="InMemoryRenderOutputCacheStore"/> for tests.
/// </summary>
public interface IRenderOutputCacheStore
{
    /// <summary>UPSERT-by-Fingerprint. Latest successful render wins.</summary>
    Task SaveAsync(RenderOutputCacheEntry entry, CancellationToken ct = default);

    /// <summary>Returns null when the fingerprint has never been seen.</summary>
    Task<RenderOutputCacheEntry?> GetAsync(string fingerprint, CancellationToken ct = default);

    /// <summary>
    /// Atomic cache-hit increment. Caller invokes when the orchestrator
    /// actually serves the cached MP4 (NOT on every lookup — only on actual reuse).
    /// No-op when the fingerprint is absent.
    /// </summary>
    Task IncrementHitAsync(string fingerprint, CancellationToken ct = default);
}

/// <summary>Process-local reference impl — used in tests + cold dev mode.</summary>
public sealed class InMemoryRenderOutputCacheStore : IRenderOutputCacheStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, RenderOutputCacheEntry> _byFingerprint =
        new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task SaveAsync(RenderOutputCacheEntry entry, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (string.IsNullOrWhiteSpace(entry.Fingerprint))
            throw new ArgumentException("fingerprint required.", nameof(entry));

        lock (_gate)
        {
            // UPSERT — preserve hit count across re-saves of the same DNA.
            var preservedHits = _byFingerprint.TryGetValue(entry.Fingerprint, out var prior)
                ? prior.HitCount
                : 0;
            _byFingerprint[entry.Fingerprint] = entry with { HitCount = preservedHits };
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<RenderOutputCacheEntry?> GetAsync(string fingerprint, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fingerprint))
            return Task.FromResult<RenderOutputCacheEntry?>(null);

        lock (_gate)
        {
            _byFingerprint.TryGetValue(fingerprint, out var entry);
            return Task.FromResult(entry);
        }
    }

    /// <inheritdoc />
    public Task IncrementHitAsync(string fingerprint, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fingerprint)) return Task.CompletedTask;
        lock (_gate)
        {
            if (_byFingerprint.TryGetValue(fingerprint, out var e))
                _byFingerprint[fingerprint] = e with { HitCount = e.HitCount + 1 };
        }
        return Task.CompletedTask;
    }
}
