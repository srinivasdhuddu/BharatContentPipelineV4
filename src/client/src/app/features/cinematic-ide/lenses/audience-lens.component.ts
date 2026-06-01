import { Component, Input, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';

/**
 * BNOS Commit 14 — AudienceLens.
 *
 * Visualizes the deterministic AudienceState trajectory across the Time Spine:
 * four signals (engagement, emotional resonance, cognitive load, fatigue) drawn
 * as sparkline rows, with red zones overlaid on:
 *   - Engagement points BELOW the disengagement floor (default 0.35).
 *   - CognitiveLoad points ABOVE the overload ceiling (default 0.80).
 *
 * Data is driven by `[trace]` (one entry per VM step). The component itself
 * never derives audience state — the back-end simulator does that and the data
 * arrives via the `intel.AudienceTraces` HTTP surface (see
 * `AudienceTracesController`). This honours §I-3 (no UI-side generation).
 */
export interface AudienceTracePoint {
  stepIndex: number;
  currentTimeSeconds: number;
  engagement: number;
  emotionalResonance: number;
  cognitiveLoad: number;
  fatigue: number;
}

@Component({
  selector: 'bcp-audience-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="audience-lens" data-bnos-lens="audience" data-bnos-commit="C14">
      <header>
        <span class="lens-icon" aria-hidden="true">👁</span>
        <h3>Audience Lens</h3>
        <span class="badge">{{ trace?.length ?? 0 }} pts</span>
      </header>
      <p *ngIf="!hasData()" class="empty">— no audience trace available —</p>
      <div *ngIf="hasData()" class="rows">
        <div class="row" *ngFor="let r of rows()" [attr.data-bnos-row]="r.key">
          <span class="row-label">{{ r.label }}</span>
          <svg class="spark" [attr.viewBox]="viewBox" preserveAspectRatio="none" aria-hidden="true">
            <polyline [attr.points]="r.points" fill="none" [attr.stroke]="r.stroke" stroke-width="1.5"></polyline>
            <circle *ngFor="let z of r.redZones"
                    [attr.cx]="z.x" [attr.cy]="z.y" r="2.5"
                    fill="#e0245e" data-bnos-zone="red"></circle>
          </svg>
          <span class="row-last">{{ r.last | number:'1.2-2' }}</span>
        </div>
      </div>
      <footer class="hint" *ngIf="hasData()">
        <span class="legend"><span class="dot disengage"></span>engagement &lt; {{ disengageFloor }}</span>
        <span class="legend"><span class="dot overload"></span>load &gt; {{ overloadCeiling }}</span>
      </footer>
    </article>
  `,
  styles: [`
    :host{display:block}
    .audience-lens{
      border:1px solid #ddd;border-radius:6px;padding:.6rem .9rem;
      background:#fff;color:#333;font:13px/1.4 system-ui;
    }
    header{display:flex;align-items:center;gap:.5rem;margin-bottom:.5rem}
    h3{margin:0;font-size:14px;font-weight:600}
    .badge{margin-left:auto;font-size:10px;padding:.1rem .5rem;
      border:1px solid #aaa;border-radius:999px;color:#666;background:#fafafa}
    .empty{color:#999;font-style:italic;margin:.5rem 0}
    .rows{display:flex;flex-direction:column;gap:.25rem}
    .row{display:grid;grid-template-columns:9rem 1fr 3rem;align-items:center;gap:.5rem}
    .row-label{font:11px/1 monospace;color:#666}
    .row-last{font:11px/1 monospace;color:#333;text-align:right}
    .spark{height:22px;width:100%;background:#fafafa;border:1px solid #eee;border-radius:3px}
    .hint{margin-top:.4rem;display:flex;gap:1rem;font:11px/1 system-ui;color:#666}
    .legend{display:flex;align-items:center;gap:.3rem}
    .dot{width:8px;height:8px;border-radius:50%;display:inline-block;background:#e0245e}
    .dot.overload{background:#d97706}
  `]
})
export class AudienceLensComponent {
  @Input() trace: AudienceTracePoint[] | null = null;
  @Input() disengageFloor = 0.35;
  @Input() overloadCeiling = 0.80;

  readonly viewBox = '0 0 100 22';

  hasData(): boolean { return !!this.trace && this.trace.length > 0; }

  rows() {
    const t = this.trace ?? [];
    if (t.length === 0) return [];
    const xs = t.map((_, i) => (t.length === 1 ? 0 : (i * 100) / (t.length - 1)));
    const toY = (v: number) => 22 - Math.max(0, Math.min(1, v)) * 22;
    const seriesPoints = (sel: (p: AudienceTracePoint) => number) =>
      t.map((p, i) => `${xs[i].toFixed(2)},${toY(sel(p)).toFixed(2)}`).join(' ');
    const redZones = (sel: (p: AudienceTracePoint) => number, predicate: (v: number) => boolean) =>
      t
        .map((p, i) => ({ v: sel(p), x: xs[i], y: toY(sel(p)) }))
        .filter(z => predicate(z.v));

    return [
      {
        key: 'engagement',
        label: 'Engagement',
        stroke: '#2563eb',
        points: seriesPoints(p => p.engagement),
        redZones: redZones(p => p.engagement, v => v < this.disengageFloor),
        last: t[t.length - 1].engagement,
      },
      {
        key: 'emotionalResonance',
        label: 'Resonance',
        stroke: '#7c3aed',
        points: seriesPoints(p => p.emotionalResonance),
        redZones: [],
        last: t[t.length - 1].emotionalResonance,
      },
      {
        key: 'cognitiveLoad',
        label: 'Cog. Load',
        stroke: '#d97706',
        points: seriesPoints(p => p.cognitiveLoad),
        redZones: redZones(p => p.cognitiveLoad, v => v > this.overloadCeiling),
        last: t[t.length - 1].cognitiveLoad,
      },
      {
        key: 'fatigue',
        label: 'Fatigue',
        stroke: '#475569',
        points: seriesPoints(p => p.fatigue),
        redZones: [],
        last: t[t.length - 1].fatigue,
      },
    ];
  }
}
