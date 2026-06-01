// BNOS Phase J-4 — Atlas (Analyst persona) landing.
//
// Question of the day: "Where did the system actually save us time today,
// what's failing, and where is the next hour heading?"
//
// Composition:
//   • Decision Lattice (BENCHMARK)    — intent → engine → mode flow
//   • Savings Prism                    — hero number + per-intent decomposition
//   • Reason Constellation (BENCHMARK) — both-scope failure-reason polar
//
// All three cards consume the AtlasService snapshot signals; the page
// hydrates once on init and exposes a "Refresh now" button. §I-2 + §I-3
// honoured — read-only, never writes below the conductor.

import { Component, OnDestroy, OnInit, computed, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Subscription } from 'rxjs';
import { PersonaService } from '../../../core/persona/persona.service';
import { DecisionExplainerService } from '../../../shared/components/decision-explainer/decision-explainer.service';
import { AtlasService } from './atlas.service';
import { DecisionLatticeComponent } from './decision-lattice.component';
import { SavingsPrismComponent } from './savings-prism.component';
import { ReasonConstellationComponent } from './reason-constellation.component';

@Component({
  standalone: true,
  imports: [
    DatePipe,
    DecisionLatticeComponent,
    SavingsPrismComponent,
    ReasonConstellationComponent,
  ],
  template: `
    <div class="space-y-8">
      <header class="space-y-3">
        <div class="flex items-center gap-2 flex-wrap">
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full text-white font-semibold bg-gradient-to-r from-emerald-300 via-sky-400 to-violet-500">
            Analyst
          </span>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-gradient-to-r from-emerald-200 to-sky-300 text-slate-950 font-bold">
            ★ Benchmark · Decision Lattice + Reason Constellation
          </span>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-white/5 border border-white/10 text-slate-300">
            Phase J-4
          </span>
          @if (svc.lastSync(); as ts) {
            <span class="text-[11px] text-slate-500">· last sync {{ ts | date:'HH:mm:ss' }}</span>
          }
          <button type="button" (click)="refresh()"
            class="ml-auto text-[11px] uppercase tracking-wider px-2.5 py-1 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
            Refresh now
          </button>
          <button type="button" (click)="explain()"
            class="text-[11px] uppercase tracking-wider px-2.5 py-1 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
            Why?
          </button>
        </div>
        <h1 class="text-3xl font-semibold text-white">Atlas</h1>
        <p class="text-slate-300 max-w-3xl leading-relaxed">{{ greeting() }}</p>
      </header>

      <section>
        <bnos-decision-lattice [summary]="svc.savings()"/>
      </section>

      <section class="grid grid-cols-1 xl:grid-cols-2 gap-4">
        <bnos-savings-prism [data]="svc.savings()"/>
        <bnos-reason-constellation [data]="svc.reasons()"/>
      </section>

      @if (svc.lastErr(); as e) {
        <p class="text-[11px] text-rose-300/80 italic">last fetch error — {{ e }}. Cached values shown above.</p>
      }
    </div>
  `,
})
export class AtlasComponent implements OnInit, OnDestroy {
  protected readonly svc = inject(AtlasService);
  private readonly personaSvc = inject(PersonaService);
  private readonly explainer = inject(DecisionExplainerService);
  private hydrateSub?: Subscription;

  protected readonly greeting = computed(() => this.personaSvc.descriptor().questionOfTheDay);

  ngOnInit(): void {
    this.hydrateSub = this.svc.hydrate().subscribe();
  }

  ngOnDestroy(): void {
    this.hydrateSub?.unsubscribe();
  }

  protected refresh(): void {
    this.hydrateSub?.unsubscribe();
    this.hydrateSub = this.svc.hydrate().subscribe();
  }

  protected explain(): void {
    this.explainer.open({
      title: 'Atlas — three benchmark visualizations on one page',
      summary: 'Atlas reads three orchestrator surfaces and projects them onto three views designed for falsifiability: every shape on screen is rebuildable from the JSON below. No physics, no D3 force layouts, no animations that hide the math.',
      compositionPath: [
        { label: 'GET /api/cognitive/savings',                                     file: 'src/OrchestratorService/Controllers/CognitivePlanController.cs',  note: 'Feeds Decision Lattice + Savings Prism.' },
        { label: 'GET /api/orchestrator/conduct-and-trace/diagnostics/full',       file: 'src/OrchestratorService/Controllers/ConductAndTraceController.cs', note: 'Feeds the all-time vs window comparison.' },
        { label: 'GET /api/orchestrator/conduct-and-trace/diagnostics/reasons',    file: 'src/OrchestratorService/Controllers/ConductAndTraceController.cs', note: 'Feeds Reason Constellation; lighter than diagnostics/full.' },
      ],
      inputs: [
        { label: 'Total cache hits today', value: this.svc.savings()?.totalHits ?? 0 },
        { label: 'Total executions',       value: this.svc.conduct()?.allTime?.executions ?? 0 },
        { label: 'Failure rate (window)',  value: this.svc.conduct()?.window?.failureRate ?? 0 },
      ],
      reasoningChips: [
        'Decision Lattice band thickness ∝ intent.totalHits / sum(totalHits) — auditable from the savings JSON.',
        'Reason Constellation uses log-scaled radius so a single rare reason still gets a visible dot, not buried.',
        'All three views render from the same hydration call — no per-card polling, no race conditions.',
      ],
      links: [
        { label: 'CognitivePlanController.cs',     href: 'src/OrchestratorService/Controllers/CognitivePlanController.cs',  kind: 'source' },
        { label: 'ConductAndTraceController.cs',   href: 'src/OrchestratorService/Controllers/ConductAndTraceController.cs', kind: 'source' },
        { label: 'ADR-0012 — conduct-and-trace',   href: 'docs/ADR/ADR-0012-conduct-and-trace.md',                          kind: 'adr'    },
      ],
      mermaid: `flowchart LR
  api[/cognitive/savings/] --> svc[AtlasService.hydrate]
  diag[/diagnostics/full/] --> svc
  rsn[/diagnostics/reasons/] --> svc
  svc --> lattice[Decision Lattice]
  svc --> prism[Savings Prism]
  svc --> constellation[Reason Constellation]
  lattice --> page((/atlas))
  prism --> page
  constellation --> page`,
    });
  }
}
