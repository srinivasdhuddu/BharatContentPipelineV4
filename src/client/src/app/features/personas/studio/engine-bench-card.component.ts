// BNOS Phase J-3 — Engine Bench card.
//
// Surfaces the live engine roster from GET /api/cognitive/engines: which
// renderers are healthy, sync vs async, supported modes, queue pressure.
// The card is read-only — clicking "Why?" opens the Decision Explainer
// with the routing-summary composition path so any creator can audit
// where their render will actually land.

import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { StudioService } from './studio.service';
import { DecisionExplainerService } from '../../../shared/components/decision-explainer/decision-explainer.service';

@Component({
  standalone: true,
  selector: 'bnos-engine-bench-card',
  imports: [DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rounded-2xl border border-white/10 bg-slate-900/60 p-5 space-y-4">
      <header class="flex items-center gap-2">
        <h3 class="text-sm font-semibold text-white">Engine Bench</h3>
        <span class="ml-auto text-[11px] text-slate-400">
          {{ healthy() }}/{{ total() }} healthy
        </span>
        <button type="button" (click)="explain()"
          class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
          Why?
        </button>
      </header>

      @if (!engines().length) {
        <p class="text-[11px] text-slate-500 italic">No engine roster yet — orchestrator may still be warming up.</p>
      } @else {
        <ul class="space-y-2">
          @for (e of engines(); track e.engineId) {
            <li class="rounded-lg border border-white/5 bg-white/[0.02] p-3 flex flex-wrap items-baseline gap-2">
              <span class="text-sm font-mono text-white">{{ e.engineId }}</span>
              <span class="text-[10px] uppercase tracking-wider px-1.5 py-0.5 rounded-full"
                [class.bg-emerald-500\\/15]="e.isHealthy" [class.text-emerald-300]="e.isHealthy"
                [class.bg-rose-500\\/15]="!e.isHealthy"  [class.text-rose-300]="!e.isHealthy">
                {{ e.isHealthy ? 'healthy' : 'unhealthy' }}
              </span>
              <span class="text-[10px] uppercase tracking-wider text-slate-400">
                {{ e.isAsyncWorker ? 'async worker' : 'sync' }}
              </span>
              <span class="ml-auto text-[11px] text-slate-300 tabular-nums">
                {{ e.runningJobCount | number }} / {{ e.maxConcurrentJobs | number }} slots
              </span>
              <span class="basis-full text-[11px] text-slate-400 truncate">
                modes: {{ e.supportedModes.join(' · ') }}
              </span>
            </li>
          }
        </ul>
      }
    </article>
  `,
})
export class EngineBenchCardComponent {
  private readonly studio = inject(StudioService);
  private readonly explainer = inject(DecisionExplainerService);

  protected readonly engines = this.studio.engines;
  protected readonly healthy = computed(() => this.engines().filter(e => e.isHealthy).length);
  protected readonly total   = computed(() => this.engines().length);

  protected explain(): void {
    this.explainer.open({
      title: 'Engine Bench',
      summary: 'The live render-engine roster as it appears to the cognitive plan router. Every Studio render proposal is constrained by this bench — unhealthy or saturated engines are excluded and their scenes routed elsewhere.',
      compositionPath: [
        { label: 'GET /api/cognitive/engines',          file: 'src/OrchestratorService/Controllers/CognitivePlanController.cs', note: 'Returns DefaultCapabilities() projected through EngineCapabilityDto.' },
        { label: 'CognitivePlanController.Plan',        file: 'src/OrchestratorService/Controllers/CognitivePlanController.cs', note: 'Each plan call accepts an optional Capabilities[] override; otherwise the orchestrator uses the server-side bench.' },
        { label: 'JobCognitivePlan.Routing',            file: 'src/SharedLibrary/Intelligence/VideoLab/JobCognitivePlan.cs',    note: 'Builds the per-engine batches you saw in MissionControl.' },
      ],
      inputs: [
        { label: 'Engine count', value: this.total() },
        { label: 'Healthy count', value: this.healthy() },
      ],
      reasoningChips: [
        'ffmpeg-cinematic owns Parallax2_5D / WorldSim / CharacterAnimated (sync, 16 slots).',
        'shotstack owns Slideshow (sync, 32 slots).',
        'blender-worker owns BlenderParametric / BlenderAutoDirected (async, 4 slots) — the per-critic separate-worker rule from §H.',
      ],
      links: [
        { label: 'CognitivePlanController.cs',        href: 'src/OrchestratorService/Controllers/CognitivePlanController.cs',         kind: 'source' },
        { label: 'JobCognitivePlan.cs',               href: 'src/SharedLibrary/Intelligence/VideoLab/JobCognitivePlan.cs',            kind: 'source' },
        { label: 'ADR-0007 separate-worker policy',   href: 'docs/ADR/ADR-0007-blender-async-worker.md',                              kind: 'adr' },
      ],
    });
  }
}
