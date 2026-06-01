// BNOS Phase J-3 — Studio (Creator persona) service.
//
// World-class innovation BENCHMARK: a creator surface that turns intuition
// into a measurable shape — the Story Compass — while keeping every read
// against real backend surfaces and every write strictly local. §I-3 holds:
// no IDE-side gen below the conductor; drafts live in localStorage only.
//
// Wired GET endpoints (real, exist today):
//   GET /api/cognitive/intents  → IntentDescriptor[]   (8 storytelling lenses)
//   GET /api/cognitive/engines  → EngineDescriptor[]   (sync / async roster + health)
//
// localStorage keys (creator-scoped, opaque to backend):
//   bnos.studio.compass        → StudioCompassReading
//   bnos.studio.drafts         → StudioDraft[]      (capped at 5)

import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, catchError, map, of, tap } from 'rxjs';
import { environment } from '../../../../environments/environment';

// ─── Public surface types ───────────────────────────────────────────────

export interface IntentDescriptor {
  readonly id: string;
  readonly displayName: string;
  readonly description: string;
}

export interface EngineDescriptor {
  readonly engineId: string;
  readonly supportedModes: readonly string[];
  readonly isAsyncWorker: boolean;
  readonly maxConcurrentJobs: number;
  readonly runningJobCount: number;
  readonly isHealthy: boolean;
  readonly preference: number;
}

/**
 * The six storytelling axes of the Story Compass.
 * Each axis is a signed unit vector in [-1, +1]; the magnitude of the
 * resultant is the operator's narrative "intensity". Axes are deliberately
 * orthogonal so the compass can be mathematically projected onto the 8
 * intent lenses (see PROJECTION_MATRIX in story-compass.component).
 */
export type CompassAxis =
  | 'pace'        // calm  ↔ energetic
  | 'tone'        // factual ↔ emotional
  | 'depth'       // simple ↔ complex
  | 'breadth'     // niche ↔ broad
  | 'mode'        // educational ↔ entertaining
  | 'duration'    // short ↔ long
  ;

export interface StudioCompassReading {
  readonly pace:     number; // [-1, +1]
  readonly tone:     number;
  readonly depth:    number;
  readonly breadth:  number;
  readonly mode:     number;
  readonly duration: number;
  readonly intentId: string;        // chosen lens
  readonly recordedAtIso: string;
}

export interface StudioDraft {
  readonly draftId: string;         // local guid
  readonly title: string;
  readonly idea: string;
  readonly intentId: string;
  readonly compass: StudioCompassReading;
  readonly recordedAtIso: string;
}

const KEY_COMPASS = 'bnos.studio.compass';
const KEY_DRAFTS  = 'bnos.studio.drafts';
const DRAFTS_CAP  = 5;

const DEFAULT_COMPASS: StudioCompassReading = {
  pace: 0.2, tone: 0.4, depth: 0.0, breadth: 0.0,
  mode: 0.3, duration: -0.2,
  intentId: 'Parallax2_5D',
  recordedAtIso: new Date().toISOString(),
};

