// RCOS-L8.5 — Realtime render path planner.
//
// Pure stateless static. Given (jobId, worldId, shotId, scale tier),
// builds + signs a RealtimeRenderPathBundle pinned to Blender 4.5
// EEVEE-Next on Vulkan, with AgX view-transform, key/fill/rim hero
// lights, NPR Raycast contour lookdev, and a per-tier frame budget.
//
// Frame budget tiers (per BLENDER_CAPABILITY_AUDIT_2026 §8.1.1 — the
// audit measured ~38s cold-start on 4.2.3 + xvfb; 5.1 Vulkan claims
// ~4x improvement giving ~10s. We pin honest, conservative numbers):
//
//   Tier      TargetFps  TargetFrameMs  ColdStartMs  WarmCacheFrameMs
//   Intimate  60         16             10000        14
//   Epic      30         33             12000        28
//   Cosmic    24         41             16000        38
//
// Reason-trace: cinema.rcos.renderpath

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using SharedLibrary.Intelligence.WorldSynthesis.V1;

namespace SharedLibrary.Intelligence.RenderPath.V1;

public static class RealtimeRenderPathPlanner
{
    public const string Ns = "cinema.rcos.renderpath";
    public const string FixedUtcIso = "2026-05-12T12:00:00Z";

    public static RealtimeRenderPathBundle Plan(
        string jobId,
        string worldId,
        string shotId,
        WorldScaleTier scaleTier,
        string heroCollectionTag,
        BigInteger d, BigInteger eExp, BigInteger n,
        RenderEngineBackend backend = RenderEngineBackend.EeveeNextVulkan,
        ViewTransform viewTransform = ViewTransform.AgX,
        DisplayDevice displayDevice = DisplayDevice.Rec709,
        string lookdev = "npr-mythology",
        string? composedAtUtcIso = null)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new ArgumentException($"{Ns}|jobId-empty", nameof(jobId));
        if (string.IsNullOrWhiteSpace(worldId)) throw new ArgumentException($"{Ns}|worldId-empty", nameof(worldId));
        if (string.IsNullOrWhiteSpace(shotId)) throw new ArgumentException($"{Ns}|shotId-empty", nameof(shotId));
        if (string.IsNullOrWhiteSpace(heroCollectionTag))
            throw new ArgumentException($"{Ns}|heroCollection-empty", nameof(heroCollectionTag));

        var budget = BudgetForTier(scaleTier);
        var color = new ColorPipeline(
            ViewTransform: viewTransform,
            Look: viewTransform == ViewTransform.AgX ? "AgX - Base Contrast" : "Medium Contrast",
            DisplayDevice: displayDevice,
            ExposureEvThousandths: 0,
            GammaThousandths: 1000);

        var lights = BuildHeroLightBank(heroCollectionTag, scaleTier);

        var lookDev = new MaterialLookDev(
            Lookdev: lookdev,
            MultiScatterSss: true,
            ThinFilmThicknessNm: 600,
            RaycastNprContour: string.Equals(lookdev, "npr-mythology", StringComparison.Ordinal));

        bool realtime = budget.MeetsRealtime;

        var draft = new RealtimeRenderPathBundle(
            Schema: RealtimeRenderPathBundle.SchemaTag,
            JobId: jobId,
            WorldId: worldId,
            ShotId: shotId,
            Backend: backend,
            EnginePinVersion: RealtimeRenderPathBundle.DefaultEnginePin,
            Color: color,
            Lights: lights,
            LookDev: lookDev,
            Budget: budget,
            RealtimeAccepted: realtime,
            RenderScriptHashBlake2b: "",
            ComposedAtUtcIso: composedAtUtcIso ?? FixedUtcIso,
            PathHashBlake2b: "",
            SignatureHex: "");

        byte[] script = EeveeRenderScriptEmitter.Emit(draft);
        string scriptHash = EeveeRenderScriptEmitter.Hash(script);
        var withScript = draft with { RenderScriptHashBlake2b = scriptHash };

        if (!realtime)
            throw new InvalidOperationException(
                string.Format(CultureInfo.InvariantCulture,
                    "{0}|realtime-rejected|warm={1}|target={2}",
                    Ns, budget.WarmCacheFrameMillis, budget.TargetFrameMillis));

        return RenderPathBundleSigner.Sign(withScript, d, eExp, n);
    }

    private static FrameBudget BudgetForTier(WorldScaleTier tier) => tier switch
    {
        WorldScaleTier.Intimate => new FrameBudget(TargetFps: 60, TargetFrameMillis: 16, ColdStartBudgetMillis: 10000, WarmCacheFrameMillis: 14),
        WorldScaleTier.Epic     => new FrameBudget(TargetFps: 30, TargetFrameMillis: 33, ColdStartBudgetMillis: 12000, WarmCacheFrameMillis: 28),
        WorldScaleTier.Cosmic   => new FrameBudget(TargetFps: 24, TargetFrameMillis: 41, ColdStartBudgetMillis: 16000, WarmCacheFrameMillis: 38),
        _ => throw new InvalidOperationException($"{Ns}|unknown-tier:{tier}"),
    };

    private static ImmutableArray<LightLink> BuildHeroLightBank(string heroCollectionTag, WorldScaleTier tier)
    {
        // Per §8.3.2: 4.5 physical stops (temperature_K, exposure_EV, normalize).
        // Conservative cinematic 3-point + HDRI bank. Tier influences fill cool-down.
        int fillKelvin = tier switch
        {
            WorldScaleTier.Intimate => 5600,
            WorldScaleTier.Epic     => 6500,
            WorldScaleTier.Cosmic   => 7500,
            _ => 6500,
        };

        var b = ImmutableArray.CreateBuilder<LightLink>(4);
        b.Add(new LightLink(Tag: "hero_key",  Role: HeroLightRole.Key,  TemperatureKelvin: 4800, ExposureEvThousandths: 1500, Normalize: true, HeroCollectionTag: heroCollectionTag, ShadowLinked: true));
        b.Add(new LightLink(Tag: "hero_fill", Role: HeroLightRole.Fill, TemperatureKelvin: fillKelvin, ExposureEvThousandths: -500, Normalize: true, HeroCollectionTag: heroCollectionTag, ShadowLinked: false));
        b.Add(new LightLink(Tag: "hero_rim",  Role: HeroLightRole.Rim,  TemperatureKelvin: 3200, ExposureEvThousandths: 750, Normalize: true, HeroCollectionTag: heroCollectionTag, ShadowLinked: true));
        b.Add(new LightLink(Tag: "world_hdri", Role: HeroLightRole.Hdri, TemperatureKelvin: 0, ExposureEvThousandths: 0, Normalize: false, HeroCollectionTag: "world", ShadowLinked: false));
        return b.MoveToImmutable();
    }
}
