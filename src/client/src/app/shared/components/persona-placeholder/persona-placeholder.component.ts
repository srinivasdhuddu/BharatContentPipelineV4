// BNOS Phase J-1 — Persona surface placeholder.
//
// Reusable shell for the 6 new persona-aware routes. Each surface page passes
// in its primitive roster, persona accent, and incoming-phase tag. The placeholder
// page itself is genuinely useful even before its primitives ship: it documents
// the full innovation graph, links into the relevant ADRs and source files, and
// fires the Decision Explainer drawer on click for any primitive that already
// has a contract locked.

import { Component, inject, input } from '@angular/core';
import { DecisionExplainerService, DecisionExplainer } from '../decision-explainer/decision-explainer.service';

export interface PrimitiveRosterEntry {
  readonly tag: string;            // "5.5d2g"
  readonly title: string;          // "Cross-Cluster Render Sequencer"
  readonly oneLiner: string;
  readonly status: 'live' | 'beta' | 'soon' | 'planned';
  readonly explainer?: DecisionExplainer;
}

@Component({
  selector: 'bnos-persona-placeholder',
  standalone: true,
  template: `
    <div class="space-y-8">
      <header class="space-y-3">
        <div class="flex items-center gap-2">
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full text-white font-semibold bg-gradient-to-r {{ accent() }}">
            {{ persona() }}
          </span>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full bg-white/5 border border-white/10 text-slate-300">
            Phase {{ phase() }}
          </span>
        </div>
        <h1 class="text-3xl font-semibold text-white">{{ title() }}</h1>
        <p class="text-slate-300 max-w-3xl leading-relaxed">{{ subtitle() }}</p>
      </header>

      <section>
        <h2 class="text-sm font-semibold uppercase tracking-wider text-slate-400 mb-4">
          Primitive roster ({{ roster().length }})
        </h2>
        <div class="grid grid-cols-1 lg:grid-cols-2 gap-3">
          @for (p of roster(); track p.tag) {
            <button type="button"
              [disabled]="!p.explainer"
              (click)="open(p)"
              class="text-left rounded-xl border border-white/5 bg-white/[0.03] hover:bg-white/[0.06] hover:border-white/10 p-4 transition-colors disabled:opacity-70 disabled:cursor-default disabled:hover:bg-white/[0.03]"
            >
              <div class="flex items-start justify-between gap-2 mb-1.5">
                <div class="flex items-center gap-2 min-w-0">
                  <span class="font-mono text-[11px] px-1.5 py-0.5 rounded bg-cyan-500/10 border border-cyan-400/30 text-cyan-200 shrink-0">{{ p.tag }}</span>
                  <h3 class="text-sm font-semibold text-white truncate">{{ p.title }}</h3>
                </div>
                <span class="text-[10px] uppercase tracking-wider px-1.5 py-0.5 rounded shrink-0"
                  [class.bg-emerald-500\\/15]="p.status === 'live'"
                  [class.text-emerald-300]="p.status === 'live'"
                  [class.bg-amber-500\\/15]="p.status === 'beta'"
                  [class.text-amber-300]="p.status === 'beta'"
                  [class.bg-fuchsia-500\\/15]="p.status === 'soon'"
                  [class.text-fuchsia-300]="p.status === 'soon'"
                  [class.bg-slate-500\\/15]="p.status === 'planned'"
                  [class.text-slate-400]="p.status === 'planned'"
                >{{ p.status }}</span>
              </div>
              <p class="text-xs text-slate-400 leading-relaxed">{{ p.oneLiner }}</p>
              @if (p.explainer) {
                <p class="mt-2 text-[11px] text-cyan-300/80">Click to open the Decision Explainer →</p>
              }
            </button>
          }
        </div>
      </section>
    </div>
  `,
})
export class PersonaPlaceholderComponent {
  private readonly svc = inject(DecisionExplainerService);

  readonly persona  = input.required<string>();
  readonly title    = input.required<string>();
  readonly subtitle = input.required<string>();
  readonly accent   = input.required<string>();
  readonly phase    = input.required<string>();
  readonly roster   = input.required<readonly PrimitiveRosterEntry[]>();

  protected open(p: PrimitiveRosterEntry): void {
    if (p.explainer) this.svc.open(p.explainer);
  }
}
