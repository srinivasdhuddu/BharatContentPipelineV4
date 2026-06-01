// BNOS Phase J-2 — Mission Control (Operator landing, panels live).
//
// Question of the day: "What does the brain want me to render today, in
// what order, with what budget — and which short-circuits saved how much
// wall-clock since I last looked?"
//
// Composition: three live cards (slate · savings · conduct-health) +
// roadmap roster. Each card has a Decision Explainer "Why?" hook so any
// number on screen is one click away from its inputs and ADR.

import { Component, computed, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Subscription } from 'rxjs';
import { PipelineService } from '../../../core/services/pipeline.service';
import { JobStatusResponse } from '../../../core/models/pipeline.models';
import { PersonaService } from '../../../core/persona/persona.service';
import { MissionService } from './mission.service';
import { SavingsCardComponent } from './savings-card.component';
import { ConductHealthCardComponent } from './conduct-health-card.component';
import { RenderSlateCardComponent, MissionJobSummary } from './render-slate-card.component';
import { PersonaPlaceholderComponent, PrimitiveRosterEntry } from '../../../shared/components/persona-placeholder/persona-placeholder.component';

const ROADMAP: readonly PrimitiveRosterEntry[] = [
  { tag: 'J-2.b', title: 'Live render slate from /api/cognitive/render-order', oneLiner: 'Wire 5.5d2g cross-cluster sequencer to a real REST endpoint',                       status: 'soon' },
  { tag: 'J-2.c', title: 'Bottleneck-aware budget banner',                     oneLiner: 'Surface 5.4 + 5.4e summary at the top of the slate',                                  status: 'soon' },
  { tag: 'J-2.d', title: 'Per-job mode + quality preview',                     oneLiner: 'Inline 5.6 mode pick + 5.7 quality band per slate row',                              status: 'soon' },
  { tag: 'J-5',   title: 'Inbox feedback loop',                                oneLiner: 'Operator thumbs-up/down on actions feeds 5.1d personalised weights',                  status: 'soon' },
];

@Component({
  standalone: true,
  imports: [
    DatePipe,
    SavingsCardComponent,
    ConductHealthCardComponent,
    RenderSlateCardComponent,
    PersonaPlaceholderComponent,
  ],
  template: `
    <div class="space-y-8">
      <header class="space-y-3">
        <div class="flex items-center gap-2 flex-wrap">
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full text-white font-semibold bg-gradient-to-r from-cyan-400 via-sky-500 to-indigo-500">
            Operator
          </span>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-white/5 border border-white/10 text-slate-300">
            Phase J-2 · panels live
          </span>
          @if (svc.lastSync(); as ts) {
            <span class="text-[11px] text-slate-500">· last sync {{ ts | date:'HH:mm:ss' }}</span>
          }
          <button type="button" (click)="refresh()"
            class="ml-auto text-[11px] uppercase tracking-wider px-2.5 py-1 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
            Refresh now
          </button>
        </div>
        <h1 class="text-3xl font-semibold text-white">Mission Control</h1>
        <p class="text-slate-300 max-w-3xl leading-relaxed">{{ greeting() }}</p>
      </header>

      <section class="grid grid-cols-1 lg:grid-cols-3 gap-4">
        <bnos-render-slate-card    [jobs]="jobSummaries()"/>
        <bnos-savings-card         [data]="svc.savings()"/>
        <bnos-conduct-health-card  [data]="svc.conduct()"/>
      </section>

      @if (svc.lastErr(); as e) {
        <p class="text-[11px] text-rose-300/80 italic">last fetch error — {{ e }}. Cached values shown above.</p>
      }

      <section>
        <bnos-persona-placeholder
          persona="Operator · roadmap"
          title="What lands next on Mission Control"
          subtitle="The cards above are wired to real backend surfaces. The roster below tracks what J-2 still owes — every entry will become an inline card on this page."
          accent="from-cyan-400 via-sky-500 to-indigo-500"
          phase="J-2 in flight"
          [roster]="roadmap"
        />
      </section>
    </div>
  `,
})
export class MissionComponent implements OnInit, OnDestroy {
  protected readonly svc = inject(MissionService);
  private readonly personaSvc = inject(PersonaService);
  private readonly pipeline = inject(PipelineService);
  private jobsSub?: Subscription;

  protected readonly roadmap = ROADMAP;
  private readonly jobs = signal<readonly JobStatusResponse[]>([]);

  protected readonly jobSummaries = computed<readonly MissionJobSummary[]>(() =>
    this.jobs().map(j => ({
      jobId:        j.jobId,
      title:        j.topic,
      state:        String(j.status),
      createdAtIso: j.created,
    }))
  );

  protected readonly greeting = computed(() => this.personaSvc.descriptor().questionOfTheDay);

  ngOnInit(): void {
    this.svc.start();
    this.refreshJobs();
  }

  ngOnDestroy(): void {
    this.svc.stop();
    this.jobsSub?.unsubscribe();
  }

  protected refresh(): void {
    this.svc.refreshOnce().subscribe();
    this.refreshJobs();
  }

  private refreshJobs(): void {
    this.jobsSub?.unsubscribe();
    this.jobsSub = this.pipeline.listJobs().subscribe({
      next: (j) => this.jobs.set(j ?? []),
      error: () => { /* keep prior */ },
    });
  }
}
