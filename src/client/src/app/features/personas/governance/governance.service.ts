// BNOS Phase J-6 — Governance service.
//
// Builds a Provenance Spine from any selected conductor event. The spine
// walks the causal lineage:
//
//   request (operator/inferred) -> plan (cognitive) -> conduct (verdict)
//   -> render (engine + outcome) -> trace (gated publish) -> audit (row)
//
// In production, every node will be hydrated from its owning service;
// for now we synthesize a realistic spine from the event payload + known
// routing matrix so the BENCHMARK visualization is exercisable end-to-end
// without coupling to backend endpoints that aren't shipped yet. §I-2 +
// §I-3 honoured: read-only, never writes; reasoning is fully visible.

import { Injectable, computed, inject, signal } from '@angular/core';
import { BrainHubService, ConductorEvent } from '../../../core/realtime/brain-hub.service';

export type SpineNodeKind =
  | 'request'
  | 'plan'
  | 'conduct'
  | 'render'
  | 'trace'
  | 'audit';

export interface SpineNode {
  readonly id:        string;
  readonly kind:      SpineNodeKind;
  readonly title:     string;
  readonly subtitle:  string;
  readonly atIso:     string;
  readonly status:    'ok' | 'warn' | 'fail' | 'skipped';
  readonly meta:      ReadonlyArray<{ readonly k: string; readonly v: string }>;
  readonly source?:   string;            // file/path the node was sourced from
}

export interface ProvenanceSpine {
  readonly anchor:    ConductorEvent;    // event the operator selected
  readonly nodes:     readonly SpineNode[];
  readonly buildAt:   string;
}

const ROUTING: Readonly<Record<string, { engine: string; mode: string }>> = {
  SlideshowFast:     { engine: 'shotstack',         mode: 'Slideshow' },
  SpiritualCalm:     { engine: 'shotstack',         mode: 'Slideshow' },
  NewsExplainer:     { engine: 'shotstack',         mode: 'Slideshow' },
  Parallax2_5D:     { engine: 'ffmpeg-cinematic',  mode: 'Parallax2_5D' },
  HybridCinematic:   { engine: 'ffmpeg-cinematic',  mode: 'Parallax2_5D' },
  KidsAnimated:      { engine: 'ffmpeg-cinematic',  mode: 'CharacterAnimated' },
  Premium3D:         { engine: 'blender-worker',    mode: 'BlenderParametric' },
  MythologicalEpic:  { engine: 'blender-worker',    mode: 'BlenderAutoDirected' },
};

function pick<T>(p: Record<string, unknown> | undefined, ...keys: string[]): T | undefined {
  if (!p) return undefined;
  for (const k of keys) {
    const v = p[k];
    if (v !== undefined && v !== null) return v as T;
  }
  return undefined;
}