@Injectable({ providedIn: 'root' })
export class StudioService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiUrl ?? '';

  // ─── Live backend caches (readonly to consumers) ────────────────────
  private readonly _intents = signal<readonly IntentDescriptor[]>([]);
  private readonly _engines = signal<readonly EngineDescriptor[]>([]);
  private readonly _lastErr = signal<string | null>(null);
  private readonly _lastSync = signal<string | null>(null);

  readonly intents = this._intents.asReadonly();
  readonly engines = this._engines.asReadonly();
  readonly lastErr = this._lastErr.asReadonly();
  readonly lastSync = this._lastSync.asReadonly();

  // ─── Local-only creator state ──────────────────────────────────────
  private readonly _compass = signal<StudioCompassReading>(this.loadCompass());
  private readonly _drafts  = signal<readonly StudioDraft[]>(this.loadDrafts());

  readonly compass = this._compass.asReadonly();
  readonly drafts  = this._drafts.asReadonly();

  /** The intent the creator currently has dialled in. */
  readonly chosenIntent = computed(() => {
    const id = this._compass().intentId;
    return this._intents().find(i => i.id === id) ?? null;
  });

  /** Healthy-engine count, used by Mission Control as a hint. */
  readonly healthyEngineCount = computed(
    () => this._engines().filter(e => e.isHealthy).length
  );

  // ─── Bootstrap (called once from studio.component) ─────────────────
  hydrate(): Observable<unknown> {
    const intents$ = this.http
      .get<IntentDescriptor[]>(`${this.base}/api/cognitive/intents`)
      .pipe(
        tap(list => this._intents.set(list ?? [])),
        catchError(err => this.recordErr('intents', err)),
      );
    const engines$ = this.http
      .get<EngineDescriptor[]>(`${this.base}/api/cognitive/engines`)
      .pipe(
        tap(list => this._engines.set(list ?? [])),
        catchError(err => this.recordErr('engines', err)),
      );
    // Both endpoints are independent — fire in parallel and stamp last-sync
    // when the second one resolves.
    return new Observable<unknown>(sub => {
      let done = 0;
      const tick = () => {
        if (++done === 2) {
          this._lastSync.set(new Date().toISOString());
          sub.next(undefined);
          sub.complete();
        }
      };
      const a = intents$.subscribe({ next: tick, error: tick });
      const b = engines$.subscribe({ next: tick, error: tick });
      return () => { a.unsubscribe(); b.unsubscribe(); };
    });
  }

  // ─── Compass mutation (local only — §I-3 honoured) ─────────────────
  setAxis(axis: CompassAxis, value: number): void {
    const clamped = Math.max(-1, Math.min(1, value));
    const next: StudioCompassReading = {
      ...this._compass(),
      [axis]: clamped,
      recordedAtIso: new Date().toISOString(),
    };
    this._compass.set(next);
    this.persistCompass(next);
  }

  setIntent(intentId: string): void {
    const next: StudioCompassReading = {
      ...this._compass(),
      intentId,
      recordedAtIso: new Date().toISOString(),
    };
    this._compass.set(next);
    this.persistCompass(next);
  }

  // ─── Draft vault (local only) ──────────────────────────────────────
  saveDraft(title: string, idea: string): StudioDraft {
    const reading = this._compass();
    const draft: StudioDraft = {
      draftId: this.localGuid(),
      title:   title.trim().slice(0, 120) || 'Untitled draft',
      idea:    idea.trim().slice(0, 2000),
      intentId: reading.intentId,
      compass: reading,
      recordedAtIso: new Date().toISOString(),
    };
    const next = [draft, ...this._drafts()].slice(0, DRAFTS_CAP);
    this._drafts.set(next);
    this.persistDrafts(next);
    return draft;
  }

  removeDraft(draftId: string): void {
    const next = this._drafts().filter(d => d.draftId !== draftId);
    this._drafts.set(next);
    this.persistDrafts(next);
  }

  loadDraftIntoCompass(draftId: string): void {
    const found = this._drafts().find(d => d.draftId === draftId);
    if (!found) return;
    this._compass.set(found.compass);
    this.persistCompass(found.compass);
  }

  // ─── Internals ─────────────────────────────────────────────────────
  private recordErr(label: string, err: unknown): Observable<null> {
    const msg = (err as { message?: string })?.message ?? String(err);
    this._lastErr.set(`${label}: ${msg}`);
    return of(null);
  }

  private persistCompass(r: StudioCompassReading): void {
    try { localStorage.setItem(KEY_COMPASS, JSON.stringify(r)); } catch { /* sandboxed */ }
  }

  private persistDrafts(d: readonly StudioDraft[]): void {
    try { localStorage.setItem(KEY_DRAFTS, JSON.stringify(d)); } catch { /* sandboxed */ }
  }

  private loadCompass(): StudioCompassReading {
    try {
      const raw = localStorage.getItem(KEY_COMPASS);
      if (!raw) return DEFAULT_COMPASS;
      const parsed = JSON.parse(raw) as Partial<StudioCompassReading>;
      return { ...DEFAULT_COMPASS, ...parsed };
    } catch { return DEFAULT_COMPASS; }
  }

  private loadDrafts(): readonly StudioDraft[] {
    try {
      const raw = localStorage.getItem(KEY_DRAFTS);
      if (!raw) return [];
      const parsed = JSON.parse(raw);
      return Array.isArray(parsed) ? (parsed as StudioDraft[]).slice(0, DRAFTS_CAP) : [];
    } catch { return []; }
  }

  private localGuid(): string {
    // RFC4122 v4-ish; sufficient for a local cache key
    const r = () => Math.floor((1 + Math.random()) * 0x10000).toString(16).slice(1);
    return `${r()}${r()}-${r()}-${r()}-${r()}-${r()}${r()}${r()}`;
  }
}
