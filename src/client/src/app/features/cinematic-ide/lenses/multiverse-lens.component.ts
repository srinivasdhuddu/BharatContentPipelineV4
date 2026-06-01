import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';

/**
 * BNOS Post-G5 — MultiverseLens (closes §H-2 reservation).
 *
 * Visualises the rolling Pareto-Bounded Multiverse-Lite counters published by
 * `MultiverseDiagnosticsController` (`GET /api/diagnostics/multiverse/snapshot`).
 *
 * Three blocks:
 *   1. Top stats row: invocations · variants generated · frontier · dropped · avg score.
 *   2. Frontier-vs-dropped horizontal stacked bar (proxy for "how often did the
 *      Pareto filter actually do work?").
 *   3. Wins-by-mutator histogram — one row per mutator, sorted by win count.
 *
 * Pure presentation. The component never polls the server itself — the host
 * page is responsible for setting `[snapshot]="…"` from the HTTP response,
 * matching the pattern used by every other `bcp-*-lens` (honours §I-3:
 * no IDE-side content gen).
 */
export interface MultiverseSnapshotView {
  invocations: number;
  variantsGenerated: number;
  frontierTotal: number;
  droppedDominated: number;
  averageWinnerWeightedScore: number;
  /** Map mutator-label → win count. Server sends `winsByMutator`. */
  winsByMutator: Readonly<Record<string, number>>;
}

interface MutatorBar {
  label: string;
  count: number;
  widthPct: number;
}

@Component({
  selector: 'bcp-multiverse-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="multiverse-lens" data-bnos-lens="multiverse" data-bnos-commit="C17+">
      <header>
        <span class="lens-icon" aria-hidden="true">🎲</span>
        <h3>Multiverse Lens</h3>
        <span class="badge" *ngIf="snapshot">{{ snapshot.invocations }} runs</span>
      </header>

      <p *ngIf="!hasData()" class="empty">
        — no Pareto runs yet (set <code>Multiverse:Enabled=true</code>) —
      </p>

      <ng-container *ngIf="hasData() && snapshot as s">
        <div class="stats">
          <div class="stat"><span class="k">invocations</span><span class="v">{{ s.invocations }}</span></div>
          <div class="stat"><span class="k">variants</span><span class="v">{{ s.variantsGenerated }}</span></div>
          <div class="stat"><span class="k">frontier</span><span class="v">{{ s.frontierTotal }}</span></div>
          <div class="stat"><span class="k">dropped</span><span class="v">{{ s.droppedDominated }}</span></div>
          <div class="stat"><span class="k">avg score</span><span class="v">{{ s.averageWinnerWeightedScore | number:'1.3-3' }}</span></div>
        </div>

        <div class="ratio" [attr.aria-label]="'frontier vs dropped ratio'">
          <div class="seg frontier" [style.width.%]="frontierPct()"
               [attr.title]="'frontier ' + s.frontierTotal"></div>
          <div class="seg dropped"  [style.width.%]="droppedPct()"
               [attr.title]="'dropped ' + s.droppedDominated"></div>
        </div>

        <div class="rows">
          <div class="row" *ngFor="let b of bars(); trackBy: trackByLabel"
               [attr.data-bnos-mutator]="b.label">
            <span class="row-label" [title]="b.label">{{ b.label }}</span>
            <div class="track">
              <div class="bar" [style.width.%]="b.widthPct"></div>
            </div>
            <span class="row-count">{{ b.count }}</span>
          </div>
        </div>

        <footer class="hint">
          <span class="legend"><span class="dot frontier"></span>frontier</span>
          <span class="legend"><span class="dot dropped"></span>dropped</span>
        </footer>
      </ng-container>
    </article>
  `,
  styles: [`
    :host{display:block}
    .multiverse-lens{
      border:1px solid #ddd;border-radius:6px;padding:.6rem .9rem;
      background:#fff;color:#333;font:13px/1.4 system-ui;
    }
    header{display:flex;align-items:center;gap:.5rem;margin-bottom:.5rem}
    h3{margin:0;font-size:14px;font-weight:600}
    .badge{margin-left:auto;font-size:10px;padding:.1rem .5rem;
      border:1px solid #aaa;border-radius:999px;color:#666;background:#fafafa}
    .empty{color:#999;font-style:italic;margin:.5rem 0}
    code{background:#f3f3f3;padding:0 .25rem;border-radius:3px;font-size:11px}
    .stats{display:grid;grid-template-columns:repeat(5,1fr);gap:.4rem;margin-bottom:.5rem}
    .stat{display:flex;flex-direction:column;align-items:center;gap:.1rem;
      background:#fafafa;border:1px solid #eee;border-radius:4px;padding:.3rem .2rem}
    .stat .k{font:10px/1 system-ui;color:#888;text-transform:uppercase;letter-spacing:.04em}
    .stat .v{font:13px/1 monospace;color:#333;font-weight:600}
    .ratio{display:flex;height:8px;border-radius:4px;overflow:hidden;
      background:#f3f3f3;border:1px solid #eee;margin-bottom:.6rem}
    .ratio .seg{height:100%}
    .ratio .seg.frontier{background:#16a34a}
    .ratio .seg.dropped{background:#9ca3af}
    .rows{display:flex;flex-direction:column;gap:.2rem}
    .row{display:grid;grid-template-columns:9rem 1fr 3rem;align-items:center;gap:.5rem}
    .row-label{font:11px/1 monospace;color:#444;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
    .row-count{font:11px/1 monospace;color:#333;text-align:right;font-weight:600}
    .track{position:relative;height:10px;background:#fafafa;border:1px solid #eee;border-radius:3px;overflow:hidden}
    .bar{height:100%;background:#3b82f6;min-width:2px}
    .hint{margin-top:.4rem;display:flex;gap:1rem;font:11px/1 system-ui;color:#666}
    .legend{display:flex;align-items:center;gap:.3rem}
    .dot{width:8px;height:8px;border-radius:50%;display:inline-block}
    .dot.frontier{background:#16a34a}
    .dot.dropped{background:#9ca3af}
  `]
})
export class MultiverseLensComponent {
  @Input() snapshot: MultiverseSnapshotView | null = null;

  hasData(): boolean { return !!this.snapshot && this.snapshot.invocations > 0; }

  frontierPct(): number {
    const s = this.snapshot;
    if (!s) return 0;
    const total = s.variantsGenerated;
    if (total <= 0) return 0;
    return (s.frontierTotal / total) * 100;
  }

  droppedPct(): number {
    const s = this.snapshot;
    if (!s) return 0;
    const total = s.variantsGenerated;
    if (total <= 0) return 0;
    return (s.droppedDominated / total) * 100;
  }

  bars(): MutatorBar[] {
    const s = this.snapshot;
    if (!s || !s.winsByMutator) return [];
    const entries = Object.entries(s.winsByMutator);
    if (entries.length === 0) return [];
    const max = entries.reduce((m, [, c]) => Math.max(m, c), 0) || 1;
    return entries
      .map(([label, count]) => ({ label, count, widthPct: (count / max) * 100 }))
      .sort((a, b) => b.count - a.count || a.label.localeCompare(b.label));
  }

  trackByLabel = (_: number, b: MutatorBar) => b.label;
}
