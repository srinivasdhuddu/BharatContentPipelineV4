/**
 * OBS.8 — Frontend RUM (Real User Monitoring).
 *
 * Captures:
 *   • Page-load timings via the Performance API on every Angular `NavigationEnd`
 *   • API-call timings via the HTTP interceptor (paired class)
 *
 * Events are batched and POSTed to `/api/telemetry/rum` every 10 s (or on
 * `pagehide`).  A correlation-id pulled from the `x-correlation-id` response
 * header (WIRE.6) ties browser events to backend traces.
 */
import { Injectable, inject, NgZone } from '@angular/core';
import { Router, NavigationEnd } from '@angular/router';
import { filter } from 'rxjs/operators';

export interface RumEvent {
  kind: 'page_load' | 'api_call' | 'error';
  name: string;
  durationMs: number;
  status?: number;
  correlationId?: string;
  userAgent?: string;
  clientTimestamp: number;
}

@Injectable({ providedIn: 'root' })
export class RumService {
  private readonly router = inject(Router);
  private readonly zone = inject(NgZone);
  private buffer: RumEvent[] = [];
  private flushTimer: ReturnType<typeof setInterval> | null = null;
  private readonly endpoint = '/api/telemetry/rum';

  /** Bootstrap from `app.config.ts` after the router is constructed. */
  init(): void {
    // Page-load timings — capture once per NavigationEnd.
    this.router.events
      .pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd))
      .subscribe((e) => {
        const nav = performance.getEntriesByType('navigation')[0] as
          | PerformanceNavigationTiming
          | undefined;
        const duration = nav ? nav.loadEventEnd - nav.startTime : 0;
        if (duration > 0) {
          this.record({
            kind: 'page_load',
            name: e.urlAfterRedirects,
            durationMs: Math.round(duration),
            clientTimestamp: Date.now(),
            userAgent: navigator.userAgent,
          });
        }
      });

    // Periodic batch flush — outside Angular zone so it doesn't trigger CD.
    this.zone.runOutsideAngular(() => {
      this.flushTimer = setInterval(() => this.flush(), 10_000);
    });
    addEventListener('pagehide', () => this.flush(true));
  }

  record(event: RumEvent): void {
    this.buffer.push(event);
    if (this.buffer.length >= 50) this.flush();
  }

  private flush(useBeacon = false): void {
    if (this.buffer.length === 0) return;
    const batch = this.buffer;
    this.buffer = [];
    const body = JSON.stringify(batch);
    try {
      if (useBeacon && 'sendBeacon' in navigator) {
        navigator.sendBeacon(this.endpoint, new Blob([body], { type: 'application/json' }));
      } else {
        fetch(this.endpoint, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body,
          keepalive: true,
        }).catch(() => {
          // Re-buffer on failure, but cap to prevent unbounded growth.
          if (this.buffer.length < 200) this.buffer.unshift(...batch);
        });
      }
    } catch {
      /* swallow — RUM must never break the app */
    }
  }
}
