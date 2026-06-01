// BNOS Phase J-1 — Brain hub realtime client.
//
// Single shared SignalR consumer for /hubs/brain. Mirrors the established
// jobs-realtime.service.ts pattern (graceful degrade via dynamic import so
// the bundle never breaks if @microsoft/signalr is not installed yet, or if
// the orchestrator hub is offline during local dev).
//
// Emits a unified ConductorEvent stream consumed by:
//   • ConductorTicker (top-of-screen chrome)
//   • Mission Control's live cards
//   • Conductor surface's full event tape
//   • Inbox's just-fired short-circuit feed
//
// All consumers read the SAME signal — there is exactly ONE hub connection
// per session per ADR-0012 chokepoint discipline.

import { Injectable, signal } from '@angular/core';

export type ConductorEventKind =
  | 'stage.start'
  | 'stage.end'
  | 'multiverse.frontier'
  | 'multiverse.collapse'
  | 'render.short-circuit'
  | 'cache.prewarm'
  | 'audit.row';

export interface ConductorEvent {
  readonly kind: ConductorEventKind;
  readonly jobId?: string;
  readonly stage?: string;
  readonly correlationId?: string;
  readonly headers?: Readonly<Record<string, string>>;
  readonly payload?: unknown;
  readonly atIso: string;
}

const TICKER_BUFFER = 64; // last N events kept in memory for the ticker

@Injectable({ providedIn: 'root' })
export class BrainHubService {
  /** Connection liveness — `false` when the hub package or endpoint is absent. */
  readonly connected = signal<boolean>(false);

  /** Most recent N conductor events (newest first). */
  readonly recent = signal<readonly ConductorEvent[]>([]);

  /** Latest event regardless of kind — useful for one-shot reactive bindings. */
  readonly last = signal<ConductorEvent | null>(null);

  private connection: any = null;

  async connect(hubUrl = '/hubs/brain'): Promise<void> {
    if (this.connected()) return;
    try {
      // @ts-ignore optional dependency — graceful degrade
      const signalR = await import('@microsoft/signalr').catch(() => null);
      if (!signalR) {
        // eslint-disable-next-line no-console
        console.warn('[BNOS J-1] @microsoft/signalr unavailable; brain ticker disabled.');
        return;
      }
      this.connection = new (signalR as any).HubConnectionBuilder()
        .withUrl(hubUrl)
        .withAutomaticReconnect()
        .build();
      // Single multiplexed event channel. Server publishes ConductorEvent rows
      // verbatim; we narrow client-side to keep the contract surface tiny.
      this.connection.on('ConductorEvent', (e: ConductorEvent) => this.push(e));
      await this.connection.start();
      this.connected.set(true);
    } catch (err) {
      // eslint-disable-next-line no-console
      console.error('[BNOS J-1] brain hub connect failed', err);
      this.connected.set(false);
    }
  }

  async disconnect(): Promise<void> {
    if (!this.connection) return;
    try { await this.connection.stop(); } catch { /* ignore */ }
    this.connected.set(false);
  }

  /**
   * Inject a synthetic event — used by the persona shell during local-dev
   * when no orchestrator is reachable, and by unit tests. NEVER writes to
   * the server; purely a client-side ticker hint.
   */
  inject(e: ConductorEvent): void {
    this.push(e);
  }

  private push(e: ConductorEvent): void {
    const buf = [e, ...this.recent()].slice(0, TICKER_BUFFER);
    this.recent.set(buf);
    this.last.set(e);
  }
}
