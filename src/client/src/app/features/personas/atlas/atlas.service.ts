// BNOS Phase J-4 — Atlas (Analyst persona) service.
//
// Reads three orchestrator surfaces and exposes them as signals so the
// Atlas cards can render without each component owning its own polling:
//
//   GET /api/cognitive/savings?topN=20
//   GET /api/orchestrator/conduct-and-trace/diagnostics/full
//   GET /api/orchestrator/conduct-and-trace/diagnostics/reasons
//
// All three are read-only; nothing on this surface writes below the
// conductor. §I-2 + §I-3 honoured.

import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, forkJoin, of } from 'rxjs';
import { catchError, map, tap } from 'rxjs/operators';
import { environment } from '../../../../environments/environment';

// ─── Wire shapes (matched to backend, not exhaustive) ────────────────

export interface SavingsByIntent {
  readonly intent: string;
  readonly entries: number;
  readonly totalHits: number;
  readonly totalSavingsMs: number;
}

export interface SavingsTopReused {
  readonly fingerprint: string;
  readonly hitCount: number;
  readonly estimatedSavingsMs: number;
  readonly lastHitUtc: string;
}

export interface RenderSavingsSummary {
  readonly totalEntries: number;
  readonly totalHits: number;
  readonly estimatedTotalSavingsMs: number;
  readonly estimatedTotalSavingsHumanReadable: string;
  readonly topReused: readonly SavingsTopReused[];
  readonly byIntent: readonly SavingsByIntent[];
  readonly computedAtUtc: string;
}

export interface ReasonCount { readonly reason: string; readonly count: number; readonly share: number; }

export interface ReasonsScope {
  readonly totalFailures: number;
  readonly distinctReasons: number;
  readonly topReasons: readonly ReasonCount[];
}

export interface ReasonsDiagnostics {
  readonly allTime: ReasonsScope;
  readonly window:  ReasonsScope;
}

export interface ConductSnapshot {
  readonly executions:   number;
  readonly ok:           number;
  readonly failed:       number;
  readonly tracesWritten:number;
  readonly topFailureReasons?: readonly ReasonCount[];
}
export interface ConductWindow {
  readonly attempts: number;
  readonly failed:   number;
  readonly failureRate: number;
  readonly topFailureReasons?: readonly ReasonCount[];
}
export interface ConductFullDiagnostics {
  readonly allTime: ConductSnapshot;
  readonly window:  ConductWindow;
}

interface ApiResponse<T> { readonly success: boolean; readonly data: T; }

@Injectable({ providedIn: 'root' })
export class AtlasService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiUrl ?? '';

  private readonly _savings = signal<RenderSavingsSummary | null>(null);
  private readonly _reasons = signal<ReasonsDiagnostics | null>(null);
  private readonly _conduct = signal<ConductFullDiagnostics | null>(null);
  private readonly _lastErr = signal<string | null>(null);
  private readonly _lastSync = signal<string | null>(null);

  readonly savings = this._savings.asReadonly();
  readonly reasons = this._reasons.asReadonly();
  readonly conduct = this._conduct.asReadonly();
  readonly lastErr = this._lastErr.asReadonly();
  readonly lastSync = this._lastSync.asReadonly();

  /** Hit-rate over executions — clamped to [0, 1]. */
  readonly hitRate = computed(() => {
    const s = this._savings();
    if (!s || s.totalEntries <= 0) return 0;
    return Math.max(0, Math.min(1, s.totalHits / Math.max(s.totalEntries, 1)));
  });

  hydrate(): Observable<unknown> {
    const savings$ = this.http
      .get<RenderSavingsSummary>(`${this.base}/api/cognitive/savings?topN=20`)
      .pipe(
        tap(r => this._savings.set(r)),
        catchError(err => this.swallow('savings', err)),
      );
    const reasons$ = this.http
      .get<ApiResponse<ReasonsDiagnostics>>(`${this.base}/api/orchestrator/conduct-and-trace/diagnostics/reasons`)
      .pipe(
        map(r => r?.data ?? null),
        tap(r => this._reasons.set(r)),
        catchError(err => this.swallow('reasons', err)),
      );
    const conduct$ = this.http
      .get<ApiResponse<ConductFullDiagnostics>>(`${this.base}/api/orchestrator/conduct-and-trace/diagnostics/full`)
      .pipe(
        map(r => r?.data ?? null),
        tap(r => this._conduct.set(r)),
        catchError(err => this.swallow('conduct', err)),
      );
    return forkJoin([savings$, reasons$, conduct$]).pipe(
      tap(() => this._lastSync.set(new Date().toISOString())),
    );
  }

  private swallow(label: string, err: unknown): Observable<null> {
    const msg = (err as { message?: string })?.message ?? String(err);
    this._lastErr.set(`${label}: ${msg}`);
    return of(null);
  }
}
