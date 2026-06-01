import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';

/**
 * BNOS Phase I §H-3 — FrontierTimelineLens.
 *
 * Renders a chronological replay of a plan's Pareto self-correction history,
 * sourced from `GET /api/intel/frontier-replay/by-plan/{planId}` (which the
 * IDE shell dispatches on plan-open).
 *
 * Pure presentation. The component never polls the server itself — the host
 * page sets `[summary]="…"` from the HTTP response, matching every other
 * `bcp-*-lens` (honours §I-3: no IDE-side content gen).
 *
 * Layout:
 *   1. Header with parsed-vs-skipped row counts.
 *   2. Aggregate stats strip (avg frontier · avg dropped · avg weighted).
 *   3. Wins-by-mutator histogram (re-uses the visual idiom from MultiverseLens
 *      so operators can correlate live diagnostics with post-hoc replays).
 *   4. Vertical timeline of `Entry` rows — iteration · winner · weighted ·
 *      frontier labels · dropped count.
 */
export interface FrontierTimelineEntryView {
  iterationNumber: number;
  winner: string;
  weighted: number;
  frontierLabels: ReadonlyArray<string>;
  droppedLabels: ReadonlyArray<string>;
  humanDescription: string;
}

export interface FrontierTimelineSummaryView {
  totalRows: number;
  parsedRows: number;
  skippedRows: number;
  winsByMutator: Readonly<Record<string, number>>;
  averageFrontierSize: number;
  averageDroppedCount: number;
  averageWeighted: number;
  timeline: ReadonlyArray<FrontierTimelineEntryView>;
}

interface MutatorBar {
  label: string;
  count: number;
  widthPct: number;
}

@Component({
  selector: 'bcp-frontier-timeline-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="ftl-lens" data-bnos-lens="frontier-timeline" data-bnos-commit="PhaseI-H3">
      <header>
        <span class="lens-icon" aria-hidden="true">⏱</span>
        <h3>Frontier Timeline</h3>
        <span class="badge" *ngIf="summary as s">
          {{ s.parsedRows }}/{{ s.totalRows }} parsed
        </span>
      </header>

      <p *ngIf="!hasData()" class="empty">
        — no parseable Pareto audits for this plan yet —
      </p>

      <ng-container *ngIf="hasData() && summary as s">
        <div class="stats">
          <div class="stat"><span class="k">avg frontier</span><span class="v">{{ s.averageFrontierSize | number:'1.2-2' }}</span></div>
          <div class="stat"><span class="k">avg dropped</span><span class="v">{{ s.averageDroppedCount | number:'1.2-2' }}</span></div>
          <div class="stat"><span class="k">avg weighted</span><span class="v">{{ s.averageWeighted | number:'1.3-3' }}</span></div>
          <div class="stat"><span class="k">skipped</span><span class="v">{{ s.skippedRows }}</span></div>
        </div>

        <div class="rows" *ngIf="bars().length > 0">
          <div class="row" *ngFor="let b of bars(); trackBy: trackByLabel"
               [attr.data-bnos-mutator]="b.label">
            <span class="row-label" [title]="b.label">{{ b.label }}</span>
            <div class="track"><div class="bar" [style.width.%]="b.widthPct"></div></div>
            <span class="row-count">{{ b.count }}</span>
          </div>
        </div>

        <ol class="timeline">
          <li *ngFor="let e of s.timeline; trackBy: trackByIteration"
              [attr.data-bnos-iteration]="e.iterationNumber"
              [attr.data-bnos-winner]="e.winner">
            <span class="iter">#{{ e.iterationNumber }}</span>
            <span class="winner">{{ e.winner }}</span>
            <span class="weighted">{{ e.weighted | number:'1.3-3' }}</span>
            <span class="frontier-pills">
              <span class="pill" *ngFor="let f of e.frontierLabels">{{ f }}</span>
            </span>
            <span class="dropped" *ngIf="e.droppedLabels.length">
              −{{ e.droppedLabels.length }}
            </span>
          </li>
        </ol>
      </ng-container>
    </article>
  `,
  styles: [`
    :host{display:block}
    .ftl-lens{
      border:1px solid #ddd;border-radius:6px;padding:.6rem .9rem;
      background:#fff;color:#333;font:13px/1.4 system-ui;
    }
    header{display:flex;align-items:center;gap:.5rem;margin-bottom:.5rem}
    h3{margin:0;font-size:14px;font-weight:600}
    .badge{margin-left:auto;font-size:10px;padding:.1rem .5rem;
      border:1px solid #aaa;border-radius:999px;color:#666;background:#fafafa}
    .empty{color:#999;font-style:italic;margin:.5rem 0}
    .stats{display:grid;grid-template-columns:repeat(4,1fr);gap:.4rem;margin-bottom:.5rem}
    .stat{display:flex;flex-direction:column;align-items:center;gap:.1rem;
      background:#fafafa;border:1px solid #eee;border-radius:4px;padding:.3rem .2rem}
    .stat .k{font:10px/1 system-ui;color:#888;text-transform:uppercase;letter-spacing:.04em}
    .stat .v{font:13px/1 monospace;color:#333;font-weight:600}
    .rows{display:flex;flex-direction:column;gap:.2rem;margin-bottom:.6rem}
    .row{display:grid;grid-template-columns:9rem 1fr 3rem;align-items:center;gap:.5rem}
    .row-label{font:11px/1 monospace;color:#444;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
    .row-count{font:11px/1 monospace;color:#333;text-align:right;font-weight:600}
    .track{position:relative;height:10px;background:#fafafa;border:1px solid #eee;border-radius:3px;overflow:hidden}
    .bar{height:100%;background:#3b82f6;min-width:2px}
    .timeline{list-style:none;margin:0;padding:0;display:flex;flex-direction:column;gap:.25rem}
    .timeline li{display:grid;grid-template-columns:2.5rem 8rem 4rem 1fr 2rem;
      align-items:center;gap:.4rem;padding:.2rem .35rem;
      background:#fafafa;border:1px solid #eee;border-radius:4px}
    .iter{font:11px/1 monospace;color:#888;text-align:right}
    .winner{font:11px/1 monospace;color:#16a34a;font-weight:600;
      overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
    .weighted{font:11px/1 monospace;color:#333;text-align:right}
    .frontier-pills{display:flex;gap:.2rem;flex-wrap:wrap}
    .pill{font:10px/1 monospace;padding:.1rem .35rem;border:1px solid #c8e6c9;
      background:#f1f8e9;border-radius:999px;color:#2e7d32}
    .dropped{font:10px/1 monospace;color:#b91c1c;text-align:right}
  `]
})
export class FrontierTimelineLensComponent {
  @Input() summary: FrontierTimelineSummaryView | null = null;

  hasData(): boolean { return !!this.summary && this.summary.parsedRows > 0; }

  bars(): MutatorBar[] {
    const s = this.summary;
    if (!s || !s.winsByMutator) return [];
    const entries = Object.entries(s.winsByMutator);
    if (entries.length === 0) return [];
    const max = entries.reduce((m, [, c]) => Math.max(m, c), 0) || 1;
    return entries
      .map(([label, count]) => ({ label, count, widthPct: (count / max) * 100 }))
      .sort((a, b) => b.count - a.count || a.label.localeCompare(b.label));
  }

  trackByLabel = (_: number, b: MutatorBar) => b.label;
  trackByIteration = (_: number, e: FrontierTimelineEntryView) => e.iterationNumber;
}
