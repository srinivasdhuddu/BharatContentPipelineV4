import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RiskLensSnapshot } from './lens.types';

/**
 * BNOS Commit 9b — Risk Lens.
 * Severity-coloured list of risk flags + likelihood bars.
 */
@Component({
  selector: 'bcp-risk-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="lens" data-bnos-lens-id="risk">
      <header><h3>Risk</h3></header>
      <ng-container *ngIf="snapshot && snapshot.rows.length; else noData">
        <ul class="risk">
          <li *ngFor="let r of snapshot.rows" [class]="'sev-' + r.severity">
            <div class="row">
              <span class="flag">{{ r.flag }}</span>
              <span class="sev">{{ r.severity }}</span>
            </div>
            <div class="bar"><i [style.width.%]="r.likelihood * 100"></i></div>
            <p class="why">{{ r.description }}</p>
          </li>
        </ul>
      </ng-container>
      <ng-template #noData><p class="hint">— no risks flagged —</p></ng-template>
    </article>
  `,
  styles: [`
    .lens{border:1px solid #e5e5e5;border-radius:6px;padding:.75rem;background:#fff}
    .lens header h3{margin:0 0 .5rem;font:600 13px/1 system-ui;color:#333}
    .risk{list-style:none;padding:0;margin:0}
    .risk li{padding:.4rem 0;border-top:1px solid #eee}
    .row{display:flex;justify-content:space-between;align-items:baseline;font:12px system-ui}
    .flag{font-weight:600}
    .sev{font:10px monospace;text-transform:uppercase;padding:.05rem .3rem;border-radius:3px}
    .sev-low .sev{background:#f0fdf4;color:#166534}
    .sev-medium .sev{background:#fefce8;color:#854d0e}
    .sev-high .sev{background:#fff7ed;color:#9a3412}
    .sev-critical .sev{background:#fef2f2;color:#991b1b}
    .bar{height:4px;background:#f0f0f0;border-radius:2px;margin:.25rem 0;overflow:hidden}
    .bar i{display:block;height:100%;background:#888}
    .sev-critical .bar i{background:#dc2626}
    .sev-high .bar i{background:#ea580c}
    .sev-medium .bar i{background:#ca8a04}
    .sev-low .bar i{background:#16a34a}
    .why{margin:.15rem 0 0;font:11px system-ui;color:#666}
    .hint{font:11px system-ui;color:#888;font-style:italic;margin:.25rem 0}
  `]
})
export class RiskLensComponent {
  @Input() snapshot: RiskLensSnapshot | null = null;
}
