// BNOS Phase J-5 — Inbox (Operator persona).
//
// The just-fired feed: every conductor event is a row with one-click
// thumbs-up/down. Votes are local-only (§I-2: never writes below the
// conductor) and feed the FeedbackTuner BENCHMARK card on the right.
//
// Empty-state: when the brain hub is offline OR there are no events,
// a "Seed demo" button injects 4 synthetic events client-side so the
// surface is exercisable without an orchestrator.

import { ChangeDetectionStrategy, Component, OnInit, computed, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router } from '@angular/router';
import { BrainHubService } from '../../../core/realtime/brain-hub.service';
import { DecisionExplainerService } from '../../../shared/components/decision-explainer/decision-explainer.service';
import { PersonaService } from '../../../core/persona/persona.service';
import { FeedbackTunerComponent } from './feedback-tuner.component';
import { InboxRow, InboxService } from './inbox.service';

@Component({
  standalone: true,
  imports: [DatePipe, FeedbackTunerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="space-y-8">
      <header class="space-y-3">
        <div class="flex items-center gap-2 flex-wrap">
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full text-white font-semibold bg-gradient-to-r from-cyan-400 via-sky-500 to-indigo-500">
            Operator
          </span>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-gradient-to-r from-cyan-200 to-fuchsia-300 text-slate-950 font-bold">
            ★ Benchmark · Feedback Tuner
          </span>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-white/5 border border-white/10 text-slate-300">
            Phase J-5
          </span>
          @if (!hub.connected()) {
            <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-amber-500/20 text-amber-200 border border-amber-400/30">
              telemetry paused
            </span>
          }
          <button type="button" (click)="explain()"
            class="ml-auto text-[11px] uppercase tracking-wider px-2.5 py-1 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
            Why?
          </button>
          <button type="button" (click)="openPreferences()"
            class="text-[11px] uppercase tracking-wider px-2.5 py-1 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
            Preferences
          </button>
        </div>
        <h1 class="text-3xl font-semibold text-white">Inbox</h1>
        <p class="text-slate-300 max-w-3xl leading-relaxed">{{ greeting() }}</p>
      </header>

      <div class="grid grid-cols-1 xl:grid-cols-3 gap-4">
        <section class="xl:col-span-2 rounded-2xl border border-white/10 bg-slate-900/60 p-5 space-y-3">
          <header class="flex items-center gap-2">
            <h2 class="text-sm font-semibold text-white">Just-fired feed</h2>
            <span class="text-[11px] text-slate-500">{{ rows().length }} recent · {{ totalSampled() }} voted</span>
            <button type="button" (click)="seed()"
              class="ml-auto text-[10px] uppercase tracking-wider px-2 py-0.5 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300">
              Seed demo
            </button>
            <button type="button" (click)="resetVotes()"
              class="text-[10px] uppercase tracking-wider px-2 py-0.5 rounded-md border border-rose-400/30 bg-rose-500/10 hover:bg-rose-500/20 text-rose-200">
              Reset votes
            </button>
          </header>

          @if (!rows().length) {
            <p class="text-[11px] text-slate-500 italic py-12 text-center">
              No conductor events yet. Click "Seed demo" to inject 4 synthetic rows.
            </p>
          } @else {
            <ul class="divide-y divide-white/5">
              @for (row of rows(); track row.key) {
                <li class="py-3 flex items-center gap-3">
                  <div class="flex-1 min-w-0">
                    <div class="flex items-center gap-2">
                      <span class="text-[10px] uppercase tracking-wider px-1.5 py-0.5 rounded bg-white/5 text-slate-300">
                        {{ row.event.kind }}
                      </span>
                      <span class="text-sm text-white truncate">{{ row.title }}</span>
                      @if (row.engine) {
                        <span class="text-[10px] text-slate-400 font-mono">· {{ row.engine }}</span>
                      }
                      @if (row.intent) {
                        <span class="text-[10px] text-slate-500 font-mono">· {{ row.intent }}</span>
                      }
                    </div>
                    <div class="text-[11px] text-slate-500 mt-0.5">
                      {{ row.event.atIso | date:'mediumTime' }}
                      @if (row.event.jobId) { · job {{ row.event.jobId }} }
                      @if (row.verdict)     { · verdict {{ row.verdict }} }
                    </div>
                  </div>
                  <div class="flex items-center gap-1.5">
                    <button type="button" (click)="vote(row, 'up')"
                      class="w-8 h-8 rounded-md border transition-colors flex items-center justify-center"
                      [class.border-emerald-400\\/40]="row.currentVote === 'up'"
                      [class.bg-emerald-500\\/20]="row.currentVote === 'up'"
                      [class.text-emerald-200]="row.currentVote === 'up'"
                      [class.border-white\\/10]="row.currentVote !== 'up'"
                      [class.text-slate-400]="row.currentVote !== 'up'"
                      [class.hover\\:bg-white\\/10]="row.currentVote !== 'up'"
                      [attr.aria-label]="'thumbs up'">▲</button>
                    <button type="button" (click)="vote(row, 'down')"
                      class="w-8 h-8 rounded-md border transition-colors flex items-center justify-center"
                      [class.border-rose-400\\/40]="row.currentVote === 'down'"
                      [class.bg-rose-500\\/20]="row.currentVote === 'down'"
                      [class.text-rose-200]="row.currentVote === 'down'"
                      [class.border-white\\/10]="row.currentVote !== 'down'"
                      [class.text-slate-400]="row.currentVote !== 'down'"
                      [class.hover\\:bg-white\\/10]="row.currentVote !== 'down'"
                      [attr.aria-label]="'thumbs down'">▼</button>
                    @if (row.currentVote) {
                      <button type="button" (click)="clear(row)"
                        class="text-[10px] uppercase tracking-wider px-1.5 py-0.5 rounded text-slate-400 hover:text-slate-200">
                        clear
                      </button>
                    }
                  </div>
                </li>
              }
            </ul>
          }
        </section>

        <bnos-feedback-tuner/>
      </div>
    </div>
  `,
})
export class InboxComponent implements OnInit {
  protected readonly svc = inject(InboxService);
  protected readonly hub = inject(BrainHubService);
  private readonly personaSvc = inject(PersonaService);
  private readonly explainer = inject(DecisionExplainerService);
  private readonly router = inject(Router);

  protected readonly rows = this.svc.rows;
  protected readonly totalSampled = this.svc.totalSampled;
  protected readonly greeting = computed(() => this.personaSvc.descriptor().questionOfTheDay);

  ngOnInit(): void {
    void this.hub.connect();
  }

  protected vote(row: InboxRow, sentiment: 'up' | 'down'): void {
    if (row.currentVote === sentiment) {
      this.svc.clearVote(row);
    } else {
      this.svc.vote(row, sentiment);
    }
  }

  protected clear(row: InboxRow): void {
    this.svc.clearVote(row);
  }

  protected resetVotes(): void {
    this.svc.resetAll();
  }

  protected seed(): void {
    this.svc.seedDemo();
  }

  protected openPreferences(): void {
    void this.router.navigateByUrl('/operator-preferences');
  }

  protected explain(): void {
    this.explainer.open({
      title: 'Inbox — closed-loop operator preference',
      summary: 'Each thumbs-vote is hashed against the conductor event key and folded into a per-engine bias delta via tanh((up − down) / 4). Local-only (§I-2). Visible math (§I-3 — no hidden ML).',
      compositionPath: [
        { label: 'BrainHubService.recent (signal)',                   file: 'src/client/src/app/core/realtime/brain-hub.service.ts',                   note: 'Source of conductor events.' },
        { label: 'InboxService.vote / engineDeltas',                  file: 'src/client/src/app/features/personas/inbox/inbox.service.ts',             note: 'Local ledger + tanh squash.' },
        { label: 'FeedbackTunerComponent (BENCHMARK)',                file: 'src/client/src/app/features/personas/inbox/feedback-tuner.component.ts',  note: 'Bias divergence chart + tanh curve.' },
        { label: 'RenderActionOutcomeEntity.OperatorId (server, J-?)', file: 'src/SharedLibrary/Models/RenderActionOutcomeEntity.cs',                  note: 'Future write-through column already present.' },
      ],
      inputs: [
        { label: 'Total votes',     value: this.totalSampled() },
        { label: 'Engines tracked', value: this.svc.engineDeltas().length },
        { label: 'Tier',            value: this.svc.tier().label },
      ],
      reasoningChips: [
        'tanh squash gives early votes outsize effect — the first 3 votes already pull bias halfway.',
        'Sample-size discount is enforced by tier ribbon: cold (<3), shaping (<12), engaged (≥12).',
        'Vote is keyed on (kind, jobId, atIso) so the same row cannot be double-counted.',
      ],
      links: [
        { label: 'inbox.service.ts',          href: 'src/client/src/app/features/personas/inbox/inbox.service.ts',            kind: 'source' },
        { label: 'feedback-tuner.component.ts', href: 'src/client/src/app/features/personas/inbox/feedback-tuner.component.ts', kind: 'source' },
        { label: 'ADR-0014 — operator overlay', href: 'docs/ADR/ADR-0014-operator-overlay.md',                                kind: 'adr'    },
      ],
      mermaid: `flowchart LR
  hub[BrainHub: ConductorEvent] --> feed[Inbox feed row]
  feed -->|thumbs up/down| ledger[(localStorage<br/>bnos.inbox.feedback.v1)]
  ledger --> deltas[engineDeltas]
  deltas -->|tanh squash| tuner[Feedback Tuner]
  tuner --> overlay[Per-operator weight overlay]
  overlay -.parked.-> entity[(RenderActionOutcomeEntity.OperatorId)]`,
    });
  }
}
