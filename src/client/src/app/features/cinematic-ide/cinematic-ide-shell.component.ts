import { Component, signal, computed, inject, effect } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';

import { ModePickerComponent } from '../cinematic/mode-picker.component';
import { StylePickerComponent } from '../cinematic/style-picker.component';
import { AssetGraphComponent } from '../cinematic/asset-graph.component';
import { TimelineComponent } from '../cinematic/timeline.component';
import { WorldStateDiffComponent } from '../cinematic/worldstate-diff.component';
import { DirectorPanelComponent } from '../cinematic/director-panel.component';
import { WebGpuPreviewComponent } from '../cinematic/webgpu-preview.component';

import { IntentBadgePlaceholderComponent } from './reservations/intent-badge.placeholder.component';
import { AudienceLensComponent, AudienceTracePoint } from './lenses/audience-lens.component';
import { ThreadLensComponent, MemoryThreadView } from './lenses/thread-lens.component';
import { BnosLensesPanelComponent } from './lenses/bnos-lenses-panel.component';
import { STUB_LENS_SNAPSHOT } from './lenses/stub-snapshot';
import { BnosLensesSnapshot } from './lenses/lens.types';
import { BrainHubClient } from './brain/brain-hub.client';
import { BrainEvent } from './brain/brain-event.types';/**
 * BNOS Commit 9a — Cinematic IDE Shell.
 *
 * Top-level layout for the `/cinematic/:jobId` route. Composes the 7
 * previously-unrouted `bcp-*` cinematic components into a single IDE
 * experience and reserves three slots for post-critic-review innovation
 * layers (Commits 13 / 14 / 15).
 *
 * Layout (3-column):
 *   - Spine header (top bar): job id + IntentBadge placeholder (C13)
 *   - Whisper rail (left, narrow): live brain events — populated by Commit 9c
 *   - Lens grid (centre + right): 9 lens slots
 *       * 7 active: ModePicker, StylePicker, AssetGraph, Timeline, WorldStateDiff, DirectorPanel, WebGpuPreview
 *       * 2 reserved: AudienceLens (C14 — landed), ThreadLens (C15 — landed)
 *
 * Commit 9b will decompose `job-detail.component.ts` and add the 9 BNOS Lenses
 * (Mode, Quality, Risk, Bottleneck, Cluster, Prewarm, Budget, Heatmap, Action).
 * Commit 9c will wire the SignalR BrainHub to the Whisper rail.
 *
 * See: docs/BHARAT_NARRATIVE_OS_MASTER.md §G Commit 9 + Commits 13–17.
 * See: docs/CRITIC_RESPONSE_2026-05-02.md §5.
 */
