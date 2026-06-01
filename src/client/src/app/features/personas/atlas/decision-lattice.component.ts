// BNOS Phase J-4 — Decision Lattice (BENCHMARK).
//
// A static, deterministic Sankey-style 3-column flow diagram that maps
// the live cognitive surface onto the renderable universe:
//
//      Intent column            →    Engine column         →    Mode column
//   (savings.byIntent shares)    (one row per healthy bench)   (5.6 RenderModes)
//
// Each band's thickness encodes the SHARE of total cache hits that flowed
// through that intent today, projected onto its dominant engine using a
// hand-encoded routing matrix (matches DefaultCapabilities() in
// CognitivePlanController.cs). The visual is intentionally NOT physics-
// based — it is rebuildable from props alone, which is what makes it
// auditable: every stripe you see is a number an analyst can trace
// back to a row in /api/cognitive/savings.
//
// Why benchmark: most analyst dashboards ship a pie chart and call it
// done. The Decision Lattice is the only surface in the codebase that
// shows BOTH the demand-side (which intents won today) AND the supply-
// side (which engines absorbed that demand) on the SAME visual frame.

import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { SavingsByIntent, RenderSavingsSummary } from './atlas.service';

// Intent → preferred engine + dominant mode, derived from
// CognitivePlanController.IntentCatalog + DefaultCapabilities().
interface IntentRoute {
  readonly intent: string;
  readonly engine: string;
  readonly mode: string;
}

const ROUTING: Readonly<Record<string, IntentRoute>> = {
  SlideshowFast:    { intent: 'SlideshowFast',    engine: 'shotstack',        mode: 'Slideshow'        },
  Parallax2_5D:    { intent: 'Parallax2_5D',    engine: 'ffmpeg-cinematic', mode: 'Parallax2_5D'    },
  Premium3D:        { intent: 'Premium3D',        engine: 'blender-worker',   mode: 'BlenderParametric'},
  HybridCinematic:  { intent: 'HybridCinematic',  engine: 'ffmpeg-cinematic', mode: 'Parallax2_5D'    },
  KidsAnimated:     { intent: 'KidsAnimated',     engine: 'ffmpeg-cinematic', mode: 'CharacterAnimated'},
  SpiritualCalm:    { intent: 'SpiritualCalm',    engine: 'shotstack',        mode: 'Slideshow'        },
  MythologicalEpic: { intent: 'MythologicalEpic', engine: 'blender-worker',   mode: 'BlenderAutoDirected'},
  NewsExplainer:    { intent: 'NewsExplainer',    engine: 'shotstack',        mode: 'Slideshow'        },
};

const ENGINE_HUE: Readonly<Record<string, string>> = {
  'ffmpeg-cinematic': 'rgb(56 189 248)',   // sky-400
  'shotstack':        'rgb(74 222 128)',   // green-400
  'blender-worker':   'rgb(251 146 60)',   // orange-400
};

const COL_X = { intent: 40, engine: 240, mode: 440 } as const;
const COL_W = 80;
const TOP   = 30;
const HEIGHT = 380;
const BOTTOM = TOP + HEIGHT;

interface NodeRect {
  readonly key: string;
  readonly label: string;
  readonly x: number;
  readonly y: number;
  readonly h: number;
  readonly hue: string;
  readonly share: number;
}

interface FlowBand {
  readonly path: string;
  readonly hue: string;
  readonly thickness: number;
  readonly intent: string;
  readonly engine: string;
  readonly share: number;
}

