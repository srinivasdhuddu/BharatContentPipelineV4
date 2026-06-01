import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { BottleneckLensSnapshot } from './lens.types';

/**
 * BNOS Commit 9b — Bottleneck Lens.
 * Stage queue depth + p95 latency. Highlights the worst-stage row.
 */
@Component({
  selector: 'bcp-bottleneck-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="lens" data-bnos-lens-id="bottleneck">
      <header>
        <h3>Bottleneck</h3>
        <span class="worst" *ngIf="snapshot?.worstStage">worst · {{ snapshot!.worstStage }}</span>
      </header>
      <ng-container *ngIf="snapshot && snapshot.rows.length; else noData">
        <table class="grid">
          <thead><tr><th>stage</th><th>queue</th><th>mean ms</th><th>p95 ms</th></tr></thead>
          <tbody>
            <tr *ngFor="let r of snapshot.rows" [class.worst]="r.stage === snapshot.worstStage">
              <td>{{ r.stage }}</td>
              <td>{{ r.queueDepth }}</td>
              <td>{{ r.meanLatencyMs }}</td>
              <td>{{ r.p95LatencyMs }}</td>
            </tr>
          </tbody>
        </table>
      </ng-container>
      <ng-template #noData><p class="hint">— no stage telemetry —</p></ng-template>
    </article>
  `,
  styles: [`
    .lens{border:1px solid #e5e5e5;border-radius:6px;padding:.75rem;background:#fff}
    .lens header{display:flex;align-items:baseline;justify-content:space-between;margin-bottom:.5rem}
    .lens header h3{margin:0;font:600 13px/1 system-ui;color:#333}
    .worst{font:10px monospace;color:#b91c1c;background:#fff1f0;padding:.1rem .35rem;border-radius:3px}
    .grid{width:100%;border-collapse:collapse;font:11px monospace}
    .grid th,.grid td{border:1px solid #eee;padding:.15rem .35rem;text-align:left}
    .grid th{background:#fafafa;color:#666;font-weight:600}
    tr.worst{background:#fff1f0;color:#b91c1c;font-weight:600}
    .hint{font:11px system-ui;color:#888;font-style:italic;margin:.25rem 0}
  `]
})
export class BottleneckLensComponent {
  @Input() snapshot: BottleneckLensSnapshot | null = null;
}
