// BNOS Phase J-4 — Reason Constellation (BENCHMARK).
//
// A polar visualization of failure reasons that shows BOTH share and
// absolute count on the same plot. Most dashboards force you to pick:
// pie chart hides absolute size; bar chart hides share. The Constellation
// encodes:
//
//   • angular span    = reason's share of total failures
//   • radial distance = log-scaled absolute count
//   • dot size        = absolute count
//
// Two scopes side-by-side: all-time and the rolling window. If a sector
// grows from left to right, that reason is getting worse this hour.

import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { ReasonsDiagnostics, ReasonsScope, ReasonCount } from './atlas.service';

interface PlottedReason {
  readonly reason: string;
  readonly count: number;
  readonly share: number;
  readonly r:     number;
  readonly x:     number;
  readonly y:     number;
  readonly hue:   string;
  readonly arcPath: string;
  readonly dotR:   number;
}

const RING_R = 80;
const HUES = [
  'rgb(248 113 113)', 'rgb(251 146 60)', 'rgb(250 204 21)',
  'rgb(74 222 128)',  'rgb(56 189 248)', 'rgb(168 85 247)',
  'rgb(244 114 182)', 'rgb(34 211 238)', 'rgb(132 204 22)',
];

function plotScope(scope: ReasonsScope | undefined | null): readonly PlottedReason[] {
  if (!scope) return [];
  const total = scope.totalFailures || scope.topReasons.reduce((s, r) => s + r.count, 0);
  if (total <= 0) return [];
  const maxCount = Math.max(1, ...scope.topReasons.map(r => r.count));
  let cursor = -Math.PI / 2;
  return scope.topReasons.slice(0, 9).map((r: ReasonCount, i: number) => {
    const span = (r.share || r.count / total) * Math.PI * 2;
    const angle = cursor + span / 2;
    const a0 = cursor;
    const a1 = cursor + span;
    cursor = a1;
    const norm = Math.log(1 + r.count) / Math.max(Math.log(1 + maxCount), 0.0001);
    const radius = (0.30 + 0.70 * norm) * RING_R;
    const x = Math.cos(angle) * radius;
    const y = Math.sin(angle) * radius;
    const hue = HUES[i % HUES.length];
    const ringR = RING_R + 6;
    const lx0 = Math.cos(a0) * ringR;
    const ly0 = Math.sin(a0) * ringR;
    const lx1 = Math.cos(a1) * ringR;
    const ly1 = Math.sin(a1) * ringR;
    const large = span > Math.PI ? 1 : 0;
    const arcPath = `M ${lx0.toFixed(2)} ${ly0.toFixed(2)} A ${ringR} ${ringR} 0 ${large} 1 ${lx1.toFixed(2)} ${ly1.toFixed(2)}`;
    const dotR = 3 + Math.sqrt(r.count) / 4;
    return { reason: r.reason, count: r.count, share: r.share || r.count / total,
      r: radius, x, y, hue, arcPath, dotR };
  });
}

interface ScopePlot {
  readonly label: string;
  readonly total: number;
  readonly plot: readonly PlottedReason[];
}

@Component({
  standalone: true,
  selector: 'bnos-reason-constellation',
  imports: [DecimalPipe, PercentPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rounded-2xl border border-white/10 bg-slate-900/60 p-5 space-y-4">
      <header class="flex items-center gap-2">
        <span class="text-[10px] uppercase tracking-[0.2em] px-2 py-0.5 rounded-full text-white font-bold bg-gradient-to-r from-rose-400 via-amber-300 to-emerald-300">
          Benchmark
        </span>
        <h3 class="text-sm font-semibold text-white">Reason Constellation</h3>
      </header>

      <p class="text-[11px] text-slate-400 leading-relaxed">
        Both scopes on one canvas: all-time on the left, rolling window on the right. Sector arc length is
        share of failures; dot distance from center is log-scaled absolute count. If a sector grows from
        left to right, that reason is getting worse this hour.
      </p>

      <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
        @for (scope of scopes(); track scope.label) {
          <div class="flex flex-col items-center gap-2">
            <span class="text-[10px] uppercase tracking-wider text-slate-400">
              {{ scope.label }} · {{ scope.total | number }} failures
            </span>
            @if (!scope.plot.length) {
              <p class="text-[11px] text-slate-500 italic py-12">No failures recorded — green flag.</p>
            } @else {
              <svg viewBox="-110 -110 220 220" class="w-full max-w-[220px] h-auto">
                <circle cx="0" cy="0" r="80" fill="none" stroke="rgb(148 163 184 / 0.20)" stroke-width="0.6"/>
                <circle cx="0" cy="0" r="56" fill="none" stroke="rgb(148 163 184 / 0.12)" stroke-width="0.4" stroke-dasharray="2 3"/>
                <circle cx="0" cy="0" r="32" fill="none" stroke="rgb(148 163 184 / 0.10)" stroke-width="0.4" stroke-dasharray="2 3"/>

                @for (p of scope.plot; track p.reason) {
                  <path [attr.d]="p.arcPath" [attr.stroke]="p.hue" stroke-width="6" stroke-linecap="butt" fill="none" stroke-opacity="0.85"/>
                }

                @for (p of scope.plot; track p.reason) {
                  <circle [attr.cx]="p.x" [attr.cy]="p.y" [attr.r]="p.dotR"
                    [attr.fill]="p.hue" stroke="white" stroke-width="0.8" fill-opacity="0.85"/>
                }
                <circle cx="0" cy="0" r="2" fill="rgb(226 232 240)"/>
              </svg>
              <ul class="w-full space-y-1 text-[10px]">
                @for (p of scope.plot.slice(0, 5); track p.reason) {
                  <li class="flex items-center gap-2">
                    <span class="inline-block w-2 h-2 rounded-full" [style.background-color]="p.hue"></span>
                    <span class="truncate text-slate-300">{{ p.reason }}</span>
                    <span class="ml-auto tabular-nums text-slate-400">{{ p.count | number }} · {{ p.share | percent:'1.0-1' }}</span>
                  </li>
                }
              </ul>
            }
          </div>
        }
      </div>
    </article>
  `,
})
export class ReasonConstellationComponent {
  readonly data = input<ReasonsDiagnostics | null>(null);

  protected readonly scopes = computed<readonly ScopePlot[]>(() => {
    const d = this.data();
    return [
      { label: 'all time', total: d?.allTime?.totalFailures ?? 0, plot: plotScope(d?.allTime) },
      { label: 'window',   total: d?.window?.totalFailures  ?? 0, plot: plotScope(d?.window)  },
    ];
  });
}
