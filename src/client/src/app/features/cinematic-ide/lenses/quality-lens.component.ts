import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { QualityLensSnapshot } from './lens.types';

/**
 * BNOS Commit 9b — Quality Lens.
 * Surfaces measured artifact scores per stage (intel.MeasuredArtifactScores
 * from Commit 8b — BNOS03). Each row colours by thresholdMet.
 */
@Component({
  selector: 'bcp-quality-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="lens" data-bnos-lens-id="quality">
      <header><h3>Quality</h3></header>
      <ng-container *ngIf="snapshot && snapshot.rows.length; else noData">
        <table class="grid">
          <thead><tr><th>stage</th><th>scorer</th><th>score</th><th>thr</th></tr></thead>
          <tbody>
            <tr *ngFor="let r of snapshot.rows" [class.fail]="!r.thresholdMet">
              <td>{{ r.stage }}</td>
              <td>{{ r.scorerName }}</td>
              <td>{{ r.score | number:'1.2-2' }}</td>
              <td>{{ r.threshold | number:'1.2-2' }}</td>
            </tr>
          </tbody>
        </table>
      </ng-container>
      <ng-template #noData><p class="hint">— no measured scores yet —</p></ng-template>
    </article>
  `,
  styles: [`
    .lens{border:1px solid #e5e5e5;border-radius:6px;padding:.75rem;background:#fff}
    .lens header h3{margin:0 0 .5rem;font:600 13px/1 system-ui;color:#333}
    .grid{width:100%;border-collapse:collapse;font:11px monospace}
    .grid th,.grid td{border:1px solid #eee;padding:.15rem .35rem;text-align:left}
    .grid th{background:#fafafa;color:#666;font-weight:600}
    tr.fail{background:#fff1f0;color:#b91c1c}
    .hint{font:11px system-ui;color:#888;font-style:italic;margin:.25rem 0}
  `]
})
export class QualityLensComponent {
  @Input() snapshot: QualityLensSnapshot | null = null;
}
