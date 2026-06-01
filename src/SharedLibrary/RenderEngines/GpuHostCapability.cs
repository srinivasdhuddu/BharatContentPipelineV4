// P1.12 — Signed pin of the Blender 5.1 + EEVEE-Next GPU host
// capability surface. Pure-static, deterministic, sealed. Reason-trace
// Ns: cinema.prelaunch.gpu-host. Values mirror the locked
// `src/BlenderWorker/Dockerfile` runtime stage + `docker-compose.yml`
// `blenderworker` service.
//
// AUDIT (2026-05-14):
//   • Dockerfile (runtime stage) pins linuxserver/blender:latest
//     (Blender 5.1.1 build 2026-04-14) by digest. EEVEE-Next on Vulkan
//     is the default in 5.1. xvfb-run for headless (NEVER EGL, per
//     Tier C C3).
//   • docker-compose.yml `blenderworker` service reserves 1 nvidia GPU
//     with capabilities=[gpu] and exports NVIDIA_DRIVER_CAPABILITIES=
//     compute,utility. Charter defaults CYCLES_SAMPLES=1,
//     CYCLES_RESOLUTION_PERCENTAGE=25 (low-cost smoke).
//   • KAN-355 docs reference Blender 4.5 EEVEE-Next on Vulkan per
//     BLENDER_CAPABILITY_AUDIT_2026 §8.1.1. This file pins 5.1 as
//     stated in brother's PRELAUNCH_LOCK_PLAN (Phase 1 DoD). The 4.5
//     docs-drift is honestly flagged in GPU_HOST_RUNBOOK.md Honest
//     Deferrals — a documentation reconciliation sub-item, NOT a
//     runtime regression.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.RenderEngines;

/// <summary>
/// P1.12 — Locked descriptor for a single GPU-host capability axis.
/// Pure data; reason-trace Ns is the static container's Ns.
/// </summary>
public sealed record GpuHostCapabilityAxis(
    string Name,
    string Value,
    string Source);

/// <summary>
/// P1.12 — Pure-static pin of the Blender 5.1 + EEVEE-Next GPU host
/// surface. Stays frozen so any drift in Dockerfile / compose
/// triggers a lint test failure.
/// </summary>
public static class GpuHostCapability
{
    public const string Ns = "cinema.prelaunch.gpu-host";

    public const string BlenderVersion          = "5.1.1";
    public const string BlenderImageRef         = "lscr.io/linuxserver/blender:latest";
    public const string RenderEngine            = "EEVEE-Next";
    public const string RenderBackend           = "Vulkan";
    public const string HeadlessDisplay         = "xvfb-run";
    public const string ColorPipeline           = "AgX/Rec.709";
    public const string FfmpegBin               = "/usr/bin/ffmpeg";
    public const string BlenderBin              = "/usr/bin/blender";
    public const string MinNvidiaDriver         = "535";
    public const string GpuModel                = "RTX 3070 Laptop";
    public const int    GpuVramGb               = 8;
    public const string NvidiaDriverCapabilities = "compute,utility";
    public const string GpuDeviceDriver         = "nvidia";
    public const int    GpuDeviceCount          = 1;

    /// <summary>Locked axis table — sorted Ordinal by axis name.</summary>
    public static readonly ImmutableArray<GpuHostCapabilityAxis> Axes =
        ImmutableArray.Create(
            new GpuHostCapabilityAxis("BlenderBin",               BlenderBin,                 "Dockerfile.runtime"),
            new GpuHostCapabilityAxis("BlenderImageRef",          BlenderImageRef,            "Dockerfile.runtime"),
            new GpuHostCapabilityAxis("BlenderVersion",           BlenderVersion,             "Dockerfile.runtime"),
            new GpuHostCapabilityAxis("ColorPipeline",            ColorPipeline,              "RealtimeRenderPathPlanner"),
            new GpuHostCapabilityAxis("FfmpegBin",                FfmpegBin,                  "Dockerfile.runtime"),
            new GpuHostCapabilityAxis("GpuDeviceCount",           GpuDeviceCount.ToString(),  "docker-compose.yml"),
            new GpuHostCapabilityAxis("GpuDeviceDriver",          GpuDeviceDriver,            "docker-compose.yml"),
            new GpuHostCapabilityAxis("GpuModel",                 GpuModel,                   "operator-host"),
            new GpuHostCapabilityAxis("GpuVramGb",                GpuVramGb.ToString(),       "operator-host"),
            new GpuHostCapabilityAxis("HeadlessDisplay",          HeadlessDisplay,            "Dockerfile.runtime"),
            new GpuHostCapabilityAxis("MinNvidiaDriver",          MinNvidiaDriver,            "Dockerfile.runtime"),
            new GpuHostCapabilityAxis("NvidiaDriverCapabilities", NvidiaDriverCapabilities,   "docker-compose.yml"),
            new GpuHostCapabilityAxis("RenderBackend",            RenderBackend,              "Dockerfile.runtime"),
            new GpuHostCapabilityAxis("RenderEngine",             RenderEngine,               "Dockerfile.runtime")
        );

    /// <summary>Lookup by axis name. Throws <see cref="KeyNotFoundException"/> with Ns prefix.</summary>
    public static GpuHostCapabilityAxis For(string axisName)
    {
        ArgumentNullException.ThrowIfNull(axisName);
        foreach (var a in Axes)
            if (string.Equals(a.Name, axisName, StringComparison.Ordinal)) return a;
        throw new KeyNotFoundException(Ns + "|axis-unknown|" + axisName);
    }

    /// <summary>Canonical axis names sorted Ordinal — pinned so reorder is a lint failure.</summary>
    public static readonly ImmutableArray<string> CanonicalAxisNames =
        Axes.Select(a => a.Name).OrderBy(n => n, StringComparer.Ordinal).ToImmutableArray();
}
