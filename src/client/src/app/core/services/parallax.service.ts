import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface ParallaxPose {
  fgDx: number; fgDy: number;
  bgDx: number; bgDy: number;
}

export interface ParallaxShotProjection {
  index: number;
  state: string;
  duration: number;
  depthHash: string;
  fg: number; mg: number; bg: number;
  samples: number;
  lastPose: ParallaxPose;
}

export interface ParallaxPacing {
  states: number[];
  lengths: number[];
  stationaryDist: number[];
  totalSeconds: number;
}

export interface ParallaxPlanResponse {
  jobId: string;
  seed: number;
  width: number; height: number; fps: number;
  manifestHash: string;
  pacing: ParallaxPacing;
  shots: ParallaxShotProjection[];
  reasons: string[];
}

@Injectable({ providedIn: 'root' })
export class ParallaxService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/api/innovation-lock/parallax`;

  plan(body: { jobId: string; seed: number; prompts: string[]; width?: number; height?: number; fps?: number; }):
    Observable<ParallaxPlanResponse> {
    return this.http.post<ParallaxPlanResponse>(`${this.base}/plan`, body);
  }
}