@Component({
  selector: 'bcp-cinematic-ide-shell',
  standalone: true,
  imports: [
    CommonModule,
    ModePickerComponent,
    StylePickerComponent,
    AssetGraphComponent,
    TimelineComponent,
    WorldStateDiffComponent,
    DirectorPanelComponent,
    WebGpuPreviewComponent,
    IntentBadgePlaceholderComponent,
    AudienceLensComponent,
    ThreadLensComponent,
    BnosLensesPanelComponent,
  ],
  template: `
    <section class="cinematic-ide" data-bnos-component="cinematic-ide-shell">
      <!-- SPINE HEADER -->
      <header class="spine" data-bnos-region="spine">
        <div class="spine-left">
          <h1 class="spine-title">Cinematic IDE</h1>
          <span class="spine-job">job · {{ jobId() }}</span>
        </div>
        <div class="spine-right">
          <bcp-intent-badge-placeholder data-bnos-slot="intent-badge"></bcp-intent-badge-placeholder>
          <span class="spine-build">BNOS · C9a</span>
        </div>
      </header>

      <div class="ide-body">
        <!-- WHISPER RAIL — live SignalR brain stream (Commit 9c). -->
        <aside class="whisper-rail" data-bnos-region="whisper-rail" aria-label="Whisper rail">
          <h2>Whisper</h2>
          <p class="rail-hint" data-bnos-conn-state>{{ connectionLabel() }}</p>
          <ul class="whisper-stream" data-bnos-stream="whisper">
            <li *ngIf="whispers().length === 0" class="whisper-empty">— stream idle —</li>
            <li *ngFor="let w of whispers(); trackBy: trackEvent"
                class="whisper-item"
                [attr.data-bnos-event-kind]="w.kind"
                [attr.data-bnos-event-seq]="w.sequence">
              <span class="whisper-kind">{{ w.kind }}</span>
              <span class="whisper-payload">{{ formatPayload(w) }}</span>
            </li>
          </ul>
        </aside>

        <!-- LENS GRID -->
        <main class="lens-grid" data-bnos-region="lens-grid">
          <!-- Active lens 1: ModePicker -->
          <article class="lens" data-bnos-lens="mode">
            <header><h3>Mode</h3></header>
            <bcp-mode-picker initial="cinematic"></bcp-mode-picker>
          </article>

          <!-- Active lens 2: StylePicker -->
          <article class="lens" data-bnos-lens="style">
            <header><h3>Style</h3></header>
            <bcp-style-picker [choices]="styleChoices()"></bcp-style-picker>
          </article>

          <!-- Active lens 3: WorldStateDiff -->
          <article class="lens" data-bnos-lens="worldstate">
            <header><h3>WorldState Diff</h3></header>
            <bcp-worldstate-diff [a]="worldA()" [b]="worldB()"></bcp-worldstate-diff>
          </article>

          <!-- Active lens 4: DirectorPanel -->
          <article class="lens" data-bnos-lens="director">
            <header><h3>Director</h3></header>
            <bcp-director-panel [suggestions]="directorSuggestions()"></bcp-director-panel>
          </article>

          <!-- Active lens 5: AssetGraph (wide) -->
          <article class="lens lens--wide" data-bnos-lens="asset-graph">
            <header><h3>Asset Graph</h3></header>
            <bcp-asset-graph [nodes]="assetNodes()" [edges]="assetEdges()"></bcp-asset-graph>
          </article>

          <!-- Active lens 6: Timeline (wide) -->
          <article class="lens lens--wide" data-bnos-lens="timeline">
            <header><h3>Timeline</h3></header>
            <bcp-timeline [tracks]="timelineTracks()" [totalMs]="totalMs()"></bcp-timeline>
          </article>

          <!-- Active lens 7: WebGpuPreview (wide) -->
          <article class="lens lens--wide" data-bnos-lens="preview">
            <header><h3>Preview</h3></header>
            <bcp-webgpu-preview></bcp-webgpu-preview>
          </article>

          <!-- BNOS C14 — AudienceLens (live audience trace) -->
          <bcp-audience-lens data-bnos-slot="audience-lens"
                             [trace]="audienceTrace()"></bcp-audience-lens>

          <!-- BNOS C15 — ThreadLens (Setup→Payoff Ledger) -->
          <bcp-thread-lens data-bnos-slot="thread-lens"
                           [threads]="threadLedger()"
                           [totalSeconds]="totalSeconds()"
                           [currentTimeSeconds]="currentTimeSeconds()"></bcp-thread-lens>
        </main>
      </div>

      <!-- BNOS LENS PANEL — 9 cognitive views (Commit 9b) -->
      <bcp-bnos-lenses-panel [snapshot]="lensSnapshot()"></bcp-bnos-lenses-panel>
    </section>
  `,
  styles: [`
    :host{display:block;height:100%}
    .cinematic-ide{display:flex;flex-direction:column;height:100%;background:#fff}
    .spine{
      display:flex;align-items:center;justify-content:space-between;
      padding:.6rem 1rem;border-bottom:1px solid #e5e5e5;background:#111;color:#fff;
    }
    .spine-left{display:flex;align-items:baseline;gap:.75rem}
    .spine-title{margin:0;font:600 16px/1 system-ui}
    .spine-job{font:12px/1 monospace;color:#aaa}
    .spine-right{display:flex;align-items:center;gap:.75rem}
    .spine-build{font:11px/1 monospace;color:#888}

    .ide-body{display:flex;flex:1;min-height:0}

    .whisper-rail{
      width:240px;flex-shrink:0;padding:.75rem;background:#fafafa;
      border-right:1px solid #e5e5e5;overflow-y:auto;
    }
    .whisper-rail h2{margin:0 0 .5rem;font:600 13px/1 system-ui;color:#333}
    .rail-hint{font:11px/1.4 system-ui;color:#888;font-style:italic;margin:.25rem 0 .75rem}
    .whisper-stream{list-style:none;padding:0;margin:0;font:12px/1.4 monospace}
    .whisper-empty{color:#bbb;padding:.4rem 0}
    .whisper-item{padding:.35rem 0;border-bottom:1px solid #f0f0f0;display:flex;flex-direction:column;gap:2px}
    .whisper-kind{font:600 11px/1 monospace;color:#0a5}
    .whisper-payload{font:11px/1.3 monospace;color:#666;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}

    .lens-grid{
      flex:1;padding:.75rem;display:grid;
      grid-template-columns:repeat(auto-fit,minmax(340px,1fr));
      gap:.75rem;overflow-y:auto;align-content:start;
    }
    .lens{
      border:1px solid #e5e5e5;border-radius:6px;padding:.75rem;background:#fff;
      display:flex;flex-direction:column;gap:.5rem;
    }
    .lens header h3{margin:0;font:600 13px/1 system-ui;color:#333}
    .lens--wide{grid-column:span 2}
    @media (max-width: 900px){ .lens--wide{grid-column:span 1} }
  `]
})
export class CinematicIdeShellComponent {
  private readonly brainHub = inject(BrainHubClient);

