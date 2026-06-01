import { Injectable, inject, signal } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

// ═══════════════════════════════════════════════════════════════════════════════
// Types — mirror LabService DTOs
// ═══════════════════════════════════════════════════════════════════════════════

export type LabAssetKind =
  | 'SceneImage' | 'CharacterImage' | 'BackgroundMusic'
  | 'VoiceAudio' | 'CinematicVideo' | 'ThumbnailImage';

export interface AssetRow {
  id: string;
  kind: LabAssetKind;
  relativePath: string;
  url: string;
  displayName: string;
  fileSizeBytes: number;
  modifiedUtc: string;
  isFavorite: boolean;
  reuseCount: number;
  tags: string[];
  jobId?: string;
  language?: string;
}

export interface AssetListResponse {
  total: number;
  page: number;
  pageSize: number;
  items: AssetRow[];
  countsByKind: Record<string, number>;
}

export interface AssetStats {
  sceneImages: number;
  characterImages: number;
  backgroundMusic: number;
  voiceAudio: number;
  cinematicVideos: number;
  favorites: number;
  totalBytes: number;
}

export interface SceneDto {
  sceneNumber: number;
  narrationSegment: string;
  imageUrl?: string;
  imageRelativePath?: string;
  startMs?: number;
  durationMs?: number;
  hasEdits: boolean;
  version: number;
}

export interface SceneListResponse {
  jobId: string;
  language: string;
  totalDurationSec?: number;
  scenes: SceneDto[];
}

export interface UpdateSceneRequest {
  narrationText?: string;
  imageRelativePath?: string;
  bgmRelativePath?: string;
  startMs?: number;
  durationMs?: number;
  paramsJson?: string;
  editedBy?: string;
}

export interface RegenerateSceneImageRequest {
  visualDescription?: string;
  visualArtStyle?: string;
  editedBy?: string;
}

// ═══════════════════════════════════════════════════════════════════════════════
// Service
// ═══════════════════════════════════════════════════════════════════════════════

@Injectable({ providedIn: 'root' })
export class LabService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/api/lab`;

  // Reactive caches for the asset library.
  readonly assets  = signal<AssetRow[]>([]);
  readonly totalAssets = signal<number>(0);
  readonly countsByKind = signal<Record<string, number>>({});
  readonly stats   = signal<AssetStats | null>(null);
  readonly loading = signal<boolean>(false);
  readonly error   = signal<string | null>(null);

  // ── Asset Library ───────────────────────────────────────────────────────────

  listAssets(opts: {
    kind?: LabAssetKind; q?: string; favoritesOnly?: boolean;
    page?: number; pageSize?: number;
  } = {}): Observable<AssetListResponse> {
    let p = new HttpParams();
    if (opts.kind)          p = p.set('kind', opts.kind);
    if (opts.q)             p = p.set('q', opts.q);
    if (opts.favoritesOnly) p = p.set('favoritesOnly', 'true');
    p = p.set('page', String(opts.page ?? 1));
    p = p.set('pageSize', String(opts.pageSize ?? 60));
    return this.http.get<AssetListResponse>(`${this.base}/assets`, { params: p });
  }

  getStats(): Observable<AssetStats> {
    return this.http.get<AssetStats>(`${this.base}/assets/stats`);
  }

  toggleFavorite(relativePath: string, kind: LabAssetKind, isFavorite: boolean) {
    const params = new HttpParams().set('relativePath', relativePath).set('kind', kind);
    return this.http.post(`${this.base}/assets/favorite`, { isFavorite }, { params });
  }

  setTags(relativePath: string, kind: LabAssetKind, tags: string[]) {
    const params = new HttpParams().set('relativePath', relativePath).set('kind', kind);
    return this.http.post(`${this.base}/assets/tags`, { tags }, { params });
  }

  bumpReuse(relativePath: string, kind: LabAssetKind) {
    const params = new HttpParams().set('relativePath', relativePath).set('kind', kind);
    return this.http.post(`${this.base}/assets/reuse`, null, { params });
  }

  /**
   * Generate a new asset from a free-text prompt.
   * kind = 'SceneImage' | 'CharacterImage'. Returns the newly registered asset row.
   */
  generateAsset(body: { kind: 'SceneImage' | 'CharacterImage'; prompt: string; artStyle?: string; niche?: number }) {
    return this.http.post<{ success: boolean; relativePath?: string; assetKind?: LabAssetKind; message?: string }>(
      `${this.base}/assets/generate`, body);
  }

  refreshAssets(opts: Parameters<LabService['listAssets']>[0] = {}) {
    this.loading.set(true);
    this.error.set(null);
    this.listAssets(opts).subscribe({
      next: resp => {
        this.assets.set(resp.items);
        this.totalAssets.set(resp.total);
        this.countsByKind.set(resp.countsByKind);
        this.loading.set(false);
      },
      error: err => { this.error.set(err.message ?? 'Failed to load assets'); this.loading.set(false); }
    });
  }

  refreshStats() {
    this.getStats().subscribe({
      next: s => this.stats.set(s),
      error: err => console.warn('lab stats failed', err)
    });
  }

  // ── Video Edit Lab ──────────────────────────────────────────────────────────

  getScenes(jobId: string, language: string): Observable<SceneListResponse> {
    return this.http.get<SceneListResponse>(
      `${this.base}/editor/jobs/${jobId}/variants/${language}/scenes`);
  }

  updateScene(jobId: string, language: string, sceneNumber: number, req: UpdateSceneRequest) {
    return this.http.put(
      `${this.base}/editor/jobs/${jobId}/variants/${language}/scenes/${sceneNumber}`, req);
  }

  regenerateSceneImage(jobId: string, language: string, sceneNumber: number,
                       req: RegenerateSceneImageRequest) {
    return this.http.post(
      `${this.base}/editor/jobs/${jobId}/variants/${language}/scenes/${sceneNumber}/regenerate-image`, req);
  }

  getHistory(jobId: string, language: string) {
    return this.http.get<any[]>(
      `${this.base}/editor/jobs/${jobId}/variants/${language}/history`);
  }
}
