import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { SlideshowRecipe, RecipeVerifyResult } from '../models/slideshow-recipe.models';

/**
 * INNOVATION-LOCK Phase 1.9 — client for the deterministic recipe endpoint.
 * Same query string -> byte-equal canonical JSON across calls (the
 * determinism contract proven by SlideshowEndToEndDeterminismTests).
 */
@Injectable({ providedIn: 'root' })
export class SlideshowRecipeService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/api/innovation-lock/slideshow`;

  getRecipe(opts: {
    jobId?: string;
    seed?: number;
    topic?: string;
    language?: string;
    duration?: number;
  } = {}): Observable<SlideshowRecipe> {
    let params = new HttpParams();
    if (opts.jobId !== undefined) params = params.set('jobId', opts.jobId);
    if (opts.seed !== undefined) params = params.set('seed', String(opts.seed));
    if (opts.topic !== undefined) params = params.set('topic', opts.topic);
    if (opts.language !== undefined) params = params.set('language', opts.language);
    if (opts.duration !== undefined) params = params.set('duration', String(opts.duration));
    return this.http.get<SlideshowRecipe>(`${this.base}/recipe`, { params });
  }

  verify(opts: { jobId?: string; seed?: number; language?: string; } = {}): Observable<RecipeVerifyResult> {
    let params = new HttpParams();
    if (opts.jobId !== undefined) params = params.set('jobId', opts.jobId);
    if (opts.seed !== undefined) params = params.set('seed', String(opts.seed));
    if (opts.language !== undefined) params = params.set('language', opts.language);
    return this.http.get<RecipeVerifyResult>(`${this.base}/verify`, { params });
  }
}
