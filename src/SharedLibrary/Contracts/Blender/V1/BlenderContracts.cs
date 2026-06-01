// BL.1 — Blender bus contracts (replaces _Placeholder.cs).
// Locked surface for every message that crosses the canonical RabbitMQ bus
// in the Blender domain (per ADR-0006 + RELI exchange list).
//
// Producers:
//   • CinematicRenderService (RabbitMqBlenderJobService) emits commands.
// Consumers:
//   • BlenderWorker (Python, BL.6) consumes commands, emits completion/failed.
//   • CinematicRenderService (BlenderCompletionHandler) signals TaskCompletionSource.
//
// Exchange: "blender" (locked at BusOptions.LockedExchanges).
// Routing keys:
//   blender.render.character.requested
//   blender.render.scene.requested
//   blender.job.completed
//   blender.job.failed

using System;
using SharedLibrary.Enums;

namespace SharedLibrary.Contracts.Blender.V1;

/// <summary>
/// Command — render a single character (PNG + glTF) via Blender shape-keys.
/// Consumed by <c>BlenderWorker.render_character.py</c> at BL.3.
/// </summary>
public sealed record BlenderRenderCharacterCommand(
    Guid JobId,
    Guid CharacterIdentityId,
    string Archetype,            // BlenderArchetypes.* (DivineWarrior | Sage | Devotee | CommonPerson)
    int Age,
    string Build,                // "slim" | "average" | "athletic" | "stout"
    string SkinTone,             // semantic descriptor + hex hint
    string Attire,               // semantic descriptor (e.g. "saffron-robes")
    string Nativity,             // ISO-3166-1 region hint (defaults to "IN")
    string Pose,                 // PoseLibrary key (e.g. "neutral" | "hand-raised" | "seated")
    string Expression,           // EmotionClass key (e.g. "calm" | "compassion" | "resolute")
    string Lighting,             // "warm-golden" | "cool-blue" | "studio-neutral" | …
    string OutputPngPath,
    string OutputGltfPath);

/// <summary>
/// Command — render a full Blender scene to MP4 (Cycles → Eevee fallback).
/// Carries a normalised <c>BlenderJobSpec</c> shape so the worker decodes once.
/// Consumed by <c>BlenderWorker.render_scene.py</c> at BL.4.
/// </summary>
public sealed record BlenderRenderSceneCommand(
    Guid JobId,
    int? SceneNumber,
    RenderMode Mode,             // BlenderParametric | BlenderAutoDirected
    string Archetype,
    string Environment,          // BlenderEnvironments.* key
    string CameraPreset,         // BlenderCameraPresets.* key
    string RenderIrPath,         // canonical RenderIR JSON
    string OutputMp4Path,
    float ProceduralIntensity,   // 0..1 (1 = full procedural, 0 = mostly assets)
    decimal CostCeilingUsd);

/// <summary>
/// Event — a previously submitted Blender job rendered successfully.
/// Consumed by <c>BlenderCompletionHandler</c> in CinematicRenderService.
/// </summary>
public sealed record BlenderJobCompletedEvent(
    Guid JobId,
    int? SceneNumber,
    string OutputMp4Path,
    TimeSpan ActualDuration,
    decimal ActualCostUsd,
    string ProducedByEngineId);  // "blender-parametric-v1" | "blender-auto-directed-v1"

/// <summary>
/// Event — a Blender job failed.  Carries a structured reason for ML head 1
/// retraining + lab-feedback ledger emission via FallbackRenderEngine.
/// </summary>
public sealed record BlenderJobFailedEvent(
    Guid JobId,
    int? SceneNumber,
    string FailureReason,        // free-form (renderer error / SIGKILL / timeout / out-of-budget)
    string FailureCategory,      // "renderer" | "infrastructure" | "timeout" | "budget"
    bool Retryable);
