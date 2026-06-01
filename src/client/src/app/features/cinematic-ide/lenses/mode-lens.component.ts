import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ModeLensSnapshot } from './lens.types';

/**
 * BNOS Commit 9b — Mode Lens.
 * Visualises the current render mode + transition history for the job.
 */
@Component({
  selector: 'bcp-mode-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="lens" data-bnos-lens-id="mode">
      <header><h3>Mode</h3></header>
      <ng-container *ngIf="snapshot; else noData">
        <div class="current">
          <span class="label">current</span>
          <span class="value mode-{{ snapshot.current }}">{{ snapshot.current }}</span>
        </div>
        <ul class="history" *ngIf="snapshot.history.length; else noHistory">
          <li *ngFor="let h of snapshot.history">
            <code>{{ h.atSeconds }}s</code> · {{ h.from }} → {{ h.to }}
          </li>
        </ul>
        <ng-template #noHistory><p class="hint">no transitions yet</p></ng-template>
      </ng-container>
      <ng-template #noData><p class="hint">— no data —</p></ng-template>
    </article>
  `,
  styles: [`
    .lens{border:1px solid #e5e5e5;border-radius:6px;padding:.75rem;background:#fff}
    .lens header h3{margin:0 0 .5rem;font:600 13px/1 system-ui;color:#333}
    .current{display:flex;gap:.5rem;align-items:baseline;margin-bottom:.5rem}
    .label{font:11px monospace;color:#888}
    .value{font:600 14px system-ui}
    .mode-cinematic{color:#059669}.mode-slideshow{color:#a16207}.mode-both{color:#7c3aed}
    .history{list-style:none;padding:0;margin:0;font:12px monospace;color:#555}
    .history li{padding:.15rem 0;border-top:1px dotted #eee}
    .hint{font:11px system-ui;color:#888;font-style:italic;margin:.25rem 0}
  `]
})
export class ModeLensComponent {
  @Input() snapshot: ModeLensSnapshot | null = null;
}
