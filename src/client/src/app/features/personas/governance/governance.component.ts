// BNOS Phase J-6 — Governance Console (Auditor persona).
//
// Composes the candidate event list (left) with the Provenance Spine
// BENCHMARK card (right). Picking any conductor event re-renders the
// spine for that anchor's full causal lineage. §I-2 + §I-3 honoured —
// read-only, never writes; reasoning is fully visible in the spine
// metadata.

import { ChangeDetectionStrategy, Component, OnInit, computed, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { BrainHubService, ConductorEvent } from '../../../core/realtime/brain-hub.service';
import { DecisionExplainerService } from '../../../shared/components/decision-explainer/decision-explainer.service';
import { PersonaService } from '../../../core/persona/persona.service';
import { InboxService } from '../inbox/inbox.service';
import { GovernanceService, provenanceKey } from './governance.service';
import { ProvenanceSpineComponent } from './provenance-spine.component';

@Component({
  standalone: true,
  imports: [DatePipe, ProvenanceSpineComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="space-y-8">
      <header class="space-y-3">
        <div class="flex items-center gap-2 flex-wrap">
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full text-white font-semibold bg-gradient-to-r from-violet-400 via-fuchsia-500 to-rose-400">
            Auditor
          </span>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-gradient-to-r from-violet-200 to-rose-300 text-slate-950 font-bold">
            ★ Benchmark · Provenance Spine
          </span>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-white/5 border border-white/10 text-slate-300">
            Phase J-6
          </span>
          @if (!hub.connected()) {
            <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-amber-500/20 text-amber-200 border border-amber-400/30">
              telemetry paused
            </span>
          }
          <button type="button" (click)="seed()"
            class="ml-auto text-[11px] uppercase tracking-wider px-2.5 py-1 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
            Seed demo
          </button>
          <button type="button" (click)="explain()"
            class="text-[11px] uppercase tracking-wider px-2.5 py-1 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
            Why?
          </button>
        </div>
        <h1 class="text-3xl font-semibold text-white">Governance</h1>
        <p class="text-slate-300 max-w-3xl leading-relaxed">{{ greeting() }}</p>
      </header>

      <div class="grid grid-cols-1 xl:grid-cols-5 gap-4">
        <section class="xl:col-span-2 rounded-2xl border border-white/10 bg-slate-900/60 p-5 space-y-3">
          <header class="flex items-center gap-2">
            <h2 class="text-sm font-semibold text-white">Candidate events</h2>
            <span class="text-[11px] text-slate-500">{{ candidates().length }} recent</span>
          </header>
          @if (!candidates().length) {
            <p class="text-[11px] text-slate-500 italic py-12 text-center">
              No conductor events. Click "Seed demo" to inject 4 synthetic anchors.
            </p>
          } @else {
            <ul class="divide-y divide-white/5">
              @for (e of candidates(); track key(e)) {
                <li>
                  <button type="button" (click)="select(e)"
                    class="w-full text-left py-2.5 px-2 rounded-md transition-colors flex items-center gap-2"
                    [class.bg-violet-500\\/10]="isSelected(e)"
                    [class.border]="isSelected(e)"
                    [class.border-violet-400\\/40]="isSelected(e)"
                    [class.hover\\:bg-white\\/5]="!isSelected(e)">
                    <span class="text-[10px] uppercase tracking-wider px-1.5 py-0.5 rounded bg-white/5 text-slate-300 font-mono">
                      {{ e.kind }}
                    </span>
                    <span class="text-sm text-white truncate">{{ e.jobId ?? '—' }}</span>
                    <span class="ml-auto text-[10px] text-slate-500 font-mono">{{ e.atIso | date:'HH:mm:ss' }}</span>
                  </button>
                </li>
              }
            </ul>
          }
        </section>

        <div class="xl:col-span-3">
          <bnos-provenance-spine [spine]="svc.spine()"/>
        </div>
      </div>
    </div>
  `,
})
export class GovernanceComponent implements OnInit {
  protected readonly svc = inject(GovernanceService);
  protected readonly hub = inject(BrainHubService);
  private readonly inbox = inject(InboxService);
  private readonly personaSvc = inject(PersonaService);
  private readonly explainer = inject(DecisionExplainerService);

  protected readonly candidates = this.svc.candidates;
  protected readonly greeting = computed(() => this.personaSvc.descriptor().questionOfTheDay);

  ngOnInit(): void {
    void this.hub.connect();
  }

  protected select(e: ConductorEvent): void {
    this.svc.select(e);
  }

  protected isSelected(e: ConductorEvent): boolean {
    return this.svc.selectedKey() === provenanceKey(e);
  }

  protected key(e: ConductorEvent): string {
    return provenanceKey(e);
  }

  protected seed(): void {
    this.inbox.seedDemo();
  }

  protected explain(): void {
    const s = this.svc.spine();
    this.explainer.open({
      title: 'Provenance Spine — one audit row, one chain',
      summary: 'Pick any conductor event and the Spine renders its full causal lineage on one screen: request → plan → conduct → render → trace → audit. Status pills, file/source lineage, and a monotonic timestamp axis make it impossible to lose the thread.',
      compositionPath: [
        { label: 'BrainHubService.recent (signal)',         file: 'src/client/src/app/core/realtime/brain-hub.service.ts',                            note: 'Source of anchor events.' },
        { label: 'GovernanceService.spine (computed)',      file: 'src/client/src/app/features/personas/governance/governance.service.ts',            note: 'Hand-builds 6-phase spine from event payload + routing matrix.' },
        { label: 'ProvenanceSpineComponent (BENCHMARK)',    file: 'src/client/src/app/features/personas/governance/provenance-spine.component.ts',    note: 'Vertical vertebral SVG + status discs + source lineage.' },
        { label: 'ConductAndTraceController.cs',            file: 'src/OrchestratorService/Controllers/ConductAndTraceController.cs',                  note: 'Owns the conduct → trace gate.' },
      ],
      inputs: [
        { label: 'Selected anchor', value: s?.anchor?.kind ?? '(none)' },
        { label: 'Phases',          value: s?.nodes?.length ?? 0 },
        { label: 'Spine built',     value: s?.buildAt ?? '—' },
      ],
      reasoningChips: [
        'Six phases by design — request, plan, conduct, render, trace, audit. Any gap on the chain is a missing entity.',
        'Timestamps are monotonic by construction (offsets from anchor) so visual order = causal order.',
        'Each node carries a "source" path so the auditor can reach the owning C# file in two clicks.',
      ],
      links: [
        { label: 'governance.service.ts',          href: 'src/client/src/app/features/personas/governance/governance.service.ts',         kind: 'source' },
        { label: 'provenance-spine.component.ts',  href: 'src/client/src/app/features/personas/governance/provenance-spine.component.ts', kind: 'source' },
        { label: 'ADR-0015 — provenance spine',    href: 'docs/ADR/ADR-0015-provenance-spine.md',                                          kind: 'adr'    },
      ],
      mermaid: `flowchart TD
  request[Request received] --> plan[Cognitive plan resolved]
  plan --> conduct[Conductor verdict]
  conduct --> render[Render dispatched]
  render --> trace[Trace publish gated]
  trace --> audit[(Audit row)]
  audit -.lineage.-> request`,
    });
  }
}
