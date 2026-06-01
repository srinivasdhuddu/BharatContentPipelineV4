import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HeatmapLensSnapshot } from './lens.types';

/**
 * BNOS Commit 9b — Heatmap Lens.
 * Activity intensity over (time-bin × lane). SVG cells with opacity = intensity.
 * Pure structural rendering; deterministic.
 */
@Component({
  selector: 'bcp-heatmap-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="lens" data-bnos-lens-id="heatmap">
      <header><h3>Heatmap</h3></header>
      <ng-container *ngIf="snapshot && snapshot.cells.length; else noData">
        <svg
          [attr.width]="snapshot.bins * cellW"
          [attr.height]="snapshot.lanes * cellH"
          class="heatmap"
        >
          <rect
            *ngFor="let c of snapshot.cells"
            [attr.x]="c.binIndex * cellW"
            [attr.y]="c.laneIndex * cellH"
            [attr.width]="cellW - 1"
            [attr.height]="cellH - 1"
            [attr.fill]="'rgba(220,38,38,' + clamp(c.intensity) + ')'"
          ></rect>
        </svg>
      </ng-container>
      <ng-template #noData><p class="hint">— no activity recorded —</p></ng-template>
    </article>
  `,
  styles: [`
    .lens{border:1px solid #e5e5e5;border-radius:6px;padding:.75rem;background:#fff}
    .lens header h3{margin:0 0 .5rem;font:600 13px/1 system-ui;color:#333}
    .heatmap{background:#fafafa;border:1px solid #eee;border-radius:3px;display:block}
    .hint{font:11px system-ui;color:#888;font-style:italic;margin:.25rem 0}
  `]
})
export class HeatmapLensComponent {
  @Input() snapshot: HeatmapLensSnapshot | null = null;
  @Input() cellW = 12;
  @Input() cellH = 14;

  clamp(v: number): number { return Math.max(0, Math.min(1, v)); }
}
