// BNOS Phase J-2 — Render Slate card (5.5d2g + 5.6 + 5.7 surface).
//
// The actual cross-cluster render order endpoint is parked (Innovation 5.5d2g
// is locked as a SharedLibrary primitive but not yet exposed via REST). This
// card therefore renders the in-flight job list grouped by their lifecycle
// state and explains the composition path so an operator can see WHAT will
// drive the slate ordering once the endpoint lands. A live signal-backed
// "compute manually" affordance is provided that opens the Decision Explainer
// with the full pipeline so an operator can audit the shape of the answer
// today.

import { Component, computed, inject, input } from '@angular/core';
import { DecisionExplainerService } from '../../../shared/components/decision-explainer/decision-explainer.service';

export interface MissionJobSummary {
  readonly jobId: string;
  readonly title?: string;
  readonly state: string;
  readonly intent?: string;
  readonly createdAtIso?: string;
}

@Component({
  selector: 'bnos-render-slate-card',
  standalone: true,
  template: `
    <article class="rounded-2xl border border-cyan-400/20 bg-gradient-to-br from-cyan-500/[0.07] via-white/[0.02] to-indigo-500/[0.05] p-5 space-y-4">
      <header class="flex items-start justify-between gap-3">
        <div>
          <p class="text-[11px] uppercase tracking-wider text-cyan-300 font-semibold">5.5d2g · Cross-Cluster Render Sequencer</p>
          <h3 class="text-lg font-semibold text-white mt-0.5">Today's render slate</h3>
        </div>
        <button type="button" (click)="explain()"
          class="text-[11px] uppercase tracking-wider px-2 py-1 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors shrink-0"
          aria-label="Explain — opens the Decision Explainer drawer">
          Why?
        </button>
      </header>

      <div class="grid grid-cols-3 gap-2">
        @for (b of buckets(); track b.label) {
          <div class="rounded-xl border border-white/5 bg-white/[0.03] p-3 text-center">
            <p class="text-2xl font-semibold text-white tabular-nums">{{ b.count }}</p>
            <p class="text-[10px] uppercase tracking-wider text-slate-400 mt-0.5">{{ b.label }}</p>
          </div>
        }
      </div>

      @if (jobs().length > 0) {
        <ul class="space-y-1.5 max-h-72 overflow-y-auto pr-1">
          @for (j of jobs().slice(0, 8); track j.jobId) {
            <li class="flex items-center gap-3 px-2 py-1.5 rounded-lg hover:bg-white/[0.03]">
              <span class="font-mono text-[10px] text-slate-500 shrink-0">{{ j.jobId.slice(0, 8) }}</span>
              <span class="flex-1 min-w-0 text-xs text-slate-300 truncate">{{ j.title ?? j.intent ?? '(untitled)' }}</span>
              <span class="text-[10px] uppercase tracking-wider px-1.5 py-0.5 rounded shrink-0 border"
                [class.border-amber-400\\/30]="j.state === 'AwaitingApproval'"
                [class.text-amber-300]="j.state === 'AwaitingApproval'"
                [class.border-cyan-400\\/30]="j.state === 'InProgress'"
                [class.text-cyan-300]="j.state === 'InProgress'"
                [class.border-emerald-400\\/30]="j.state === 'Completed'"
                [class.text-emerald-300]="j.state === 'Completed'"
                [class.border-rose-400\\/30]="j.state === 'Failed'"
                [class.text-rose-300]="j.state === 'Failed'"
                [class.border-white\\/10]="['InProgress','AwaitingApproval','Completed','Failed'].indexOf(j.state) === -1"
                [class.text-slate-300]="['InProgress','AwaitingApproval','Completed','Failed'].indexOf(j.state) === -1"
              >{{ j.state }}</span>
            </li>
          }
        </ul>
      } @else {
        <p class="text-xs italic text-slate-500 text-center py-6">
          No jobs in flight. Submit a new job from the top bar to see the sequencer engage.
        </p>
      }

      <p class="text-[10px] text-slate-500 italic pt-1">
        Sequencer endpoint parked — slate currently ordered by creation time. 5.5d2g composition is locked in SharedLibrary.
      </p>
    </article>
  `,
})
export class RenderSlateCardComponent {
  private readonly explainer = inject(DecisionExplainerService);
  readonly jobs = input<readonly MissionJobSummary[]>([]);

