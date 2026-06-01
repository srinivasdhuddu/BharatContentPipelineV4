// BNOS Phase J-3 — Story Compass (BENCHMARK).
//
// What this is: a six-axis polar visualization that converts the creator's
// narrative intuition into a measurable, auditable shape. The polygon you
// see is the projection of the StudioCompassReading onto the unit hexagon;
// the faded halo is the signature pose of the currently chosen intent
// lens (from /api/cognitive/intents). The numeric "Intensity" readout is
// the L2 magnitude of the reading vector — a single number a creator can
// compare across drafts and channels.
//
// Why a benchmark: no other content-pipeline UI exposes axis-level
// narrative control with a deterministic projection back onto the engine
// roster. Each handle drag is recorded locally (§I-3 honoured) and the
// shape feeds every downstream card on the Studio page.

import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { StudioService, CompassAxis } from './studio.service';

interface AxisDef {
  readonly key: CompassAxis;
  readonly angle: number;       // degrees, 0 = right, 90 = up (math convention)
  readonly positiveLabel: string;
  readonly negativeLabel: string;
  readonly hue: string;
}

// Six axes evenly spaced around the circle (60° apart). Order chosen so
// that "energetic / emotional / complex" cluster on the upper half — the
// universal "intense" zone — making the polygon visually skew up when the
// creator dials toward thrillers and skew down for explainers.
const AXES: readonly AxisDef[] = [
  { key: 'pace',     angle:  90, positiveLabel: 'energetic',     negativeLabel: 'calm',          hue: 'rgb(248 113 113)' /* rose-400 */ },
  { key: 'tone',     angle:  30, positiveLabel: 'emotional',     negativeLabel: 'factual',       hue: 'rgb(251 146 60)'  /* orange-400 */ },
  { key: 'depth',    angle: 330, positiveLabel: 'complex',       negativeLabel: 'simple',        hue: 'rgb(250 204 21)'  /* yellow-400 */ },
  { key: 'duration', angle: 270, positiveLabel: 'long-form',     negativeLabel: 'short-form',    hue: 'rgb(74 222 128)'  /* green-400 */ },
  { key: 'breadth',  angle: 210, positiveLabel: 'broad-appeal',  negativeLabel: 'niche',         hue: 'rgb(96 165 250)'  /* blue-400 */ },
  { key: 'mode',     angle: 150, positiveLabel: 'entertaining',  negativeLabel: 'educational',   hue: 'rgb(192 132 252)' /* purple-400 */ },
];

// Intent → signature compass pose. These are the canonical narrative
// shapes per IntentCatalog in CognitivePlanController.cs — encoded once
// here so the halo is meaningful even before the backend ships a
// dedicated intent-pose endpoint. Values are intentionally rough — the
// halo communicates DIRECTION not precision.
const INTENT_POSES: Readonly<Record<string, Partial<Record<CompassAxis, number>>>> = {
  SlideshowFast:    { pace: -0.4, tone: -0.2, depth: -0.6, duration: -0.7, breadth:  0.3, mode: -0.3 },
  Parallax2_5D:    { pace:  0.3, tone:  0.5, depth:  0.3, duration:  0.2, breadth:  0.2, mode:  0.4 },
  Premium3D:        { pace:  0.6, tone:  0.5, depth:  0.7, duration:  0.4, breadth:  0.0, mode:  0.6 },
  HybridCinematic:  { pace:  0.4, tone:  0.4, depth:  0.5, duration:  0.3, breadth:  0.3, mode:  0.5 },
  KidsAnimated:     { pace:  0.6, tone:  0.4, depth: -0.3, duration: -0.2, breadth:  0.5, mode:  0.8 },
  SpiritualCalm:    { pace: -0.7, tone:  0.6, depth:  0.2, duration:  0.4, breadth: -0.2, mode: -0.5 },
  MythologicalEpic: { pace:  0.5, tone:  0.7, depth:  0.6, duration:  0.7, breadth:  0.1, mode:  0.2 },
  NewsExplainer:    { pace:  0.1, tone: -0.7, depth: -0.2, duration: -0.3, breadth:  0.5, mode: -0.7 },
};

