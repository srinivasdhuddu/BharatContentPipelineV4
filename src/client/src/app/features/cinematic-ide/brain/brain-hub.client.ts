import { Injectable, signal, computed, NgZone, inject, DestroyRef } from '@angular/core';

import { BrainEvent, BRAIN_EVENT_KINDS, BrainEventKind } from './brain-event.types';

/** Mirrors `@microsoft/signalr.HubConnectionState` — duplicated here so this
 *  module has zero static dependency on the signalr package. */
export type ConnectionState = 'Disconnected' | 'Connecting' | 'Connected' | 'Reconnecting';

/** Maximum events held in the in-memory ring buffer for the Whisper rail. */
const MAX_EVENTS = 200;

/**
 * BNOS Commit 9c — Cinematic IDE SignalR client for the NarrativeService
 * BrainHub.
 *
 * Service contract:
 *   - `events()` — Signal<BrainEvent[]>, newest-first ring buffer of ≤200.
 *   - `connectionState()` — Signal<HubConnectionState>; UI uses this to
 *     decide whether to show live data or fall back to the deterministic
 *     `STUB_LENS_SNAPSHOT` (§I-2 determinism).
 *   - `connect(jobId)` — connect (or reconnect) and join a job's group.
 *   - `disconnect()` — explicit teardown.
 *
 * Test hook (Playwright):
 *   The service registers `window.__bcpBrainHub` exposing `pushTestEvent` and
 *   `setConnected`, so e2e specs can simulate brain events without standing
 *   up a real SignalR server. Production code paths are unaffected.
 */
@Injectable({ providedIn: 'root' })
export class BrainHubClient {
  private readonly zone = inject(NgZone);
  private readonly destroyRef = inject(DestroyRef);
  // Loosely-typed: avoids a static import of @microsoft/signalr (loaded lazily).
  private connection: any = null;
  private currentJobId: string | null = null;

  private readonly _events = signal<readonly BrainEvent[]>([]);
  private readonly _state = signal<ConnectionState>('Disconnected');

  /** Newest-first list of received brain events (≤200). */
  readonly events = this._events.asReadonly();

  /** Live SignalR connection state. */
  readonly connectionState = this._state.asReadonly();

  /** True only when the hub is fully connected. */
  readonly isConnected = computed(() => this._state() === 'Connected');

  constructor() {
    this.installTestHook();
    this.destroyRef.onDestroy(() => void this.disconnect());
  }

  /** Connect to `/hubs/brain` and join the given job's group. Idempotent. */
  async connect(jobId: string): Promise<void> {
    if (!jobId) throw new Error('BrainHubClient.connect requires a jobId.');
    if (this.connection && this.currentJobId === jobId && this._state() === 'Connected') {
      return;
    }
    await this.disconnect();

    let signalr: any;
    try {
      // Dynamic import so a missing/incompatible signalr package never breaks
      // the shell bundle (§I-2 fallback path stays deterministic).
      signalr = await import('@microsoft/signalr');
    } catch {
      this._state.set('Disconnected');
      return;
    }

    const conn = new signalr.HubConnectionBuilder()
      .withUrl('/hubs/brain')
      .withAutomaticReconnect()
      .configureLogging(signalr.LogLevel.Warning)
      .build();

    conn.on('BrainEvent', (evt: BrainEvent) => this.zone.run(() => this.appendEvent(evt)));
    conn.onreconnecting(() => this._state.set('Reconnecting'));
    conn.onreconnected(() => {
      this._state.set('Connected');
      void conn.invoke('JoinJob', jobId);
    });
    conn.onclose(() => this._state.set('Disconnected'));

    try {
      await conn.start();
      await conn.invoke('JoinJob', jobId);
      this.connection = conn;
      this.currentJobId = jobId;
      this._state.set('Connected');
    } catch {
      // Backend offline — fall back to deterministic stub (§I-2). Not an error.
      this._state.set('Disconnected');
    }
  }

  /** Tear down the connection. Safe to call repeatedly. */
  async disconnect(): Promise<void> {
    const conn = this.connection;
    this.connection = null;
    this.currentJobId = null;
    if (conn) {
      try { await conn.stop(); } catch { /* swallow — best-effort */ }
    }
    this._state.set('Disconnected');
  }

  /** Append an event to the ring buffer (newest-first). Drops unknown kinds. */
  private appendEvent(evt: BrainEvent): void {
    if (!evt || !this.isValidKind(evt.kind)) return;
    const next = [evt, ...this._events()].slice(0, MAX_EVENTS);
    this._events.set(next);
  }

  private isValidKind(kind: string): kind is BrainEventKind {
    return (BRAIN_EVENT_KINDS as readonly string[]).includes(kind);
  }

  /** Install Playwright test hook on window — no-op outside browser. */
  private installTestHook(): void {
    if (typeof window === 'undefined') return;
    (window as any).__bcpBrainHub = {
      pushTestEvent: (evt: BrainEvent) => this.zone.run(() => this.appendEvent(evt)),
      setConnected: (connected: boolean) => this.zone.run(() =>
        this._state.set(connected ? 'Connected' : 'Disconnected')),
      clear: () => this.zone.run(() => this._events.set([])),
    };
  }
}
