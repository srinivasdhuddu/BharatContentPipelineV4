// BNOS Phase J-2 — Conduct Health card (T13→T24 surface).
import { Component, inject, input } from '@angular/core';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { DecisionExplainerService } from '../../../shared/components/decision-explainer/decision-explainer.service';
import { ConductFullDiagnostics } from './mission.service';

@Component({
  selector: 'bnos-conduct-health-card',
  standalone: true,
  imports: [DecimalPipe, PercentPipe],
  template: `
    <article class="rounded-2xl border border-fuchsia-400/20 bg-gradient-to-br from-fuchsia-500/[0.07] via-white/[0.02] to-violet-500/[0.05] p-5 space-y-4">
      <header class="flex items-start justify-between gap-3">
        <div>
          <p class="text-[11px] uppercase tracking-wider text-fuchsia-300 font-semibold">§H-4 · Conduct & Trace</p>
          <h3 class="text-lg font-semibold text-white mt-0.5">Conductor execution health</h3>
        </div>
        <button type="button" (click)="explain()"
          class="text-[11px] uppercase tracking-wider px-2 py-1 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors shrink-0"
          aria-label="Explain — opens the Decision Explainer drawer">
          Why?
        </button>
      </header>

      @if (data(); as d) {
        <div class="grid grid-cols-2 gap-3">
          <div class="rounded-xl border border-white/5 bg-white/[0.03] p-3">
            <p class="text-[10px] uppercase tracking-wider text-slate-400">All-time</p>
            <p class="text-xl font-semibold text-white tabular-nums mt-1">{{ d.allTime.executions | number }}</p>
            <p class="text-[11px] text-slate-400 mt-0.5">
              <span class="text-emerald-300">{{ d.allTime.succeeded | number }} ok</span>
              <span class="mx-1 text-slate-600">·</span>
              <span class="text-rose-300">{{ d.allTime.failed | number }} fail</span>
            </p>
          </div>
          <div class="rounded-xl border border-white/5 bg-white/[0.03] p-3">
            <p class="text-[10px] uppercase tracking-wider text-slate-400">Recent window ({{ d.window.windowSize }})</p>
            <p class="text-xl font-semibold text-white tabular-nums mt-1">{{ d.window.failureRate | percent:'1.1-1' }}</p>
            <p class="text-[11px] text-slate-400 mt-0.5">failure rate · {{ d.window.failed }} / {{ d.window.attempts }}</p>
          </div>
        </div>

        @if (d.window.topFailureReasons.length > 0) {
          <div class="space-y-1.5">
            <p class="text-[11px] uppercase tracking-wider text-slate-400 font-semibold">Top failure reasons (window)</p>
            @for (r of d.window.topFailureReasons.slice(0, 5); track r.reason) {
              <div>
                <div class="flex items-center justify-between text-xs mb-0.5">
                  <span class="text-slate-300 truncate">{{ r.reason }}</span>
                  <span class="font-mono text-slate-400 shrink-0 ml-2">{{ r.count }} · {{ r.share | percent:'1.0-1' }}</span>
                </div>
                <div class="h-1 rounded-full bg-white/5 overflow-hidden">
                  <div class="h-full bg-gradient-to-r from-rose-400 to-amber-400" [style.width.%]="r.share * 100"></div>
                </div>
              </div>
            }
          </div>
        } @else {
          <p class="text-xs italic text-emerald-300/80">No failures in the recent window.</p>
        }

        <p class="text-[10px] text-slate-500 italic">
          {{ d.allTime.tracesWritten | number }} audit traces written all-time · §H-4 closed
        </p>
      } @else {
        <div class="py-8 text-center text-sm text-slate-500 italic">
          diagnostics unavailable — orchestrator unreachable
        </div>
      }
    </article>
  `,
})
export class ConductHealthCardComponent {
  private readonly explainer = inject(DecisionExplainerService);
  readonly data = input<ConductFullDiagnostics | null>(null);

  protected explain(): void {
    this.explainer.open({
      title: 'Conduct & Trace — execution health surface',
      summary: 'The conductor publishes one trace per execution and increments in-process counters on success/failure/compensation. This card fuses the all-time totals with a bounded rolling window so a recent burst is distinguishable from long-tail degradation.',
      compositionPath: [
        { label: 'T13 Telemetry',   note: 'ConductAndTraceTelemetry counters' },
        { label: 'T17 Window',      note: 'Bounded rolling-window failure share' },
        { label: 'T24 Reasons',     note: 'Top-N failure reasons by share' },
        { label: '§H-4 Closed',     note: 'Conduct-and-trace observability arc — commit 7c2cff3' },
      ],
      inputs: [
        { label: 'Endpoint',  value: 'GET /api/orchestrator/conduct-and-trace/diagnostics/full' },
        { label: 'Refresh',   value: 'every 30s' },
        { label: 'Source',    value: 'lock-free in-process counters + bounded ring buffer' },
      ],
      reasoningChips: [
        'All-time row gives long-horizon trust; recent-window row catches today\'s drift.',
        'Top failure reasons identify which conduct rejection codes dominate — actionable for operators.',
        'OTel Meter remains production source of truth; this is a cheap dashboard probe per ADR-0012.',
      ],
      links: [
        { label: 'ConductAndTraceController.cs',  href: 'src/OrchestratorService/Controllers/ConductAndTraceController.cs', kind: 'source' },
        { label: 'ADR-0012 — Conductor chokepoint', href: 'docs/adr/0012-cinematic-conductor.md',                          kind: 'adr' },
      ],
    });
  }
}
