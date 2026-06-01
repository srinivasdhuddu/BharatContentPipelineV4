// BNOS Phase J-5 — Inbox feedback service.
//
// Closes the 5.1d adaptive loop on the client side: the operator's
// thumbs-up/down on conductor events accumulates into a per-engine
// preference delta. The delta is held in localStorage under
// bnos.inbox.* until the backend exposes RenderActionOutcomeEntity
// for write-through; until then the visualization is local-truth.
//
// Discipline:
//   * §I-2: never writes below the conductor — votes are local only.
//   * §I-3: client-side reasoning only; no IDE-side gen.
//   * Replay-safe: every vote stamped with eventKey so undo works.

import { Injectable, computed, inject, signal } from '@angular/core';
import { BrainHubService, ConductorEvent } from '../../../core/realtime/brain-hub.service';

export type FeedbackSentiment = 'up' | 'down';

export interface FeedbackVote {
  readonly eventKey: string;          // stable key per inbox row
  readonly sentiment: FeedbackSentiment;
  readonly engineHint?: string;       // engine the conductor chose
  readonly intentHint?: string;       // intent the job carried
  readonly atIso: string;
}

export interface EngineDelta {
  readonly engine: string;
  readonly up: number;
  readonly down: number;
  readonly net: number;               // up - down
  readonly sample: number;            // up + down
  readonly bias: number;              // tanh(net / 4) ∈ (-1, 1)
}

export interface InboxRow {
  readonly key: string;
  readonly event: ConductorEvent;
  readonly engine?: string;
  readonly intent?: string;
  readonly title: string;
  readonly verdict?: string;
  readonly currentVote?: FeedbackSentiment;
}

const STORAGE_KEY = 'bnos.inbox.feedback.v1';
const MAX_VOTES   = 256;

const ENGINE_LIST = ['ffmpeg-cinematic', 'shotstack', 'blender-worker'];

function readStored(): readonly FeedbackVote[] {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return [];
    const parsed = JSON.parse(raw) as FeedbackVote[];
    return Array.isArray(parsed) ? parsed.slice(0, MAX_VOTES) : [];
  } catch {
    return [];
  }
}

function writeStored(votes: readonly FeedbackVote[]): void {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(votes.slice(0, MAX_VOTES)));
  } catch { /* quota — ignore, we degrade gracefully */ }
}

function eventKey(e: ConductorEvent): string {
  return `${e.kind}|${e.jobId ?? ''}|${e.atIso}`;
}

function extractEngine(e: ConductorEvent): string | undefined {
  const p = e.payload as Record<string, unknown> | undefined;
  const direct = (p?.['engine'] ?? p?.['Engine'] ?? p?.['enginePicked']) as string | undefined;
  if (typeof direct === 'string') return direct;
  return e.headers?.['engine'] ?? e.headers?.['Engine'];
}

function extractIntent(e: ConductorEvent): string | undefined {
  const p = e.payload as Record<string, unknown> | undefined;
  const direct = (p?.['intent'] ?? p?.['Intent']) as string | undefined;
  if (typeof direct === 'string') return direct;
  return e.headers?.['intent'] ?? e.headers?.['Intent'];
}

function rowTitle(e: ConductorEvent): string {
  switch (e.kind) {
    case 'stage.start':          return `${e.stage ?? 'stage'} started`;
    case 'stage.end':            return `${e.stage ?? 'stage'} finished`;
    case 'multiverse.frontier':  return 'multiverse frontier expanded';
    case 'multiverse.collapse':  return 'multiverse collapsed';
    case 'render.short-circuit': return 'render short-circuit fired';
    case 'cache.prewarm':        return 'cache prewarm fulfilled';
    case 'audit.row':            return 'audit row written';
  }
}

@Injectable({ providedIn: 'root' })
export class InboxService {
  private readonly hub = inject(BrainHubService);
  private readonly _votes = signal<readonly FeedbackVote[]>(readStored());

  readonly votes = this._votes.asReadonly();