const RING_RADIUS = 100;       // SVG units
const TICK_RADII = [25, 50, 75, 100];

interface AxisRender {
  readonly key: CompassAxis;
  readonly hue: string;
  readonly endX: number;
  readonly endY: number;
  readonly labelX: number;
  readonly labelY: number;
  readonly negLabelX: number;
  readonly negLabelY: number;
  readonly posText: string;
  readonly negText: string;
  readonly value: number;
  readonly handleX: number;
  readonly handleY: number;
}

@Component({
  standalone: true,
  selector: 'bnos-story-compass',
  imports: [DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rounded-2xl border border-white/10 bg-gradient-to-br from-slate-900/80 to-slate-950/80 p-5 space-y-4">
      <header class="flex items-center gap-2">
        <span class="text-[10px] uppercase tracking-[0.2em] px-2 py-0.5 rounded-full text-white font-bold bg-gradient-to-r from-amber-300 via-fuchsia-400 to-violet-500">
          Benchmark
        </span>
        <h3 class="text-sm font-semibold text-white">Story Compass</h3>
        <span class="ml-auto text-[11px] text-slate-400">intensity {{ intensity() | number:'1.2-2' }}</span>
      </header>

      <p class="text-[11px] text-slate-400 leading-relaxed">
        Six-axis narrative shape. The bright polygon is your current dial; the faded halo is the
        signature pose of the chosen intent lens. Drag any handle below to reshape the story.
      </p>

      <div class="flex flex-col xl:flex-row gap-4 items-start">
        <!-- The compass itself -->
        <div class="w-full xl:w-1/2 flex justify-center">
          <svg viewBox="-130 -130 260 260" class="w-full max-w-[340px] h-auto select-none">
            <!-- concentric tick rings -->
            @for (r of tickRadii; track r) {
              <circle cx="0" cy="0" [attr.r]="r"
                fill="none" stroke="rgb(148 163 184 / 0.15)" stroke-width="0.6"
                [attr.stroke-dasharray]="r === ringRadius ? '' : '2 3'"/>
            }
            <!-- outer ring accent -->
            <circle cx="0" cy="0" [attr.r]="ringRadius"
              fill="none" stroke="url(#bnosCompassRing)" stroke-width="1.4"/>

            <!-- axis lines + labels -->
            @for (a of axes(); track a.key) {
              <g>
                <line x1="0" y1="0" [attr.x2]="a.endX" [attr.y2]="a.endY"
                  stroke="rgb(148 163 184 / 0.35)" stroke-width="0.8"/>
                <text [attr.x]="a.labelX" [attr.y]="a.labelY"
                  text-anchor="middle" dominant-baseline="middle"
                  font-size="9" font-weight="600" [attr.fill]="a.hue"
                  style="font-family: ui-sans-serif, system-ui;">
                  {{ a.posText }}
                </text>
                <text [attr.x]="a.negLabelX" [attr.y]="a.negLabelY"
                  text-anchor="middle" dominant-baseline="middle"
                  font-size="7.5" fill="rgb(100 116 139)"
                  style="font-family: ui-sans-serif, system-ui;">
                  {{ a.negText }}
                </text>
              </g>
            }

            <!-- intent halo (faded polygon) -->
            <polygon [attr.points]="intentPolygon()"
              fill="rgb(168 85 247 / 0.10)" stroke="rgb(168 85 247 / 0.45)"
              stroke-width="1" stroke-dasharray="3 3"/>

            <!-- creator's current shape (bright polygon) -->
            <polygon [attr.points]="currentPolygon()"
              fill="url(#bnosCompassFill)" stroke="rgb(251 191 36)"
              stroke-width="1.6"/>

            <!-- handle dots on each axis -->
            @for (a of axes(); track a.key) {
              <circle [attr.cx]="a.handleX" [attr.cy]="a.handleY" r="3.2"
                [attr.fill]="a.hue" stroke="white" stroke-width="0.8"/>
            }

            <!-- center pin -->
            <circle cx="0" cy="0" r="2" fill="rgb(251 191 36)"/>

            <defs>
              <linearGradient id="bnosCompassRing" x1="0" y1="0" x2="1" y2="1">
                <stop offset="0%"  stop-color="rgb(252 211 77)"/>
                <stop offset="50%" stop-color="rgb(232 121 249)"/>
                <stop offset="100%" stop-color="rgb(139 92 246)"/>
              </linearGradient>
              <radialGradient id="bnosCompassFill" cx="0.5" cy="0.5" r="0.6">
                <stop offset="0%"   stop-color="rgb(252 211 77 / 0.40)"/>
                <stop offset="100%" stop-color="rgb(252 211 77 / 0.10)"/>
              </radialGradient>
            </defs>
          </svg>
        </div>

        <!-- sliders bound to studio.setAxis -->
        <div class="w-full xl:w-1/2 space-y-3">
          @for (a of axes(); track a.key) {
            <label class="block">
              <div class="flex items-baseline justify-between text-[10px] uppercase tracking-wider mb-1">
                <span [style.color]="a.hue">{{ a.negText }} ↔ {{ a.posText }}</span>
                <span class="text-slate-500 tabular-nums">{{ a.value | number:'1.2-2' }}</span>
              </div>
              <input type="range" min="-1" max="1" step="0.05"
                [value]="a.value"
                (input)="onSlide(a.key, $event)"
                [attr.aria-label]="a.posText"
                class="w-full accent-amber-400"/>
            </label>
          }
        </div>
      </div>
    </article>
  `,
})
export class StoryCompassComponent {
  protected readonly studio = inject(StudioService);
  protected readonly ringRadius = RING_RADIUS;
  protected readonly tickRadii = TICK_RADII;

  protected readonly axes = computed<readonly AxisRender[]>(() => {
    const reading = this.studio.compass() as unknown as Record<string, unknown>;
    return AXES.map(a => {
      const rad = (a.angle * Math.PI) / 180;
      const cx = Math.cos(rad);
      const cy = -Math.sin(rad); // SVG y grows downward
      const value = this.clamp(reading[a.key] as number);
      const handleScale = (value + 1) / 2; // [-1,1] → [0,1]
      return {
        key: a.key,
        hue: a.hue,
        endX: cx * RING_RADIUS,
        endY: cy * RING_RADIUS,
        labelX: cx * (RING_RADIUS + 18),
        labelY: cy * (RING_RADIUS + 18),
        negLabelX: -cx * (RING_RADIUS + 18),
        negLabelY: -cy * (RING_RADIUS + 18),
        posText: a.positiveLabel,
        negText: a.negativeLabel,
        value,
        handleX: cx * RING_RADIUS * handleScale,
        handleY: cy * RING_RADIUS * handleScale,
      };
    });
  });

  protected readonly currentPolygon = computed(() =>
    this.axes().map(a => `${a.handleX.toFixed(2)},${a.handleY.toFixed(2)}`).join(' ')
  );

  protected readonly intentPolygon = computed(() => {
    const intentId = this.studio.compass().intentId;
    const pose = INTENT_POSES[intentId] ?? {};
    return AXES.map(a => {
      const rad = (a.angle * Math.PI) / 180;
      const cx = Math.cos(rad);
      const cy = -Math.sin(rad);
      const value = this.clamp(pose[a.key] ?? 0);
      const scale = (value + 1) / 2;
      return `${(cx * RING_RADIUS * scale).toFixed(2)},${(cy * RING_RADIUS * scale).toFixed(2)}`;
    }).join(' ');
  });

  protected readonly intensity = computed(() => {
    const r = this.studio.compass();
    const v = [r.pace, r.tone, r.depth, r.breadth, r.mode, r.duration];
    const sumSq = v.reduce((s, x) => s + x * x, 0);
    return Math.sqrt(sumSq / v.length); // RMS — bounded in [0, 1]
  });

  protected onSlide(axis: CompassAxis, ev: Event): void {
    const target = ev.target as HTMLInputElement | null;
    if (!target) return;
    const next = Number(target.value);
    if (Number.isFinite(next)) this.studio.setAxis(axis, next);
  }

  private clamp(n: unknown): number {
    const v = typeof n === 'number' ? n : 0;
    return Math.max(-1, Math.min(1, v));
  }
}
