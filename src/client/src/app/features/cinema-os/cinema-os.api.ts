// Cinema OS Phase X · A.9 (KAN-11)
// Thin HTTP clients for ScriptAnalyzerService (5030) and MotionDirectorService (5031),
// proxied through Ocelot at the same origin.

import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import type { DirectorBeat, RenderMode, RenderTier, ScriptAnalysis, ShotPlan } from './cinema-workspace.state';

/**
 * KAN-29 (Story 5) — Map a Cinema OS UX RenderMode to the orchestrator
 * `engineOverride` value carried by `/api/firstmovie/render`.
 *
 * `'Auto'` and `'Hybrid'` both mean "let the director's per-beat plan stand";
 * the renderer applies no override. Every other dropdown value pins the
 * full job to the corresponding `ShotEngine`. Non-voice beats pinned to
 * `TalkingCharacter3D` will honest-fail at render time — never silently
 * degraded.
 */
export function renderModeToEngineOverride(mode: RenderMode): string | null {
  switch (mode) {
    case 'Auto':
    case 'Hybrid':
      return null;
    case 'Slideshow':
      return 'Slideshow';
    case 'Parallax2_5D':
      return 'Parallax2_5D';
    case 'Cinematic3D':
      return 'Cinematic3D';
    case 'TalkingCharacter':
      return 'TalkingCharacter3D';
    default:
      return null;
  }
}

export interface FirstMovieRenderResult {
  success: boolean;
  manifestPath: string;
  videoPath: string | null;
  videoSha256: string | null;
  renderElapsedSec: number;
  failureStage: string | null;
  failureDetail: string | null;
}

/**
 * KAN-25 (Story 6) — Phase Y honest-fallback queued response. Returned with
 * HTTP 202 Accepted when the operator selects PremiumCloud but the Phase Y
 * hardware is offline (env var unset or endpoint not configured). The
 * operator-action string is surfaced verbatim in the UX so the user sees
 * exactly what to do next; no silent downgrade ever.
 */
export interface FirstMoviePhaseYQueued {
  queued: true;
  reason: string;
  operatorAction: string;
  requestHash: string;
  queuedAtUtc: string;
  ledgerPath: string;
}

/**
 * KAN-25 — Translate the Cinema OS UX render-tier dropdown into the backend
 * `RenderTier` enum (Standard / PremiumLocal / PremiumCloud). Legacy UX
 * labels (`FastPreview` / `CinemaX` / `CinemaY`) map onto the spec enum:
 *   - FastPreview → Standard (slideshow / quick local).
 *   - CinemaX     → PremiumLocal (full Cycles / SVD on the laptop).
 *   - CinemaY     → PremiumCloud (Phase Y rented compute, honest-queue
 *                   when offline).
 */
export function renderTierToBackend(tier: RenderTier): 'Standard' | 'PremiumLocal' | 'PremiumCloud' {
  switch (tier) {
    case 'FastPreview': return 'Standard';
    case 'CinemaX':     return 'PremiumLocal';
    case 'CinemaY':     return 'PremiumCloud';
  }
}

@Injectable({ providedIn: 'root' })
export class CinemaOsApi {
  private readonly http = inject(HttpClient);

  // Proxy paths — Ocelot routes /api/analyzer/** -> scriptanalyzerservice
  // and /api/director/** -> motiondirectorservice.
  async analyze(scriptId: string, beats: DirectorBeat[]): Promise<ScriptAnalysis> {
    const r = await firstValueFrom(
      this.http.post<{ analysis: ScriptAnalysis }>('/api/analyzer/analyze', { scriptId, beats })
    );
    return r.analysis;
  }

  async plan(
    scriptId: string,
    beats: DirectorBeat[],
    analysis: ScriptAnalysis | null,
    overrides: Record<string, string> | null = null
  ): Promise<ShotPlan> {
    const r = await firstValueFrom(
      this.http.post<{ plan: ShotPlan }>('/api/director/plan', { scriptId, beats, analysis, overrides })
    );
    return r.plan;
  }

  /**
   * KAN-29 — POST `/api/firstmovie/render` with the Cinema OS render-mode
   * dropdown selection translated into an `engineOverride`. Per-beat pins
   * are passed via `engineOverrides` (beatId → ShotEngine string).
   * KAN-25 — Render-tier dropdown selection translated into `renderTier`.
   * The orchestrator may respond with HTTP 202 + `FirstMoviePhaseYQueued`
   * if PremiumCloud is requested while Phase Y hardware is offline; the
   * caller must distinguish via the `queued` discriminator.
   */
  async renderFirstMovie(
    renderMode: RenderMode,
    renderTier: RenderTier | null = null,
    perBeatOverrides: Record<string, string> | null = null,
    outputFileName: string | null = null,
    forceRebuild = false
  ): Promise<FirstMovieRenderResult | FirstMoviePhaseYQueued> {
    const engineOverride = renderModeToEngineOverride(renderMode);
    const body: Record<string, unknown> = { forceRebuild };
    if (engineOverride) body['engineOverride'] = engineOverride;
    if (perBeatOverrides && Object.keys(perBeatOverrides).length > 0) {
      body['engineOverrides'] = perBeatOverrides;
    }
    if (outputFileName) body['outputFileName'] = outputFileName;
    if (renderTier) body['renderTier'] = renderTierToBackend(renderTier);
    return firstValueFrom(
      this.http.post<FirstMovieRenderResult | FirstMoviePhaseYQueued>('/api/firstmovie/render', body)
    );
  }
}
