// VL.cog.assetplan — Asset Plan Projector.
//
// Closes the architecture-review correction:
//
//   "Render Mode MUST be decided BEFORE asset generation
//      Mode    Asset Type
//      2.5D    images
//      Blender 3D models
//      Slideshow static"
//
//   "Asset Pipeline must be completely independent from Render Engine"
//
//   "Don't generate assets blindly → huge cost"
//
// Position in the cognitive plane (pure-projection layer):
//
//   ScriptLocked
//     → JobRenderModeProfiler  (which mode per scene)
//     → RenderEngineRouter     (which engine, sync/async, unroutable list)
//     → ★ AssetPlanProjector ★ (THIS FILE — typed asset contract)
//     → AssetReuseEngine       (reuse vs regenerate per requirement)
//     → JobLifecycleCoordinator (gates rendering until Ready)
//
// What this file locks (no I/O, no clock, deterministic):
//
//   1. MODE → MEDIA FORM mapping
//        Slideshow              → StaticImage
//        Parallax2_5D          → Image
//        CharacterAnimated      → Image
//        WorldSim               → Image
//        BlenderParametric      → Model3D
//        BlenderAutoDirected    → Model3D
//      Voice and BGM are ALWAYS Audio (mode-independent — same asset
//      drives a slideshow scene and a Blender scene).
//
//   2. DEDUP RULE — same (role, identity, mediaForm) used by N scenes
//      collapses to ONE AssetRequirement. The binding lists all scenes.
//      This is the cost guard the review demanded.
//
//   3. UNROUTABLE-SCENE SKIP — scenes in
//      RenderEngineRoutingPlan.UnroutableSceneNumbers contribute ZERO
//      requirements. We don't pay to generate assets for a scene that
//      will never render. The lifecycle's hard rule will refuse to start
//      anyway; the projector ensures the asset queue is informed.
//
//   4. SLOT-ID CONVENTION — "{role}:{identity}:{mediaForm}" lowercase.
//      Identity-stable + media-form-aware so the global asset library
//      can serve a 2D image of "priest" alongside the 3D model of
//      "priest" for the same job without colliding.
//
//   5. DETERMINISM — every output collection is sorted by a stable key
//      (SlotId Ordinal). Repeated invocations produce byte-identical
//      JobAssetPlans. This is what makes the projector replayable for
//      Phase E feedback ledgers.

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>The physical artifact form an asset must take to satisfy a render mode.</summary>
public enum AssetMediaForm
{
    /// <summary>2D raster suitable for parallax / 2.5D layers (Parallax2_5D, CharacterAnimated, WorldSim).</summary>
    Image = 1,
    /// <summary>Static still image (Slideshow — no parallax, no animation).</summary>
    StaticImage = 2,
    /// <summary>3D model / rig consumable by the Blender worker.</summary>
    Model3D = 3,
    /// <summary>Audio waveform — voice or BGM. Mode-independent.</summary>
    Audio = 4,
}

/// <summary>Per-scene narrative intent extracted upstream from the locked script.</summary>
public sealed record SceneAssetIntent(
    int SceneNumber,
    IReadOnlyList<string> CharacterIds,
    IReadOnlyList<string> PropIds,
    string? BackgroundId,
    bool NeedsVoice,
    bool NeedsBgm)
{
    public static SceneAssetIntent Empty(int sceneNumber) =>
        new(sceneNumber, Array.Empty<string>(), Array.Empty<string>(), null, false, false);
}

/// <summary>One asset slot, deduplicated across all scenes that share the same (role, identity, mediaForm).</summary>
public sealed record AssetSlotBinding(
    string SlotId,
    string Role,            // character | prop | background | voice | bgm
    string Identity,        // "priest" | "temple" | "narrator" | … (lowercased)
    AssetMediaForm MediaForm,
    IReadOnlyList<int> SceneNumbers);

/// <summary>
/// The job-level asset contract. Hands typed AssetRequirements to AssetReuseEngine
/// and typed bindings back to the IR builder.
/// </summary>
public sealed record JobAssetPlan(
    Guid JobId,
    IReadOnlyList<AssetRequirement> Requirements,
    IReadOnlyList<AssetSlotBinding> Bindings,
    int CharacterRequirementCount,
    int PropRequirementCount,
    int BackgroundRequirementCount,
    int VoiceRequirementCount,
    int BgmRequirementCount,
    int Image2DCount,
    int StaticImageCount,
    int Model3DCount,
    int AudioCount,
    IReadOnlyList<int> SkippedSceneNumbers,
    bool IsEmpty);