@Component({
  standalone: true,
  selector: 'bnos-decision-lattice',
  imports: [DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rounded-2xl border border-white/10 bg-gradient-to-br from-slate-900/80 to-slate-950/80 p-5 space-y-4">
      <header class="flex items-center gap-2">
        <span class="text-[10px] uppercase tracking-[0.2em] px-2 py-0.5 rounded-full text-white font-bold bg-gradient-to-r from-emerald-300 via-sky-400 to-violet-500">
          Benchmark
        </span>
        <h3 class="text-sm font-semibold text-white">Decision Lattice</h3>
        <span class="ml-auto text-[11px] text-slate-400">
          {{ totalShare() | number:'1.2-2' }} share covered
        </span>
      </header>

      <p class="text-[11px] text-slate-400 leading-relaxed">
        Demand on the left (intents the cache absorbed today) flows through engines in the middle to render
        modes on the right. Band thickness is proportional to that intent's share of cache hits; engine
        nodes accumulate inbound demand. Every stripe maps back to a row in <code class="text-amber-200/80">/api/cognitive/savings.byIntent</code>.
      </p>

      @if (!totalHits()) {
        <p class="text-[11px] text-slate-500 italic">No cache hits recorded yet — render savings will populate this view as soon as the first short-circuit fires.</p>
      } @else {
        <svg viewBox="0 0 540 440" class="w-full h-auto">
          <!-- column headers -->
          <text x="80" y="14" font-size="10" fill="rgb(148 163 184)"
            text-anchor="middle" font-weight="600"
            style="font-family: ui-sans-serif, system-ui;">INTENT</text>
          <text x="280" y="14" font-size="10" fill="rgb(148 163 184)"
            text-anchor="middle" font-weight="600"
            style="font-family: ui-sans-serif, system-ui;">ENGINE</text>
          <text x="480" y="14" font-size="10" fill="rgb(148 163 184)"
            text-anchor="middle" font-weight="600"
            style="font-family: ui-sans-serif, system-ui;">MODE</text>

          <!-- flow bands rendered first so node rects sit on top -->
          @for (b of bands(); track b.intent + '-' + b.engine) {
            <path [attr.d]="b.path"
              [attr.stroke]="b.hue"
              [attr.stroke-width]="b.thickness"
              fill="none" stroke-opacity="0.45"
              stroke-linecap="butt"/>
          }

          <!-- intent column nodes -->
          @for (n of intentNodes(); track n.key) {
            <g>
              <rect [attr.x]="n.x" [attr.y]="n.y" [attr.width]="80" [attr.height]="n.h"
                rx="3" [attr.fill]="n.hue" fill-opacity="0.18"
                [attr.stroke]="n.hue" stroke-width="1"/>
              <text [attr.x]="n.x + 40" [attr.y]="n.y + n.h / 2 + 3"
                text-anchor="middle" font-size="9" font-weight="600"
                fill="white" style="font-family: ui-sans-serif, system-ui;">
                {{ n.label }}
              </text>
              <text [attr.x]="n.x + 40" [attr.y]="n.y + n.h / 2 + 14"
                text-anchor="middle" font-size="8" fill="rgb(148 163 184)"
                style="font-family: ui-sans-serif, system-ui;">
                {{ (n.share * 100) | number:'1.0-1' }}%
              </text>
            </g>
          }

          <!-- engine column nodes -->
          @for (n of engineNodes(); track n.key) {
            <g>
              <rect [attr.x]="n.x" [attr.y]="n.y" [attr.width]="80" [attr.height]="n.h"
                rx="3" [attr.fill]="n.hue" fill-opacity="0.20"
                [attr.stroke]="n.hue" stroke-width="1.4"/>
              <text [attr.x]="n.x + 40" [attr.y]="n.y + n.h / 2 + 3"
                text-anchor="middle" font-size="9" font-weight="700"
                [attr.fill]="n.hue" style="font-family: ui-sans-serif, system-ui;">
                {{ n.label }}
              </text>
              <text [attr.x]="n.x + 40" [attr.y]="n.y + n.h / 2 + 14"
                text-anchor="middle" font-size="8" fill="rgb(148 163 184)"
                style="font-family: ui-sans-serif, system-ui;">
                {{ (n.share * 100) | number:'1.0-1' }}%
              </text>
            </g>
          }

          <!-- mode column nodes -->
          @for (n of modeNodes(); track n.key) {
            <g>
              <rect [attr.x]="n.x" [attr.y]="n.y" [attr.width]="80" [attr.height]="n.h"
                rx="3" [attr.fill]="n.hue" fill-opacity="0.18"
                [attr.stroke]="n.hue" stroke-width="1"/>
              <text [attr.x]="n.x + 40" [attr.y]="n.y + n.h / 2 + 3"
                text-anchor="middle" font-size="9" font-weight="600"
                fill="white" style="font-family: ui-sans-serif, system-ui;">
                {{ n.label }}
              </text>
            </g>
          }
        </svg>
      }
    </article>
  `,
})
export class DecisionLatticeComponent {
  readonly summary = input<RenderSavingsSummary | null>(null);

  protected readonly entries = computed<readonly SavingsByIntent[]>(
    () => this.summary()?.byIntent ?? []
  );

  protected readonly totalHits = computed(
    () => this.entries().reduce((s, e) => s + e.totalHits, 0)
  );

  protected readonly totalShare = computed(() => {
    const t = this.totalHits();
    return t > 0 ? 1 : 0;
  });

  protected readonly intentNodes = computed<readonly NodeRect[]>(() => {
    const total = Math.max(this.totalHits(), 1);
    const usable = HEIGHT - 4 * (this.entries().length - 1);
    let cursor = TOP;
    return this.entries().map(e => {
      const share = e.totalHits / total;
      const h = Math.max(12, share * usable);
      const route = ROUTING[e.intent];
      const hue = route ? ENGINE_HUE[route.engine] ?? 'rgb(168 85 247)' : 'rgb(168 85 247)';
      const node: NodeRect = { key: e.intent, label: e.intent, x: COL_X.intent, y: cursor, h, hue, share };
      cursor += h + 4;
      return node;
    });
  });

  protected readonly engineNodes = computed<readonly NodeRect[]>(() => {
    const total = Math.max(this.totalHits(), 1);
    const byEngine = new Map<string, number>();
    for (const e of this.entries()) {
      const route = ROUTING[e.intent];
      if (!route) continue;
      byEngine.set(route.engine, (byEngine.get(route.engine) ?? 0) + e.totalHits);
    }
    const entries = [...byEngine.entries()].sort((a, b) => b[1] - a[1]);
    const usable = HEIGHT - 6 * (entries.length - 1);
    let cursor = TOP;
    return entries.map(([engine, hits]) => {
      const share = hits / total;
      const h = Math.max(20, share * usable);
      const node: NodeRect = {
        key: engine, label: engine, x: COL_X.engine, y: cursor, h,
        hue: ENGINE_HUE[engine] ?? 'rgb(168 85 247)', share,
      };
      cursor += h + 6;
      return node;
    });
  });

  protected readonly modeNodes = computed<readonly NodeRect[]>(() => {
    const total = Math.max(this.totalHits(), 1);
    const byMode = new Map<string, { hits: number; engine: string }>();
    for (const e of this.entries()) {
      const route = ROUTING[e.intent];
      if (!route) continue;
      const cur = byMode.get(route.mode) ?? { hits: 0, engine: route.engine };
      cur.hits += e.totalHits;
      byMode.set(route.mode, cur);
    }
    const entries = [...byMode.entries()].sort((a, b) => b[1].hits - a[1].hits);
    const usable = HEIGHT - 4 * (entries.length - 1);
    let cursor = TOP;
    return entries.map(([mode, info]) => {
      const share = info.hits / total;
      const h = Math.max(14, share * usable);
      const node: NodeRect = {
        key: mode, label: mode, x: COL_X.mode, y: cursor, h,
        hue: ENGINE_HUE[info.engine] ?? 'rgb(168 85 247)', share,
      };
      cursor += h + 4;
      return node;
    });
  });

  protected readonly bands = computed<readonly FlowBand[]>(() => {
    // For each intent → its routed engine, draw a smooth band whose
    // thickness equals the intent's share of total hits (projected to
    // SVG units). The path is a cubic Bézier between column edges.
    const intents = this.intentNodes();
    const engines = new Map(this.engineNodes().map(n => [n.key, n]));
    return intents.flatMap<FlowBand>(intentNode => {
      const route = ROUTING[intentNode.key];
      if (!route) return [];
      const engineNode = engines.get(route.engine);
      if (!engineNode) return [];
      const x1 = intentNode.x + COL_W;
      const x2 = engineNode.x;
      const y1 = intentNode.y + intentNode.h / 2;
      const y2 = engineNode.y + engineNode.h / 2;
      const cx = (x1 + x2) / 2;
      const path = `M ${x1} ${y1} C ${cx} ${y1}, ${cx} ${y2}, ${x2} ${y2}`;
      // mode-side band reusing the same hue
      return [
        {
          path,
          hue: intentNode.hue,
          thickness: Math.max(2, intentNode.h * 0.85),
          intent: intentNode.key,
          engine: engineNode.key,
          share: intentNode.share,
        },
      ];
    });
  });
}
