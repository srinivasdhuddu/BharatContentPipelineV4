import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { PrewarmLensSnapshot } from './lens.types';

/**
 * BNOS Commit 9b — Prewarm Lens.
 * Asset-readiness schedule (from AssetReadinessSchedules / WorldService).
 * Highlights pending count.
 */
@Component({
  selector: 'bcp-prewarm-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="lens" data-bnos-lens-id="prewarm">
      <header>
        <h3>Prewarm</h3>
        <span class="pending" *ngIf="snapshot && snapshot.pendingCount > 0">
          {{ snapshot.pendingCount }} pending
        </span>
      </header>
      <ng-container *ngIf="snapshot && snapshot.rows.length; else noData">
        <ul>
          <li *ngFor="let r of snapshot.rows" [class.pending]="!r.isReady">
            <span class="status">{{ r.isReady ? '●' : '○' }}</span>
            <span class="key">{{ r.assetKey }}</span>
            <small class="cat">{{ r.category }}</small>
            <span class="when">{{ r.readyAtSeconds }}s</span>
          </li>
        </ul>
      </ng-container>
      <ng-template #noData><p class="hint">— no prewarm schedule —</p></ng-template>
    </article>
  `,
  styles: [`
    .lens{border:1px solid #e5e5e5;border-radius:6px;padding:.75rem;background:#fff}
    .lens header{display:flex;justify-content:space-between;align-items:baseline;margin-bottom:.5rem}
    .lens header h3{margin:0;font:600 13px/1 system-ui;color:#333}
    .pending{font:10px monospace;color:#9a3412;background:#fff7ed;padding:.1rem .35rem;border-radius:3px}
    ul{list-style:none;padding:0;margin:0}
    li{display:grid;grid-template-columns:18px 1fr auto auto;gap:.4rem;
       align-items:baseline;padding:.2rem 0;border-top:1px dotted #eee;font:12px system-ui}
    li.pending{color:#9a3412}
    .status{font:14px monospace;color:#16a34a}
    li.pending .status{color:#9a3412}
    .key{font-family:monospace;font-size:11px}
    .cat{color:#888;font-size:10px}
    .when{font:11px monospace;color:#666}
    .hint{font:11px system-ui;color:#888;font-style:italic;margin:.25rem 0}
  `]
})
export class PrewarmLensComponent {
  @Input() snapshot: PrewarmLensSnapshot | null = null;
}
