// BNOS Phase J-3 — Studio (Creator persona landing).
//
// Question of the day: "What story should I tell next, and what's the
// fastest path from idea to render?"
//
// Composition:
//   • Story Compass (BENCHMARK)  — six-axis polar shape of the narrative
//   • Intent Lens                — 8 lenses from /api/cognitive/intents
//   • Engine Bench               — live roster from /api/cognitive/engines
//   • Draft Vault                — local-only creator drafts + compass pose
//   • Lock & Roll banner         — placeholder; explainer maps the path
//                                  to /api/orchestrator/jobs (parked).
//
// §I-3: this surface NEVER writes anything below the conductor. Drafts
// live in localStorage; intents/engines are read-only fetches. The only
// way render work hits the orchestrator is through Lock & Roll, which
// is parked behind an explainer until backend wiring lands in J-3.b.

import { Component, OnDestroy, OnInit, computed, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Subscription } from 'rxjs';
import { PersonaService } from '../../../core/persona/persona.service';
import { StudioService } from './studio.service';
import { StoryCompassComponent } from './story-compass.component';
import { IntentPadComponent } from './intent-pad.component';
import { EngineBenchCardComponent } from './engine-bench-card.component';
import { DraftVaultCardComponent } from './draft-vault-card.component';
import { DecisionExplainerService } from '../../../shared/components/decision-explainer/decision-explainer.service';

@Component({
  standalone: true,
  imports: [
    DatePipe,
    StoryCompassComponent,
    IntentPadComponent,
    EngineBenchCardComponent,
    DraftVaultCardComponent,
  ],
  template: `
    <div class="space-y-8">
      <header class="space-y-3">
        <div class="flex items-center gap-2 flex-wrap">
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full text-white font-semibold bg-gradient-to-r from-amber-300 via-fuchsia-400 to-violet-500">
            Creator
          </span>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-gradient-to-r from-amber-200 to-fuchsia-300 text-slate-950 font-bold">
            ★ Benchmark · Story Compass
          </span>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-white/5 border border-white/10 text-slate-300">
            Phase J-3
          </span>
          @if (svc.lastSync(); as ts) {
            <span class="text-[11px] text-slate-500">· last sync {{ ts | date:'HH:mm:ss' }}</span>
          }
          <button type="button" (click)="rollExplainer()"
            class="ml-auto text-[11px] uppercase tracking-wider px-3 py-1 rounded-md font-semibold text-slate-950
                   bg-gradient-to-r from-amber-300 to-fuchsia-400 hover:brightness-110 transition">
            Lock & Roll →
          </button>
        </div>
        <h1 class="text-3xl font-semibold text-white">Studio</h1>
        <p class="text-slate-300 max-w-3xl leading-relaxed">{{ greeting() }}</p>
      </header>

      <section class="grid grid-cols-1 xl:grid-cols-3 gap-4">
        <div class="xl:col-span-2">
          <bnos-story-compass/>
        </div>
        <div class="space-y-4">
          <bnos-intent-pad/>
          <bnos-engine-bench-card/>
        </div>
      </section>

      <section>
        <bnos-draft-vault-card/>
      </section>

      @if (svc.lastErr(); as e) {
        <p class="text-[11px] text-rose-300/80 italic">last fetch error — {{ e }}. Cached values shown above.</p>
      }
    </div>
  `,
})
export class StudioComponent implements OnInit, OnDestroy {
  protected readonly svc = inject(StudioService);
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

  protected rollExplainer(): void {
    const reading = this.svc.compass();
    this.explainer.open({
      title: 'Lock & Roll — from Studio compass to orchestrator job',
      summary: 'Lock & Roll is the single transition from creative intent (this surface) to a real render job. It is intentionally PARKED while we wire the conductor-side capture; pressing it today only opens this explainer so the path can be audited.',
      compositionPath: [
        { label: 'Studio Compass reading',         file: 'src/client/src/app/features/personas/studio/studio.service.ts',         note: 'Six-axis local pose + chosen intent.' },
        { label: 'POST /api/cognitive/plan',       file: 'src/OrchestratorService/Controllers/CognitivePlanController.cs',        note: 'Today this needs ScriptHash + SceneHints — Studio will synthesize a draft script in J-3.b.' },
        { label: 'POST /api/orchestrator/jobs',    file: 'src/OrchestratorService/Controllers/JobsController.cs',                 note: 'Final commit — creates the JobEntity and emits the JobCreatedEvent.' },
        { label: 'BNOS conductor /hubs/brain',     file: 'src/OrchestratorService/Hubs/BrainHub.cs',                              note: 'Once committed, the Conductor ticker on the top bar will start narrating the job.' },
      ],
      inputs: [
        { label: 'Chosen intent', value: reading.intentId },
        { label: 'Compass intensity (RMS)', value: this.intensity().toFixed(2) },
        { label: 'Local drafts saved', value: this.svc.drafts().length },
      ],
      reasoningChips: [
        'The compass is the FIRST source of truth — every downstream decision should flow from these six axes plus the chosen lens.',
        'The Plan call is heavy (it expects scene hints) so J-3.b will introduce a lightweight POST /api/cognitive/draft-plan that takes only an idea string and a compass reading.',
        '§I-3: until that endpoint ships, Lock & Roll cannot persist anything below the conductor — and we will not generate scenes IDE-side.',
      ],
      links: [
        { label: 'CognitivePlanController.cs',    href: 'src/OrchestratorService/Controllers/CognitivePlanController.cs',  kind: 'source' },
        { label: 'JobsController.cs',             href: 'src/OrchestratorService/Controllers/JobsController.cs',           kind: 'source' },
        { label: 'BrainHub.cs',                   href: 'src/OrchestratorService/Hubs/BrainHub.cs',                        kind: 'source' },
        { label: 'Master tracker — Phase J plan', href: 'docs/MASTER_TRACKER.md',                                          kind: 'doc'    },
      ],
    });
  }

  private intensity(): number {
    const r = this.svc.compass();
    const v = [r.pace, r.tone, r.depth, r.breadth, r.mode, r.duration];
    return Math.sqrt(v.reduce((s, x) => s + x * x, 0) / v.length);
  }
}
