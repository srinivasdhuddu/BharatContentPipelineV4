// BNOS Phase J-2 — Mission Control service.
//
// Operator-facing data layer for /mission. Single owner of:
//   • GET /api/cognitive/savings                        (4.6 RenderSavingsTelemetry)
//   • GET /api/orchestrator/conduct-and-trace/diagnostics/full
//                                                       (T13→T24 conduct arc)
//
// Design notes:
//   • Signal-backed (last response cached, error captured separately).
//   • Auto-refresh every 30s via a single shared rxjs interval.
//   • Failures DO NOT clear cached data — operators see "stale at HH:MM:SS"
//     instead of an empty card while the service catches up. (§I-2 alignment:
//     mission is read-only; never writes anything below the conductor.)

import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Subject, Subscription, interval, of } from 'rxjs';
import { catchError, startWith, switchMap, takeUntil } from 'rxjs/operators';
import { environment } from '../../../../environments/environment';

export interface TopReusedFingerprint {
  readonly fingerprint: string;
  readonly hitCount: number;
  readonly estimatedSavingsMs: number;
  readonly lastHitUtc: string;
}

export interface IntentSavingsBreakdown {
  readonly intent: string;
  readonly entries: number;
  readonly totalHits: number;
  readonly totalSavingsMs: number;
}

export interface RenderSavingsSummary {
  readonly totalEntries: number;
  readonly totalHits: number;
  readonly estimatedTotalSavingsMs: number;
  readonly estimatedTotalSavingsHumanReadable: string;
  readonly topReused: readonly TopReusedFingerprint[];
  readonly byIntent: readonly IntentSavingsBreakdown[];
  readonly computedAtUtc: string;
}

export interface ConductTelemetrySnapshot {
  readonly executions: number;
  readonly succeeded: number;
  readonly failed: number;
  readonly compensated: number;
  readonly tracesWritten: number;
  readonly topFailureReasons: readonly { reason: string; count: number; share: number }[];
}

export interface ConductWindowSnapshot {
  readonly windowSize: number;
  readonly attempts: number;
  readonly failed: number;
  readonly failureRate: number;
  readonly topFailureReasons: readonly { reason: string; count: number; share: number }[];
}

export interface ConductFullDiagnostics {
  readonly allTime: ConductTelemetrySnapshot;
  readonly window: ConductWindowSnapshot;
}

interface ApiResponse<T> {
  readonly success: boolean;
  readonly data?: T;
  readonly message?: string;
}

const REFRESH_MS = 30_000;

@Injectable({ providedIn: 'root' })
export class MissionService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;
  private readonly stop$ = new Subject<void>();
  private timerSub?: Subscription;

  readonly savings  = signal<RenderSavingsSummary | null>(null);
  readonly conduct  = signal<ConductFullDiagnostics | null>(null);
  readonly lastErr  = signal<string | null>(null);
  readonly lastSync = signal<string | null>(null);

  readonly hasAnyData = computed(() => this.savings() !== null || this.conduct() !== null);

  /** Begin polling. Idempotent — repeated calls are no-ops while running. */
  start(): void {
    if (this.timerSub) return;
    this.timerSub = interval(REFRESH_MS).pipe(
      startWith(0),
      takeUntil(this.stop$),
      switchMap(() => this.refreshOnce()),
    ).subscribe();
  }

  stop(): void {
    this.stop$.next();
    this.timerSub?.unsubscribe();
    this.timerSub = undefined;
  }

  /** Force a single refresh now (e.g. user clicks the reload affordance). */
  refreshOnce() {
    return this.fetchAll();
  }

  private fetchAll() {
    const savings$ = this.http
      .get<RenderSavingsSummary>(`${this.apiUrl}/api/cognitive/savings?topN=10`)
      .pipe(catchError(err => { this.captureErr('savings', err); return of(null); }));

    const conduct$ = this.http
      .get<ApiResponse<ConductFullDiagnostics>>(`${this.apiUrl}/api/orchestrator/conduct-and-trace/diagnostics/full`)
      .pipe(catchError(err => { this.captureErr('conduct', err); return of(null); }));

    return savings$.pipe(
      switchMap(savings => {
        if (savings) this.savings.set(savings);
        return conduct$;
      }),
      switchMap(conduct => {
        if (conduct?.success && conduct.data) this.conduct.set(conduct.data);
        this.lastSync.set(new Date().toISOString());
        return of(true);
      }),
    );
  }

  private captureErr(scope: string, err: unknown): void {
    const msg = err instanceof Error ? err.message : String(err);
    this.lastErr.set(`${scope}: ${msg}`);
  }
}