public static class AssetPlanProjector
{
    /// <summary>
    /// Project a typed asset plan from the mode plan + routing plan + per-scene intents.
    /// Pure: no I/O, no clock, deterministic.
    /// </summary>
    public static JobAssetPlan Project(
        Guid jobId,
        SceneRenderPlan modePlan,
        RenderEngineRoutingPlan routing,
        IReadOnlyList<SceneAssetIntent> intents)
    {
        ArgumentNullException.ThrowIfNull(modePlan);
        ArgumentNullException.ThrowIfNull(routing);
        ArgumentNullException.ThrowIfNull(intents);

        // Index routing's effective mode per scene — we use the EFFECTIVE
        // mode (post-fallback) so a Blender→Parallax2_5D fallback emits
        // image requirements, not model3D. This honors the review:
        // "asset type depends on the mode that will actually render".
        var effectiveModeByScene = routing.Assignments
            .ToDictionary(a => a.SceneNumber, a => a.EffectiveMode);

        var unroutable = new HashSet<int>(routing.UnroutableSceneNumbers);
        var intentByScene = intents.ToDictionary(i => i.SceneNumber);

        // Slot accumulator: SlotId → (role, identity, mediaForm, scenes).
        // Sorted dictionary so output is deterministic regardless of input
        // scene ordering.
        var slots = new SortedDictionary<string, SlotAccumulator>(StringComparer.Ordinal);

        foreach (var decision in modePlan.Decisions.OrderBy(d => d.SceneNumber))
        {
            var sceneNumber = decision.SceneNumber;

            // Skip unroutable — cost guard.
            if (unroutable.Contains(sceneNumber)) continue;

            // Skip scenes routing didn't see (defensive — modePlan and
            // routing should be congruent, but never trust upstream).
            if (!effectiveModeByScene.TryGetValue(sceneNumber, out var effectiveMode)) continue;

            // Skip scenes with no narrative intent (silent / placeholder).
            if (!intentByScene.TryGetValue(sceneNumber, out var intent)) continue;

            var visualForm = MapVisualMediaForm(effectiveMode);

            foreach (var characterId in intent.CharacterIds)
                Accumulate(slots, "character", characterId, visualForm, sceneNumber);

            foreach (var propId in intent.PropIds)
                Accumulate(slots, "prop", propId, visualForm, sceneNumber);

            if (!string.IsNullOrWhiteSpace(intent.BackgroundId))
                Accumulate(slots, "background", intent.BackgroundId!, visualForm, sceneNumber);

            // Audio is mode-independent.
            if (intent.NeedsVoice)
                Accumulate(slots, "voice", $"scene-{sceneNumber}", AssetMediaForm.Audio, sceneNumber);
            if (intent.NeedsBgm)
                Accumulate(slots, "bgm", $"scene-{sceneNumber}", AssetMediaForm.Audio, sceneNumber);
        }

        // Materialize bindings + AssetRequirements. Both orderings are
        // SlotId-Ordinal so the output is byte-stable.
        var bindings = new List<AssetSlotBinding>(slots.Count);
        var requirements = new List<AssetRequirement>(slots.Count);

        foreach (var (slotId, acc) in slots)
        {
            var sceneNumbers = acc.Scenes.OrderBy(n => n).ToArray();
            bindings.Add(new AssetSlotBinding(
                slotId, acc.Role, acc.Identity, acc.MediaForm, sceneNumbers));

            requirements.Add(new AssetRequirement(slotId, acc.Role));
        }

        return new JobAssetPlan(
            JobId: jobId,
            Requirements: requirements,
            Bindings: bindings,
            CharacterRequirementCount: bindings.Count(b => b.Role == "character"),
            PropRequirementCount:      bindings.Count(b => b.Role == "prop"),
            BackgroundRequirementCount:bindings.Count(b => b.Role == "background"),
            VoiceRequirementCount:     bindings.Count(b => b.Role == "voice"),
            BgmRequirementCount:       bindings.Count(b => b.Role == "bgm"),
            Image2DCount:              bindings.Count(b => b.MediaForm == AssetMediaForm.Image),
            StaticImageCount:          bindings.Count(b => b.MediaForm == AssetMediaForm.StaticImage),
            Model3DCount:              bindings.Count(b => b.MediaForm == AssetMediaForm.Model3D),
            AudioCount:                bindings.Count(b => b.MediaForm == AssetMediaForm.Audio),
            SkippedSceneNumbers:       routing.UnroutableSceneNumbers.OrderBy(n => n).ToArray(),
            IsEmpty:                   bindings.Count == 0);
    }

    /// <summary>
    /// Locked mode → media form mapping.
    /// Review: 2.5D=images, Slideshow=static, Blender=3D models.
    /// </summary>
    public static AssetMediaForm MapVisualMediaForm(RenderMode mode) => mode switch
    {
        RenderMode.Slideshow            => AssetMediaForm.StaticImage,
        RenderMode.Parallax2_5D        => AssetMediaForm.Image,
        RenderMode.CharacterAnimated    => AssetMediaForm.Image,
        RenderMode.WorldSim             => AssetMediaForm.Image,
        RenderMode.BlenderParametric    => AssetMediaForm.Model3D,
        RenderMode.BlenderAutoDirected  => AssetMediaForm.Model3D,
        _                               => AssetMediaForm.Image, // safe default
    };

    private static void Accumulate(
        SortedDictionary<string, SlotAccumulator> slots,
        string role,
        string identity,
        AssetMediaForm mediaForm,
        int sceneNumber)
    {
        var normalizedIdentity = identity.Trim().ToLowerInvariant();
        if (normalizedIdentity.Length == 0) return;

        var slotId = $"{role}:{normalizedIdentity}:{MediaFormSlug(mediaForm)}";
        if (!slots.TryGetValue(slotId, out var acc))
        {
            acc = new SlotAccumulator(role, normalizedIdentity, mediaForm);
            slots[slotId] = acc;
        }
        acc.Scenes.Add(sceneNumber);
    }

    private static string MediaFormSlug(AssetMediaForm f) => f switch
    {
        AssetMediaForm.Image       => "image",
        AssetMediaForm.StaticImage => "static",
        AssetMediaForm.Model3D     => "model3d",
        AssetMediaForm.Audio       => "audio",
        _                          => "image",
    };

    private sealed class SlotAccumulator
    {
        public string Role { get; }
        public string Identity { get; }
        public AssetMediaForm MediaForm { get; }
        public SortedSet<int> Scenes { get; } = new();

        public SlotAccumulator(string role, string identity, AssetMediaForm mediaForm)
        {
            Role = role;
            Identity = identity;
            MediaForm = mediaForm;
        }
    }
}
