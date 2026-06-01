// BNOS Phase J-4 — Savings Prism (analyst surface).
//
// Hero number + per-intent decomposition + top-reused fingerprint table.
// The "prism" framing: a single white-light total is split into its
// constituent intent colours, so the analyst can immediately see where
// today's savings actually came from.

import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RenderSavingsSummary, SavingsByIntent, SavingsTopReused } from './atlas.service';

const HUES = [
  'rgb(248 113 113)', 'rgb(251 146 60)', 'rgb(250 204 21)',
  'rgb(74 222 128)',  'rgb(56 189 248)', 'rgb(168 85 247)',
  'rgb(244 114 182)', 'rgb(34 211 238)',
];

interface IntentBar {
  readonly entry: SavingsByIntent;
  readonly hue:   string;
  readonly pct:   number;        // 0..1 width
  readonly avg:   number;        // ms per hit
}

@Component({
  standalone: true,
  selector: 'bnos-savings-prism',
  imports: [DatePipe, DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rounded-2xl border border-white/10 bg-slate-900/60 p-5 space-y-4">
      <header class="flex items-center gap-2">
        <h3 class="text-sm font-semibold text-white">Savings Prism</h3>
        <span class="ml-auto text-[11px] text-slate-400">
          @if (data(); as d) { computed {{ d.computedAtUtc | date:'HH:mm:ss' }} }
        </span>
      </header>

      @if (!data(); as d) {
        <p class="text-[11px] text-slate-500 italic">No savings telemetry yet.</p>
      } @else {
        <div class="space-y-1">
          <div class="text-[11px] uppercase tracking-wider text-slate-400">Total wall-clock saved</div>
          <div class="text-3xl font-semibold bg-gradient-to-r from-emerald-300 via-sky-300 to-violet-400 bg-clip-text text-transparent">
            {{ data()!.estimatedTotalSavingsHumanReadable }}
          </div>
          <div class="text-[11px] text-slate-500">
            {{ data()!.totalHits | number }} hits across {{ data()!.totalEntries | number }} cached fingerprints
          </div>
        </div>

        @if (bars().length) {
          <div class="space-y-2 pt-2 border-t border-white/5">
            <div class="text-[11px] uppercase tracking-wider text-slate-400">By intent — sorted by savings</div>
            @for (b of bars(); track b.entry.intent) {
              <div>
                <div class="flex items-baseline gap-2 text-[11px]">
                  <span class="inline-block w-2 h-2 rounded-full" [style.background-color]="b.hue"></span>
                  <span class="text-slate-200 font-medium">{{ b.entry.intent }}</span>
                  <span class="ml-auto tabular-nums text-slate-400">
                    {{ b.entry.totalSavingsMs | number }}ms · {{ b.entry.totalHits | number }} hits · ø {{ b.avg | number:'1.0-0' }}ms/hit
                  </span>
                </div>
                <div class="mt-1 h-1.5 rounded-full bg-white/5 overflow-hidden">
                  <div class="h-full rounded-full" [style.width.%]="b.pct * 100" [style.background-color]="b.hue"></div>
                </div>
              </div>
            }
          </div>
        }

        @if (data()!.topReused.length) {
          <details class="pt-2 border-t border-white/5">
            <summary class="text-[11px] uppercase tracking-wider text-slate-400 cursor-pointer hover:text-slate-200">
              Top reused fingerprints ({{ data()!.topReused.length | number }})
            </summary>
            <ul class="mt-2 space-y-1 text-[10px]">
              @for (r of topReused(); track r.fingerprint) {
                <li class="flex items-center gap-2">
                  <code class="text-amber-200/80">{{ r.fingerprint.slice(0, 12) }}…</code>
                  <span class="text-slate-400">{{ r.hitCount | number }} hits</span>
                  <span class="ml-auto tabular-nums text-slate-500">
                    {{ r.estimatedSavingsMs | number }}ms · {{ r.lastHitUtc | date:'short' }}
                  </span>
                </li>
              }
            </ul>
          </details>
        }
      }
    </article>
  `,
})
export class SavingsPrismComponent {
  readonly data = input<RenderSavingsSummary | null>(null);

  protected readonly bars = computed<readonly IntentBar[]>(() => {
    const d = this.data();
    if (!d) return [];
    const max = Math.max(1, ...d.byIntent.map(e => e.totalSavingsMs));
    return [...d.byIntent]
      .sort((a, b) => b.totalSavingsMs - a.totalSavingsMs)
      .slice(0, 8)
      .map((entry, i) => ({
        entry,
        hue: HUES[i % HUES.length],
        pct: entry.totalSavingsMs / max,
        avg: entry.totalHits > 0 ? entry.totalSavingsMs / entry.totalHits : 0,
      }));
  });

  protected readonly topReused = computed<readonly SavingsTopReused[]>(
    () => this.data()?.topReused?.slice(0, 8) ?? []
  );
}
