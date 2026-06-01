// BNOS Phase J-1 — Operator Preferences.
//
// Surface for the operator's persona override + their inferred activity
// snapshot. Phase J-5 will extend this with the personalised weight tier
// from 5.1d (currently displayed as a placeholder summary).

import { Component, computed, inject } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { PersonaService } from '../../../core/persona/persona.service';
import { PERSONAS, PersonaId } from '../../../core/persona/persona.types';
import { InboxService } from '../inbox/inbox.service';

@Component({
  standalone: true,
  imports: [DecimalPipe],
  template: `
    <div class="space-y-8 max-w-3xl">
      <header>
        <h1 class="text-3xl font-semibold text-white">Operator Preferences</h1>
        <p class="text-slate-300 mt-1">Pin your persona, review your inferred role, and inspect the activity that drives the inference.</p>
      </header>

      <section class="rounded-xl border border-white/5 bg-white/[0.03] p-5 space-y-4">
        <div class="flex items-center justify-between">
          <h2 class="text-sm font-semibold uppercase tracking-wider text-slate-400">Persona pin</h2>
          <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full text-white font-semibold bg-gradient-to-r {{ active().accentClasses }}">
            current · {{ active().label }}
          </span>
        </div>
        <p class="text-xs text-slate-400">{{ pinNote() }}</p>
        <div class="grid grid-cols-2 sm:grid-cols-3 gap-2">
          @for (p of personas; track p.id) {
            <button type="button"
              (click)="pin(p.id)"
              class="text-left px-3 py-2.5 rounded-lg border transition-colors"
              [class.border-white\\/10]="active().id !== p.id"
              [class.bg-white\\/5]="active().id !== p.id"
              [class.hover\\:bg-white\\/10]="active().id !== p.id"
              [class.border-cyan-400\\/40]="active().id === p.id"
              [class.bg-cyan-500\\/10]="active().id === p.id"
            >
              <div class="text-sm font-semibold text-white">{{ p.label }}</div>
              <div class="text-[11px] text-slate-400 mt-0.5 leading-snug">{{ p.tagline }}</div>
            </button>
          }
        </div>
      </section>

      <section class="rounded-xl border border-white/5 bg-white/[0.03] p-5 space-y-3">
        <h2 class="text-sm font-semibold uppercase tracking-wider text-slate-400">7-day activity snapshot</h2>
        <p class="text-xs text-slate-400">Inference uses a {{ activity().windowDays }}-day rolling bucket of route visits.</p>
        <ul class="space-y-2 mt-2">
          @for (b of buckets(); track b.id) {
            <li>
              <div class="flex items-center justify-between text-xs mb-1">
                <span class="text-slate-300 capitalize">{{ b.id }}</span>
                <span class="font-mono text-slate-400">{{ b.count }}</span>
              </div>
              <div class="h-1.5 rounded-full bg-white/5 overflow-hidden">
                <div class="h-full bg-gradient-to-r from-cyan-400 to-fuchsia-500"
                  [style.width.%]="b.pct"></div>
              </div>
            </li>
          }
        </ul>
      </section>

      <section class="rounded-xl border border-white/5 bg-white/[0.03] p-5 space-y-3">
        <div class="flex items-center gap-2">
          <h2 class="text-sm font-semibold uppercase tracking-wider text-slate-400">Personalised weight tier (5.1d)</h2>
          <span class="ml-auto text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full text-slate-200 font-semibold"
            [class.bg-slate-700]="inboxTier().id === 'cold'"
            [class.bg-amber-500\\/30]="inboxTier().id === 'shaping'"
            [class.bg-emerald-500\\/30]="inboxTier().id === 'engaged'">
            {{ inboxTier().label }}
          </span>
        </div>
        <p class="text-xs text-slate-400 leading-relaxed">
          {{ inboxTier().note }} The overlay is local-only (§I-2) until <span class="font-mono text-slate-200">RenderActionOutcomeEntity.OperatorId</span>
          is wired for write-through; the schema column is already parked.
        </p>
        @if (engineDeltas().length) {
          <ul class="text-[11px] space-y-1 pt-2 border-t border-white/5">
            @for (d of engineDeltas(); track d.engine) {
              <li class="flex items-center gap-2">
                <span class="font-mono text-slate-200 w-40 truncate">{{ d.engine }}</span>
                <span class="tabular-nums text-emerald-300">▲ {{ d.up }}</span>
                <span class="tabular-nums text-rose-300">▼ {{ d.down }}</span>
                <span class="ml-auto tabular-nums text-slate-300">bias {{ d.bias | number:'1.2-2' }}</span>
              </li>
            }
          </ul>
        }
        <p class="text-[10px] text-slate-500 italic">
          Vote on Inbox rows to shape this overlay. {{ totalSampled() | number }} votes recorded so far.
        </p>
      </section>
    </div>
  `,
})
export class OperatorPreferencesComponent {
  private readonly svc = inject(PersonaService);
  private readonly inbox = inject(InboxService);
  protected readonly personas = PERSONAS.filter(p => p.id !== 'unassigned');
  protected readonly active = computed(() => this.svc.descriptor());
  protected readonly activity = computed(() => this.svc.activitySnapshot());
  protected readonly inboxTier = this.inbox.tier;
  protected readonly engineDeltas = this.inbox.engineDeltas;
  protected readonly totalSampled = this.inbox.totalSampled;
  protected readonly pinNote = computed(() => {
    const o = this.svc.overridden();
    if (o) return 'Persona is operator-pinned. Pick "Unassigned" to re-enter inference mode.';
    return 'Inference is in charge — pick a persona below to pin it explicitly.';
  });
  protected readonly buckets = computed(() => {
    const a = this.activity();
    const max = Math.max(a.creator, a.operator, a.analyst, a.auditor, 1);
    return [
      { id: 'creator',  count: a.creator,  pct: (a.creator  / max) * 100 },
      { id: 'operator', count: a.operator, pct: (a.operator / max) * 100 },
      { id: 'analyst',  count: a.analyst,  pct: (a.analyst  / max) * 100 },
      { id: 'auditor',  count: a.auditor,  pct: (a.auditor  / max) * 100 },
    ];
  });

  protected pin(id: PersonaId): void {
    if (this.active().id === id) {
      // Toggle off — return to inference mode.
      this.svc.setOverride('unassigned');
    } else {
      this.svc.setOverride(id);
    }
  }
}
