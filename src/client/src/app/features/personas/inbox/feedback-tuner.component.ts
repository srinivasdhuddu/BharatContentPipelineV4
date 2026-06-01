// BNOS Phase J-5 — Feedback Tuner (BENCHMARK).
//
// The closed-loop visualizer for the operator preference overlay.
//
// Why it's a benchmark: most "preferences" UIs ask the operator to type
// numbers into a settings panel. Feedback Tuner shows, in real time, the
// curve from raw votes -> per-engine bias deltas via a tanh squash, and
// makes the squash itself visible: the operator can SEE that the first
// few votes have outsize effect and that further votes flatten — which is
// exactly the 5.1d sample-size discount baked into the math.
//
// Layout:
//   1. A horizontal divergence chart per engine: base bar + delta arrow.
//   2. A tiny tanh curve with a moving dot per engine, so the squash is
//      legible at a glance.
//   3. A cold/shaping/engaged tier ribbon driven by sample count.
//
// All math is deterministic and rebuildable from the vote ledger.

import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { InboxService } from './inbox.service';

const ENGINE_HUE: Readonly<Record<string, string>> = {
  'ffmpeg-cinematic': 'rgb(56 189 248)',
  'shotstack':        'rgb(74 222 128)',
  'blender-worker':   'rgb(251 146 60)',
};

interface CurvePoint { readonly x: number; readonly y: number; }

const CURVE_W = 180;
const CURVE_H = 60;

function buildTanhPath(): string {
  const pts: CurvePoint[] = [];
  for (let i = 0; i <= 40; i++) {
    const t = -10 + (20 * i) / 40;            // -10..+10 votes
    const y = Math.tanh(t / 4);               // -1..+1
    pts.push({
      x: ((t + 10) / 20) * CURVE_W,
      y: CURVE_H / 2 - y * (CURVE_H / 2 - 4),
    });
  }
  return pts.map((p, i) => `${i === 0 ? 'M' : 'L'} ${p.x.toFixed(1)} ${p.y.toFixed(1)}`).join(' ');
}

const TANH_PATH = buildTanhPath();

@Component({
  standalone: true,
  selector: 'bnos-feedback-tuner',
  imports: [DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rounded-2xl border border-white/10 bg-slate-900/60 p-5 space-y-4">
      <header class="flex items-center gap-2">
        <span class="text-[10px] uppercase tracking-[0.2em] px-2 py-0.5 rounded-full text-white font-bold bg-gradient-to-r from-cyan-400 via-sky-400 to-fuchsia-500">
          Benchmark
        </span>
        <h3 class="text-sm font-semibold text-white">Feedback Tuner</h3>
        <span class="ml-auto text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full text-slate-200 font-semibold"
          [class.bg-slate-700]="tier().id === 'cold'"
          [class.bg-amber-500\\/30]="tier().id === 'shaping'"
          [class.bg-emerald-500\\/30]="tier().id === 'engaged'">
          tier · {{ tier().label }}
        </span>
      </header>

      <p class="text-[11px] text-slate-400 leading-relaxed">
        Per-engine bias = <span class="font-mono text-slate-200">tanh((up − down) / 4)</span>. The first few
        votes shift the bar fast; later votes flatten. {{ totalSampled() | number }} votes recorded · {{ tier().note }}
      </p>

      <div class="space-y-3">
        @for (d of deltas(); track d.engine) {
          <div class="space-y-1">
            <div class="flex items-baseline gap-2 text-[11px]">
              <span class="inline-block w-2 h-2 rounded-full" [style.background-color]="hue(d.engine)"></span>
              <span class="text-slate-200 font-medium">{{ d.engine }}</span>
              <span class="ml-auto tabular-nums text-slate-400">
                <span class="text-emerald-300">▲ {{ d.up }}</span>
                <span class="mx-1">·</span>
                <span class="text-rose-300">▼ {{ d.down }}</span>
                <span class="mx-2 text-slate-500">|</span>
                bias <span class="text-slate-200 font-semibold">{{ d.bias | number:'1.2-2' }}</span>
              </span>
            </div>
            <div class="relative h-3 rounded-full bg-white/[0.05] border border-white/10 overflow-hidden">
              <div class="absolute inset-y-0 left-1/2 w-px bg-white/30"></div>
              @if (d.bias >= 0) {
                <div class="absolute inset-y-0 rounded-r-full"
                  [style.left.%]="50"
                  [style.width.%]="d.bias * 50"
                  [style.background-color]="hue(d.engine)"
                  [style.opacity]="0.85"></div>
              } @else {
                <div class="absolute inset-y-0 rounded-l-full"
                  [style.right.%]="50"
                  [style.width.%]="-d.bias * 50"
                  [style.background-color]="hue(d.engine)"
                  [style.opacity]="0.85"></div>
              }
            </div>
          </div>
        }
      </div>

      <div class="pt-2 border-t border-white/5 flex flex-col md:flex-row md:items-center gap-3">
        <div class="text-[10px] uppercase tracking-wider text-slate-400">tanh squash · why early votes matter more</div>
        <svg [attr.viewBox]="'0 0 ' + CURVE_W + ' ' + CURVE_H" class="w-full md:w-[180px] h-[60px]">
          <line [attr.x1]="0" [attr.x2]="CURVE_W" [attr.y1]="CURVE_H / 2" [attr.y2]="CURVE_H / 2"
            stroke="rgb(148 163 184 / 0.25)" stroke-width="0.6" stroke-dasharray="2 2"/>
          <line [attr.x1]="CURVE_W / 2" [attr.x2]="CURVE_W / 2" [attr.y1]="0" [attr.y2]="CURVE_H"
            stroke="rgb(148 163 184 / 0.25)" stroke-width="0.6" stroke-dasharray="2 2"/>
          <path [attr.d]="TANH_PATH" fill="none" stroke="rgb(226 232 240 / 0.55)" stroke-width="1.2"/>
          @for (d of deltas(); track d.engine) {
            <circle [attr.cx]="dotX(d.net)" [attr.cy]="dotY(d.bias)" r="3.5"
              [attr.fill]="hue(d.engine)" stroke="white" stroke-width="0.8"/>
          }
        </svg>
      </div>
    </article>
  `,
})
export class FeedbackTunerComponent {
  private readonly svc = inject(InboxService);

  protected readonly deltas = this.svc.engineDeltas;
  protected readonly tier = this.svc.tier;
  protected readonly totalSampled = this.svc.totalSampled;

  protected readonly TANH_PATH = TANH_PATH;
  protected readonly CURVE_W = CURVE_W;
  protected readonly CURVE_H = CURVE_H;

  protected hue(engine: string): string {
    return ENGINE_HUE[engine] ?? 'rgb(148 163 184)';
  }

  protected dotX(net: number): number {
    const clamped = Math.max(-10, Math.min(10, net));
    return ((clamped + 10) / 20) * CURVE_W;
  }

  protected dotY(bias: number): number {
    return CURVE_H / 2 - bias * (CURVE_H / 2 - 4);
  }
}
