import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';

/**
 * BNOS Post-G5 — CausalLens (closes §H-3 reservation, C16 follow-up).
 *
 * Renders a read-only side-rail over `intel.CausalEdges` rows. One row per
 * unique `RuleName`; bar width = number of edges that fired that rule;
 * an inline "depth" badge shows the deepest BFS hop the rule reached.
 *
 * Pure presentation. Honours §I-3 — never derives causal edges; only
 * displays what `CausalPropagator` already wrote through the single-writer.
 */
export interface CausalEdgeView {
  sourceEntityId: string;
  ruleName: string;
  targetEntityId: string;
  energyDelta: number;
  stabilityDelta: number;
  aggressionDelta: number;
  reactivityDelta: number;
  depth: number;
}

interface RuleRow {
  ruleName: string;
  count: number;
  maxDepth: number;
  widthPct: number;
}

@Component({
  selector: 'bcp-causal-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="causal-lens" data-bnos-lens="causal" data-bnos-commit="C16">
      <header>
        <span class="lens-icon" aria-hidden="true">⛓</span>
        <h3>Causal Lens</h3>
        <span class="badge" *ngIf="edges?.length">{{ edges!.length }} edges</span>
      </header>

      <p *ngIf="!hasData()" class="empty">— no causal edges recorded —</p>

      <div *ngIf="hasData()" class="rows">
        <div class="row" *ngFor="let r of rows(); trackBy: trackByRule"
             [attr.data-bnos-rule]="r.ruleName">
          <span class="row-label" [title]="r.ruleName">{{ r.ruleName }}</span>
          <div class="track">
            <div class="bar" [style.width.%]="r.widthPct"></div>
          </div>
          <span class="row-depth" [attr.title]="'max depth ' + r.maxDepth">d{{ r.maxDepth }}</span>
          <span class="row-count">{{ r.count }}</span>
        </div>
      </div>
    </article>
  `,
  styles: [`
    :host{display:block}
    .causal-lens{
      border:1px solid #ddd;border-radius:6px;padding:.6rem .9rem;
      background:#fff;color:#333;font:13px/1.4 system-ui;
    }
    header{display:flex;align-items:center;gap:.5rem;margin-bottom:.5rem}
    h3{margin:0;font-size:14px;font-weight:600}
    .badge{margin-left:auto;font-size:10px;padding:.1rem .5rem;
      border:1px solid #aaa;border-radius:999px;color:#666;background:#fafafa}
    .empty{color:#999;font-style:italic;margin:.5rem 0}
    .rows{display:flex;flex-direction:column;gap:.2rem}
    .row{display:grid;grid-template-columns:11rem 1fr 2.2rem 2.5rem;align-items:center;gap:.4rem}
    .row-label{font:11px/1 monospace;color:#444;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
    .row-depth{font:10px/1 monospace;color:#0ea5e9;text-align:center;
      background:#f0f9ff;border:1px solid #bae6fd;border-radius:3px;padding:.1rem .2rem}
    .row-count{font:11px/1 monospace;color:#333;text-align:right;font-weight:600}
    .track{position:relative;height:10px;background:#fafafa;border:1px solid #eee;border-radius:3px;overflow:hidden}
    .bar{height:100%;background:#7c3aed;min-width:2px}
  `]
})
export class CausalLensComponent {
  @Input() edges: CausalEdgeView[] | null = null;

  hasData(): boolean { return !!this.edges && this.edges.length > 0; }

  rows(): RuleRow[] {
    const edges = this.edges ?? [];
    if (edges.length === 0) return [];
    const grouped = new Map<string, { count: number; maxDepth: number }>();
    for (const e of edges) {
      const cur = grouped.get(e.ruleName) ?? { count: 0, maxDepth: 0 };
      cur.count += 1;
      if (e.depth > cur.maxDepth) cur.maxDepth = e.depth;
      grouped.set(e.ruleName, cur);
    }
    const max = Array.from(grouped.values()).reduce((m, r) => Math.max(m, r.count), 0) || 1;
    return Array.from(grouped.entries())
      .map(([ruleName, v]) => ({
        ruleName,
        count: v.count,
        maxDepth: v.maxDepth,
        widthPct: (v.count / max) * 100,
      }))
      .sort((a, b) => b.count - a.count || a.ruleName.localeCompare(b.ruleName));
  }

  trackByRule = (_: number, r: RuleRow) => r.ruleName;
}
