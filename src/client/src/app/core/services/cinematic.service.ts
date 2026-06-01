import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface CinematicIdentity {
  id: string; archetype: string; outfit: string; identityHash: string;
}
export interface CinematicLightingPreset {
  name: string; kelvin: number; keyIntensity: number; fillIntensity: number;
  backIntensity: number; gamma: number; hash: string;
}
export interface CinematicShotProjection {
  index: number; shotType: string; stateLabel: string;
  durationSeconds: number; frames: number;
  characterId: string; lightingPreset: string; blenderHash: string;
}
export interface CinematicPlanResponse {
  jobId: string; seed: number; mode: string;
  width: number; height: number; fps: number;
  manifestHash: string;
  backgroundParallaxHash: string | null;
  identityDriftMax: number; motionVectorMax: number;
  intrinsics: { focal: number; aspect: number; fx: number; fy: number; cx: number; cy: number; hash: string; };
  shots: CinematicShotProjection[];
  reasons: string[];
}

@Injectable({ providedIn: 'root' })
export class CinematicService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/api/innovation-lock/cinematic`;

  characters(): Observable<{ archetypes: string[]; outfits: string[]; identities: CinematicIdentity[] }> {
    return this.http.get<{ archetypes: string[]; outfits: string[]; identities: CinematicIdentity[] }>(`${this.base}/characters`);
  }
  lighting(): Observable<{ presets: CinematicLightingPreset[] }> {
    return this.http.get<{ presets: CinematicLightingPreset[] }>(`${this.base}/lighting`);
  }
  plan(body: {
    jobId: string; seed: number; prompts: string[];
    archetype: string; outfit: string; lightingName: string; hybrid: boolean;
    width?: number; height?: number; fps?: number;
  }): Observable<CinematicPlanResponse> {
    return this.http.post<CinematicPlanResponse>(`${this.base}/plan`, body);
  }
}
