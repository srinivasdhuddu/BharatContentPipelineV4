// BNOS Phase J-3 — Intent Pad.
//
// The 8 storytelling lenses from /api/cognitive/intents rendered as a
// pickable grid. Choosing a lens updates the StudioCompass intent halo
// (the faded polygon you see in the compass) and is persisted locally.
// The "Why?" affordance opens the Decision Explainer with a one-line
// summary of how each lens maps to the upstream intent enum.

import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { StudioService } from './studio.service';
import { DecisionExplainerService } from '../../../shared/components/decision-explainer/decision-explainer.service';

@Component({
  standalone: true,
  selector: 'bnos-intent-pad',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rounded-2xl border border-white/10 bg-slate-900/60 p-5 space-y-4">
      <header class="flex items-center gap-2">
        <h3 class="text-sm font-semibold text-white">Intent Lens</h3>
        <span class="ml-auto text-[11px] text-slate-400">{{ intents().length }} lenses</span>
        <button type="button" (click)="explain()"
          class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
          Why?
        </button>
      </header>

      @if (!intents().length) {
        <p class="text-[11px] text-slate-500 italic">Loading intent catalog…</p>
      } @else {
        <div class="grid grid-cols-1 sm:grid-cols-2 gap-2">
          @for (i of intents(); track i.id) {
            <button type="button"
              (click)="pick(i.id)"
              [attr.aria-pressed]="i.id === currentId()"
              class="text-left rounded-lg border p-3 transition-colors"
              [class.border-amber-300\\/60]="i.id === currentId()"
              [class.bg-amber-300\\/5]="i.id === currentId()"
              [class.border-white\\/5]="i.id !== currentId()"
              [class.hover\\:bg-white\\/5]="i.id !== currentId()">
              <div class="text-sm text-white font-medium">{{ i.displayName }}</div>
              <div class="text-[11px] text-slate-400 mt-0.5">{{ i.description }}</div>
            </button>
          }
        </div>
      }
    </article>
  `,
})
export class IntentPadComponent {
  private readonly studio = inject(StudioService);
  private readonly explainer = inject(DecisionExplainerService);

  protected readonly intents = this.studio.intents;
  protected readonly currentId = computed(() => this.studio.compass().intentId);

  protected pick(id: string): void {
    this.studio.setIntent(id);
  }

  protected explain(): void {
    this.explainer.open({
      title: 'Intent Lens — narrative shape selector',
      summary: 'Every Bharat Studio render is constrained by exactly one user intent. The lens you pick here determines the dominant render mode (5.6), the asset-resolution policy, and the upstream IntentCatalog enum value the orchestrator will see.',
      compositionPath: [
        { label: 'GET /api/cognitive/intents',     file: 'src/OrchestratorService/Controllers/CognitivePlanController.cs', note: 'Static IntentCatalog array, 8 lenses.' },
        { label: 'UserRenderIntent enum',          file: 'src/SharedLibrary/Enums/UserRenderIntent.cs',                    note: 'The actual upstream type — Auto is reserved for ML.NET, never picked from the UI.' },
        { label: 'CognitivePlanController.Plan',   file: 'src/OrchestratorService/Controllers/CognitivePlanController.cs', note: 'ParseIntent() rejects Auto with a 400.' },
      ],
      inputs: [
        { label: 'Currently chosen', value: this.currentId() },
        { label: 'Available lenses', value: this.intents().length },
      ],
      reasoningChips: [
        'A Studio session is one lens at a time — switching the lens reshapes the compass halo and rewires the predicted render path.',
        'Auto is intentionally NOT in the UI catalog: ML.NET is the only thing allowed to pick Auto, and even then it must materialize as one of these 8.',
        'The lens is persisted in localStorage but never written back to the orchestrator until the creator commits via Lock & Roll (still parked).',
      ],
      links: [
        { label: 'CognitivePlanController.cs',  href: 'src/OrchestratorService/Controllers/CognitivePlanController.cs', kind: 'source' },
        { label: 'UserRenderIntent.cs',         href: 'src/SharedLibrary/Enums/UserRenderIntent.cs',                    kind: 'source' },
      ],
    });
  }
}
