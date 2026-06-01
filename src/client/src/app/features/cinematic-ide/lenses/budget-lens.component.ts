import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { BudgetLensSnapshot } from './lens.types';

/**
 * BNOS Commit 9b — Budget Lens.
 * Token + render-time consumption with progress bars and overspend warnings.
 */
@Component({
  selector: 'bcp-budget-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="lens" data-bnos-lens-id="budget">
      <header><h3>Budget</h3></header>
      <ng-container *ngIf="snapshot; else noData">
        <div class="row" [class.over]="tokenPct() > 100">
          <div class="line">
            <span>tokens</span>
            <code>{{ snapshot.tokensSpent }} / {{ snapshot.tokensBudget }}</code>
          </div>
          <div class="bar"><i [style.width.%]="capped(tokenPct())"></i></div>
        </div>
        <div class="row" [class.over]="renderPct() > 100">
          <div class="line">
            <span>render seconds</span>
            <code>{{ snapshot.renderSecondsSpent }} / {{ snapshot.renderSecondsBudget }}</code>
          </div>
          <div class="bar"><i [style.width.%]="capped(renderPct())"></i></div>
        </div>
      </ng-container>
      <ng-template #noData><p class="hint">— no budget data —</p></ng-template>
    </article>
  `,
  styles: [`
    .lens{border:1px solid #e5e5e5;border-radius:6px;padding:.75rem;background:#fff}
    .lens header h3{margin:0 0 .5rem;font:600 13px/1 system-ui;color:#333}
    .row{margin:.5rem 0}
    .line{display:flex;justify-content:space-between;font:12px system-ui;color:#555;margin-bottom:.2rem}
    .line code{font:11px monospace;color:#333}
    .bar{height:6px;background:#f0f0f0;border-radius:3px;overflow:hidden}
    .bar i{display:block;height:100%;background:#16a34a}
    .row.over .bar i{background:#dc2626}
    .row.over .line code{color:#b91c1c;font-weight:600}
    .hint{font:11px system-ui;color:#888;font-style:italic;margin:.25rem 0}
  `]
})
export class BudgetLensComponent {
  @Input() snapshot: BudgetLensSnapshot | null = null;

  tokenPct(): number {
    if (!this.snapshot || this.snapshot.tokensBudget <= 0) return 0;
    return (this.snapshot.tokensSpent / this.snapshot.tokensBudget) * 100;
  }
  renderPct(): number {
    if (!this.snapshot || this.snapshot.renderSecondsBudget <= 0) return 0;
    return (this.snapshot.renderSecondsSpent / this.snapshot.renderSecondsBudget) * 100;
  }
  capped(pct: number): number { return Math.min(100, Math.max(0, pct)); }
}
