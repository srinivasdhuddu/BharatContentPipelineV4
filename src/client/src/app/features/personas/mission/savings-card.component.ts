// BNOS Phase J-2 — Render Savings card (4.6 surface).
import { Component, computed, inject, input } from '@angular/core';
import { DecimalPipe, DatePipe } from '@angular/common';
import { DecisionExplainerService } from '../../../shared/components/decision-explainer/decision-explainer.service';
import { RenderSavingsSummary } from './mission.service';

@Component({
  selector: 'bnos-savings-card',
  standalone: true,
  imports: [DecimalPipe, DatePipe],
  template: `
    <article class="rounded-2xl border border-emerald-400/20 bg-gradient-to-br from-emerald-500/[0.07] via-white/[0.02] to-cyan-500/[0.05] p-5 space-y-4">
      <header class="flex items-start justify-between gap-3">
        <div>
          <p class="text-[11px] uppercase tracking-wider text-emerald-300 font-semibold">4.6 · Render Savings</p>
          <h3 class="text-lg font-semibold text-white mt-0.5">Wall-clock saved by short-circuits</h3>
        </div>
        <button type="button" (click)="explain()"
          class="text-[11px] uppercase tracking-wider px-2 py-1 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors shrink-0"
          aria-label="Explain — opens the Decision Explainer drawer">
          Why?
        </button>
      </header>

      @if (data(); as d) {
        <div class="space-y-3">
          <div class="flex items-baseline gap-3">
            <span class="text-3xl font-bold bg-gradient-to-r from-emerald-300 to-cyan-300 bg-clip-text text-transparent tabular-nums">
              {{ d.estimatedTotalSavingsHumanReadable }}
            </span>
            <span class="text-xs text-slate-400">across {{ d.totalHits | number }} short-circuit hits</span>
          </div>

          @if (d.byIntent.length > 0) {
            <div class="pt-1 space-y-1.5">
              <p class="text-[11px] uppercase tracking-wider text-slate-400 font-semibold">By intent</p>
              @for (i of d.byIntent.slice(0, 5); track i.intent) {
                <div class="flex items-center justify-between text-xs">
                  <span class="text-slate-300">{{ i.intent }}</span>
                  <span class="font-mono text-slate-400">{{ i.totalHits | number }} hits · {{ formatMs(i.totalSavingsMs) }}</span>
                </div>
              }
            </div>
          }

          @if (d.topReused.length > 0) {
            <details class="text-xs">
              <summary class="cursor-pointer text-slate-400 hover:text-slate-200 select-none">Top {{ topCount() }} reused fingerprints</summary>
              <ul class="mt-2 space-y-1 max-h-48 overflow-y-auto pr-1">
                @for (t of d.topReused; track t.fingerprint) {
                  <li class="flex items-center justify-between gap-2">
                    <span class="font-mono text-[10px] text-slate-500 truncate">{{ t.fingerprint.slice(0, 12) }}…</span>
                    <span class="font-mono text-slate-300 shrink-0">{{ t.hitCount }}× · {{ formatMs(t.estimatedSavingsMs) }}</span>
                  </li>
                }
              </ul>
            </details>
          }

          <p class="text-[10px] text-slate-500 italic pt-2">
            computed {{ d.computedAtUtc | date:'HH:mm:ss' }} UTC · {{ d.totalEntries | number }} cached entries
          </p>
        </div>
      } @else {
        <div class="py-8 text-center text-sm text-slate-500 italic">
          telemetry unavailable — service unreachable or no short-circuits yet
        </div>
      }
    </article>
  `,
})
export class SavingsCardComponent {
  private readonly explainer = inject(DecisionExplainerService);
  readonly data = input<RenderSavingsSummary | null>(null);
  protected readonly topCount = computed(() => this.data()?.topReused.length ?? 0);

  protected formatMs(ms: number): string {
    if (ms <= 0) return '0s';
    const s = Math.floor(ms / 1000);
    if (s < 60) return `${s}s`;
    const m = Math.floor(s / 60), r = s % 60;
    if (m < 60) return `${m}m ${r}s`;
    const h = Math.floor(m / 60), mr = m % 60;
    return `${h}h ${mr}m`;
  }

  protected explain(): void {
    this.explainer.open({
      title: 'Render Savings — how the number is computed',
      summary: 'Aggregate wall-clock saved by the cinematic-DNA short-circuit chain. Every render the conductor skips because of a fingerprint hit, neighbourhood reuse, or heatmap-confirmed warm asset writes one row to RenderOutputCache; this card sums those rows.',
      compositionPath: [
        { label: '4.2 Fingerprint',     file: 'src/SharedLibrary/Intelligence/VideoLab/CinematicDnaFingerprint.cs' },
        { label: '4.5b Match',          note: 'Job DNA matches a recently-rendered structural twin' },
        { label: '4.5c Neighbourhood',  file: 'src/SharedLibrary/Intelligence/VideoLab/StructuralNeighborhoodPlanner.cs' },
        { label: '4.5d Heatmap',        file: 'src/SharedLibrary/Intelligence/VideoLab/AssetSlotHeatmap.cs' },
        { label: '4.6 Telemetry',       file: 'src/SharedLibrary/Intelligence/VideoLab/RenderSavingsTelemetry.cs' },
        { label: '4.9 Decision Engine', note: 'Final yes/no — chokepoint per ADR-0012' },
      ],
      inputs: [
        { label: 'Source',     value: 'RenderOutputCache table (intel.* schema, single-writer per ADR-0010)' },
        { label: 'Endpoint',   value: 'GET /api/cognitive/savings?topN=10' },
        { label: 'Refresh',    value: 'every 30s while /mission is open' },
      ],
      reasoningChips: [
        'Each cache row records the original render duration; the savings counter increments by that duration on every short-circuit hit.',
        'Top-reused fingerprints surface the structural patterns paying off most — useful input to the cousin-cluster compactor (4.8).',
        'By-intent breakdown shows which UserRenderIntent flavours are converging fastest in the cache.',
      ],
      links: [
        { label: 'ADR-0010 — Single-writer to intel.*',          href: 'docs/adr/0010-single-writer-intel.md',                                  kind: 'adr' },
        { label: 'ADR-0012 — Cinematic Conductor chokepoint',    href: 'docs/adr/0012-cinematic-conductor.md',                                  kind: 'adr' },
        { label: 'IRenderSavingsTelemetry.cs',                   href: 'src/OrchestratorService/Services/IRenderSavingsTelemetry.cs',           kind: 'source' },
        { label: 'RenderSavingsTelemetry.cs',                    href: 'src/SharedLibrary/Intelligence/VideoLab/RenderSavingsTelemetry.cs',     kind: 'source' },
        { label: 'CognitivePlanController.GetSavings',           href: 'src/OrchestratorService/Controllers/CognitivePlanController.cs',        kind: 'source' },
      ],
    });
  }
}