  /** Job id from the `/cinematic/:jobId` route param. */
  readonly jobId;

  // Inert demo signals — Commit 9b/9c will wire real services.
  readonly styleChoices = signal<any[]>([]);
  readonly worldA = signal<any>({ version: 0 });
  readonly worldB = signal<any>({ version: 0 });
  readonly directorSuggestions = signal<any[]>([]);
  readonly assetNodes = signal<any[]>([]);
  readonly assetEdges = signal<any[]>([]);
  readonly timelineTracks = signal<any[]>([]);
  readonly totalMs = signal(10_000);

  /**
   * BNOS Commit 14 — audience trajectory feeding the AudienceLens.
   * Inert by default; populated by a forthcoming feed (e.g. polling
   * `intel.AudienceTraces` once NarrativeService writes traces post-run).
   * Kept as a plain signal so the BrainEvent kinds roster stays locked.
   */
  readonly audienceTrace = signal<AudienceTracePoint[] | null>(null);

  /**
   * BNOS Commit 15 — Setup→Payoff thread ledger feeding the ThreadLens.
   * Inert by default; populated from the `intel.MemoryThreads` HTTP surface
   * (`MemoryThreadsController`) once the back-end analyzer writes a ledger
   * post-run. Honours §I-3 (UI never derives threads).
   */
  readonly threadLedger      = signal<MemoryThreadView[] | null>(null);
  readonly totalSeconds      = signal(0);
  readonly currentTimeSeconds = signal(0);

  /** Live whisper-rail feed (newest-first), filtered to whisper-able kinds. */
  readonly whispers = computed<readonly BrainEvent[]>(() =>
    this.brainHub.events().filter(e =>
      e.kind === 'whisper' ||
      e.kind === 'mutation-applied' ||
      e.kind === 'scoring-completed' ||
      e.kind === 'action-pending'));

  /** Human-readable connection label for the rail header. */
  readonly connectionLabel = computed(() =>
    this.brainHub.isConnected()
      ? 'Live · BrainHub connected'
      : 'Offline · showing deterministic stub (§I-2)');

  /**
   * BNOS Commit 9c — composite snapshot powering the 9 BNOS Lenses.
   *
   * Strategy: prefer the latest server-pushed `lens-snapshot` event.
   * If none has arrived (offline / before first frame), fall back to the
   * deterministic `STUB_LENS_SNAPSHOT` so tests stay byte-stable (§I-2).
   */
  readonly lensSnapshot = computed<BnosLensesSnapshot>(() => {
    const latest = this.brainHub.events().find(e => e.kind === 'lens-snapshot');
    if (latest && this.isLensSnapshot(latest.payload)) return latest.payload;
    return STUB_LENS_SNAPSHOT;
  });

  constructor(route: ActivatedRoute) {
    const params = toSignal(route.paramMap, { requireSync: true });
    this.jobId = computed(() => params().get('jobId') ?? '—');

    // Connect when the route's jobId is known. Effect re-runs on param changes.
    effect(() => {
      const id = this.jobId();
      if (id && id !== '—') void this.brainHub.connect(id);
    });
  }

  trackEvent = (_: number, e: BrainEvent) => `${e.kind}:${e.sequence}`;

  formatPayload(e: BrainEvent): string {
    if (e.payload == null) return '';
    if (typeof e.payload === 'string') return e.payload;
    try { return JSON.stringify(e.payload); } catch { return ''; }
  }

  /** Structural guard — payload must look like a BnosLensesSnapshot. */
  private isLensSnapshot(p: unknown): p is BnosLensesSnapshot {
    return !!p && typeof p === 'object' && 'mode' in (p as object) && 'action' in (p as object);
  }
}