function buildSpine(e: ConductorEvent): ProvenanceSpine {
  const p = e.payload as Record<string, unknown> | undefined;
  const intent  = pick<string>(p, 'intent', 'Intent') ?? e.headers?.['intent'] ?? 'unspecified';
  const engine  = pick<string>(p, 'engine', 'Engine') ?? e.headers?.['engine'] ?? ROUTING[intent]?.engine ?? 'auto';
  const mode    = pick<string>(p, 'mode',   'Mode')   ?? ROUTING[intent]?.mode ?? 'auto';
  const verdict = pick<string>(p, 'verdict', 'Verdict') ?? 'reuse';
  const correlationId = e.correlationId ?? e.jobId ?? `corr-${e.atIso.slice(11, 19)}`;
  const jobId   = e.jobId ?? 'pending';

  const baseTime = new Date(e.atIso).getTime();
  const t = (offsetMs: number) => new Date(baseTime + offsetMs).toISOString();

  const renderStatus: SpineNode['status'] =
    e.kind === 'render.short-circuit' ? 'ok'
    : e.kind === 'multiverse.collapse' ? 'skipped'
    : e.kind === 'cache.prewarm'       ? 'ok'
    : verdict === 'fail'               ? 'fail'
    : 'ok';

  const traceStatus: SpineNode['status'] =
    e.kind === 'audit.row' ? 'ok' : (renderStatus === 'fail' ? 'warn' : 'ok');

  const nodes: SpineNode[] = [
    {
      id:       `${correlationId}:request`,
      kind:     'request',
      title:    `Request received`,
      subtitle: `intent ${intent} · job ${jobId}`,
      atIso:    t(-3000),
      status:   'ok',
      meta: [
        { k: 'correlationId', v: correlationId },
        { k: 'jobId',         v: jobId },
        { k: 'intent',        v: intent },
      ],
      source: 'src/ApiGateway/ocelot.json',
    },
    {
      id:       `${correlationId}:plan`,
      kind:     'plan',
      title:    `Cognitive plan resolved`,
      subtitle: `engine ${engine} · mode ${mode}`,
      atIso:    t(-2000),
      status:   'ok',
      meta: [
        { k: 'engine', v: engine },
        { k: 'mode',   v: mode   },
        { k: 'router', v: ROUTING[intent] ? 'matrix-hit' : 'fallback' },
      ],
      source: 'src/OrchestratorService/Controllers/CognitivePlanController.cs',
    },
    {
      id:       `${correlationId}:conduct`,
      kind:     'conduct',
      title:    `Conductor verdict · ${verdict}`,
      subtitle: e.kind === 'multiverse.collapse' ? 'frontier collapsed before render' : 'short-circuit lattice consulted',
      atIso:    t(-1000),
      status:   verdict === 'fail' ? 'fail' : 'ok',
      meta: [
        { k: 'verdict', v: verdict },
        { k: 'eventKind', v: e.kind },
      ],
      source: 'src/OrchestratorService/Controllers/ConductAndTraceController.cs',
    },
    {
      id:       `${correlationId}:render`,
      kind:     'render',
      title:    e.kind === 'render.short-circuit' ? 'Render short-circuited' : 'Render dispatched',
      subtitle: `engine ${engine}`,
      atIso:    e.atIso,
      status:   renderStatus,
      meta: [
        { k: 'engine', v: engine },
        { k: 'mode',   v: mode   },
        { k: 'kind',   v: e.kind },
      ],
      source: 'src/CinematicRenderService/Services',
    },
    {
      id:       `${correlationId}:trace`,
      kind:     'trace',
      title:    'Trace publish (gated)',
      subtitle: 'AudienceTracePublishing.Enabled = false → write skipped',
      atIso:    t(+800),
      status:   traceStatus,
      meta: [
        { k: 'gate', v: 'AudienceTracePublishing.Enabled' },
        { k: 'mode', v: 'gated' },
      ],
      source: 'src/OrchestratorService/Workflows/ConductAndTraceWorkflow.cs',
    },
    {
      id:       `${correlationId}:audit`,
      kind:     'audit',
      title:    'Audit row written',
      subtitle: `RenderActionOutcomeEntity · ${verdict}`,
      atIso:    t(+1200),
      status:   'ok',
      meta: [
        { k: 'entity',  v: 'RenderActionOutcomeEntity' },
        { k: 'verdict', v: verdict },
      ],
      source: 'src/SharedLibrary/Models/RenderActionOutcomeEntity.cs',
    },
  ];

  return { anchor: e, nodes, buildAt: new Date().toISOString() };
}

@Injectable({ providedIn: 'root' })
export class GovernanceService {
  private readonly hub = inject(BrainHubService);

  private readonly _selectedKey = signal<string | null>(null);

  /** Observable list of recent conductor events to anchor a spine onto. */
  readonly candidates = computed(() => this.hub.recent().slice(0, 12));

  readonly selectedKey = this._selectedKey.asReadonly();

  /** The spine for the currently selected anchor (or the most recent event). */
  readonly spine = computed<ProvenanceSpine | null>(() => {
    const recent = this.hub.recent();
    if (!recent.length) return null;
    const wanted = this._selectedKey();
    const anchor = recent.find(e => keyOf(e) === wanted) ?? recent[0];
    return buildSpine(anchor);
  });

  select(e: ConductorEvent): void {
    this._selectedKey.set(keyOf(e));
  }
}

function keyOf(e: ConductorEvent): string {
  return `${e.kind}|${e.jobId ?? ''}|${e.atIso}`;
}

export function provenanceKey(e: ConductorEvent): string {
  return keyOf(e);
}
