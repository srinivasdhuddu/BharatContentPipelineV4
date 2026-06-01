import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';

/**
 * BNOS Commit 15 — ThreadLens (closes critic gap G3).
 *
 * Visualizes Setup→Payoff threads on the Time Spine:
 *   - Red bar:   thread is Open (no payoff yet).
 *   - Amber bar: thread is at-risk — Open AND wall-clock has passed
 *                ≥75 % of the declared expected payoff window.
 *   - Green bar: thread is Resolved (setup → payoff arc).
 *
 * Data is sourced from the `intel.MemoryThreads` HTTP surface
 * (`MemoryThreadsController`). The component never derives threads — it just
 * renders what the back-end analyzer wrote (honours §I-3).
 */
export interface MemoryThreadView {
  name: string;
  setupNodeId: string;
  payoffNodeId: string | null;
  setupTimeSeconds: number;
  expectedPayoffWindowSeconds: number | null;
  status: 'Open' | 'Resolved' | 'Abandoned' | number;
}

interface RenderedBar {
  name: string;
  fill: string;
  startPct: number;
  widthPct: number;
  label: string;
}

@Component({
  selector: 'bcp-thread-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="thread-lens" data-bnos-lens="thread" data-bnos-commit="C15">
      <header>
        <span class="lens-icon" aria-hidden="true">🧵</span>
        <h3>Thread Lens</h3>
        <span class="badge">{{ threads?.length ?? 0 }} threads</span>
      </header>
      <p *ngIf="!hasData()" class="empty">— no memory threads recorded —</p>
      <div *ngIf="hasData()" class="rows">
        <div class="row" *ngFor="let b of bars()" [attr.data-bnos-thread]="b.name">
          <span class="row-label">{{ b.name }}</span>
          <div class="track" [attr.aria-label]="b.label">
            <div class="bar"
                 [style.left.%]="b.startPct"
                 [style.width.%]="b.widthPct"
                 [style.background]="b.fill"></div>
          </div>
          <span class="row-status">{{ b.label }}</span>
        </div>
      </div>
      <footer class="hint" *ngIf="hasData()">
        <span class="legend"><span class="dot open"></span>open</span>
        <span class="legend"><span class="dot risk"></span>at-risk</span>
        <span class="legend"><span class="dot ok"></span>resolved</span>
      </footer>
    </article>
  `,
  styles: [`
    :host{display:block}
    .thread-lens{
      border:1px solid #ddd;border-radius:6px;padding:.6rem .9rem;
      background:#fff;color:#333;font:13px/1.4 system-ui;
    }
    header{display:flex;align-items:center;gap:.5rem;margin-bottom:.5rem}
    h3{margin:0;font-size:14px;font-weight:600}
    .badge{margin-left:auto;font-size:10px;padding:.1rem .5rem;
      border:1px solid #aaa;border-radius:999px;color:#666;background:#fafafa}
    .empty{color:#999;font-style:italic;margin:.5rem 0}
    .rows{display:flex;flex-direction:column;gap:.25rem}
    .row{display:grid;grid-template-columns:9rem 1fr 5rem;align-items:center;gap:.5rem}
    .row-label{font:11px/1 monospace;color:#666;overflow:hidden;text-overflow:ellipsis}
    .row-status{font:11px/1 monospace;color:#333;text-align:right}
    .track{position:relative;height:14px;background:#fafafa;border:1px solid #eee;border-radius:3px;overflow:hidden}
    .bar{position:absolute;top:1px;height:12px;border-radius:2px;min-width:4px}
    .hint{margin-top:.4rem;display:flex;gap:1rem;font:11px/1 system-ui;color:#666}
    .legend{display:flex;align-items:center;gap:.3rem}
    .dot{width:8px;height:8px;border-radius:50%;display:inline-block}
    .dot.open{background:#e0245e}
    .dot.risk{background:#d97706}
    .dot.ok{background:#16a34a}
  `]
})
export class ThreadLensComponent {
  @Input() threads: MemoryThreadView[] | null = null;
  /** Total story duration in seconds — used to scale bars across the track. */
  @Input() totalSeconds = 0;
  /** Wall-clock current second (drives at-risk threshold). */
  @Input() currentTimeSeconds = 0;

  hasData(): boolean { return !!this.threads && this.threads.length > 0; }

  bars(): RenderedBar[] {
    const threads = this.threads ?? [];
    if (threads.length === 0) return [];
    const total = this.totalSeconds > 0 ? this.totalSeconds : 1;

    return threads.map(t => {
      const start = Math.max(0, t.setupTimeSeconds);
      const isResolved = t.status === 'Resolved' || t.status === 1;
      const isAbandoned = t.status === 'Abandoned' || t.status === 2;
      const isOpen = !isResolved && !isAbandoned;

      // End of bar: payoff time when resolved, else now (or end-of-graph if never reached).
      // We don't have payoffTimeSeconds — approximate using current time / total.
      const end = isResolved ? Math.max(start + 1, this.currentTimeSeconds || total) : (this.currentTimeSeconds || total);
      const startPct = (start / total) * 100;
      const widthPct = Math.max(1, ((Math.max(end, start) - start) / total) * 100);

      let fill = '#16a34a';
      let label = 'Resolved';
      if (isAbandoned) { fill = '#9ca3af'; label = 'Abandoned'; }
      else if (isOpen) {
        const window = t.expectedPayoffWindowSeconds ?? 0;
        const elapsed = (this.currentTimeSeconds || 0) - start;
        const atRisk = window > 0 && elapsed >= 0.75 * window;
        fill = atRisk ? '#d97706' : '#e0245e';
        label = atRisk ? 'At-risk' : 'Open';
      }

      return { name: t.name, fill, startPct, widthPct, label };
    });
  }
}