  /** Most-recent inbox rows derived from the brain hub's event buffer. */
  readonly rows = computed<readonly InboxRow[]>(() => {
    const events = this.hub.recent();
    const byKey = new Map(this._votes().map(v => [v.eventKey, v.sentiment]));
    return events.slice(0, 20).map<InboxRow>(e => {
      const k = eventKey(e);
      return {
        key: k,
        event: e,
        engine: extractEngine(e),
        intent: extractIntent(e),
        title: rowTitle(e),
        verdict: typeof (e.payload as Record<string, unknown> | undefined)?.['verdict'] === 'string'
          ? String((e.payload as Record<string, unknown>)['verdict'])
          : undefined,
        currentVote: byKey.get(k),
      };
    });
  });

  /** Per-engine delta computed from local votes. */
  readonly engineDeltas = computed<readonly EngineDelta[]>(() => {
    const counts = new Map<string, { up: number; down: number }>();
    for (const e of ENGINE_LIST) counts.set(e, { up: 0, down: 0 });
    for (const v of this._votes()) {
      const e = v.engineHint;
      if (!e) continue;
      const slot = counts.get(e) ?? { up: 0, down: 0 };
      if (v.sentiment === 'up') slot.up += 1; else slot.down += 1;
      counts.set(e, slot);
    }
    const out: EngineDelta[] = [];
    counts.forEach((v, engine) => {
      const net = v.up - v.down;
      out.push({
        engine,
        up: v.up,
        down: v.down,
        net,
        sample: v.up + v.down,
        bias: Math.tanh(net / 4),
      });
    });
    return out.sort((a, b) => b.bias - a.bias);
  });

  readonly totalSampled = computed(() => this._votes().length);
  readonly tier = computed(() => {
    const n = this.totalSampled();
    if (n < 3)  return { id: 'cold',     label: 'Cold start',         note: 'Need at least 3 votes before the overlay activates.' };
    if (n < 12) return { id: 'shaping',  label: 'Shaping (provisional)', note: 'Overlay is at half-strength while the sample grows.' };
    return { id: 'engaged', label: 'Engaged', note: 'Operator overlay is at full weight on top of the 5.1c tier.' };
  });

  vote(row: InboxRow, sentiment: FeedbackSentiment): void {
    const filtered = this._votes().filter(v => v.eventKey !== row.key);
    const next: FeedbackVote = {
      eventKey:    row.key,
      sentiment,
      engineHint:  row.engine,
      intentHint:  row.intent,
      atIso:       new Date().toISOString(),
    };
    const merged = [next, ...filtered].slice(0, MAX_VOTES);
    this._votes.set(merged);
    writeStored(merged);
  }

  clearVote(row: InboxRow): void {
    const next = this._votes().filter(v => v.eventKey !== row.key);
    this._votes.set(next);
    writeStored(next);
  }

  resetAll(): void {
    this._votes.set([]);
    writeStored([]);
  }

  /** Synthetic conductor events for empty-state demos (local-only). */
  seedDemo(): void {
    const now = Date.now();
    const seeds: ConductorEvent[] = [
      { kind: 'render.short-circuit', jobId: 'demo-001', atIso: new Date(now -      0).toISOString(), payload: { engine: 'shotstack',         intent: 'NewsExplainer',  verdict: 'reuse' } },
      { kind: 'stage.end',            jobId: 'demo-002', stage: 'render',  atIso: new Date(now -  20000).toISOString(), payload: { engine: 'ffmpeg-cinematic', intent: 'Parallax2_5D',  verdict: 'ok'    } },
      { kind: 'multiverse.collapse',  jobId: 'demo-003', atIso: new Date(now -  60000).toISOString(), payload: { engine: 'blender-worker',   intent: 'Premium3D',      verdict: 'pruned' } },
      { kind: 'cache.prewarm',        jobId: 'demo-004', atIso: new Date(now - 120000).toISOString(), payload: { engine: 'shotstack',        intent: 'SlideshowFast',  verdict: 'warm'   } },
    ];
    for (const e of seeds) this.hub.inject(e);
  }
}