  protected readonly buckets = computed(() => {
    const j = this.jobs();
    const inFlight  = j.filter(x => x.state === 'InProgress').length;
    const awaiting  = j.filter(x => x.state === 'AwaitingApproval').length;
    const completed = j.filter(x => x.state === 'Completed').length;
    return [
      { label: 'In flight', count: inFlight },
      { label: 'Awaiting',  count: awaiting },
      { label: 'Done',      count: completed },
    ];
  });

  protected explain(): void {
    this.explainer.open({
      title: 'Render Slate — how the order will be computed',
      summary: 'When 5.5d2g lands as a REST endpoint, the order shown here will be the population-wide cross-cluster render sequence — the single best ordering across all live clusters that maximises prewarm hit-rate while honouring per-cluster budget envelopes.',
      compositionPath: [
        { label: '4.2 Fingerprint',          file: 'src/SharedLibrary/Intelligence/VideoLab/CinematicDnaFingerprint.cs' },
        { label: '5.5 Cluster',              file: 'src/SharedLibrary/Intelligence/VideoLab/JobAffinityClusterer.cs' },
        { label: '5.5d Cluster Budget',      file: 'src/SharedLibrary/Intelligence/VideoLab/ClusterAwareBudgetPlanner.cs' },
        { label: '5.5d2 Within-cluster',     file: 'src/SharedLibrary/Intelligence/VideoLab/RenderOrderOptimiser.cs' },
        { label: '5.5d2g Cross-cluster',     file: 'src/SharedLibrary/Intelligence/VideoLab/CrossClusterRenderSequencer.cs' },
        { label: '5.6 Mode Selector',        file: 'src/SharedLibrary/Intelligence/VideoLab/RenderModeSelector.cs' },
        { label: '5.7 Quality Predictor',    file: 'src/SharedLibrary/Intelligence/VideoLab/QualityScorePredictor.cs' },
      ],
      inputs: [
        { label: 'Population',  value: 'all jobs in PlanReady / RenderQueued state' },
        { label: 'Clusters',    value: 'computed by 5.5 from Cinematic DNA fingerprints' },
        { label: 'Budgets',     value: 'per-cluster envelope from 5.5d (5.4e bottleneck-aware)' },
        { label: 'Endpoint',    value: '/api/cognitive/render-order — PARKED, lands in J-2.b' },
      ],
      reasoningChips: [
        'Within-cluster ordering (5.5d2) maximises prewarm hits by chaining structural cousins.',
        'Cross-cluster ordering (5.5d2g) interleaves clusters so heavy clusters don\'t starve light ones.',
        '5.6 picks the engine per scene; 5.7 predicts quality so a marginal job can be deferred before paying for the GPU.',
      ],
      links: [
        { label: 'CrossClusterRenderSequencer.cs',  href: 'src/SharedLibrary/Intelligence/VideoLab/CrossClusterRenderSequencer.cs', kind: 'source' },
        { label: 'JobAffinityClusterer.cs',         href: 'src/SharedLibrary/Intelligence/VideoLab/JobAffinityClusterer.cs',        kind: 'source' },
        { label: 'RenderModeSelector.cs',           href: 'src/SharedLibrary/Intelligence/VideoLab/RenderModeSelector.cs',          kind: 'source' },
        { label: 'QualityScorePredictor.cs',        href: 'src/SharedLibrary/Intelligence/VideoLab/QualityScorePredictor.cs',       kind: 'source' },
        { label: 'ADR-0012 — Conductor chokepoint', href: 'docs/adr/0012-cinematic-conductor.md',                                   kind: 'adr' },
      ],
    });
  }
}
