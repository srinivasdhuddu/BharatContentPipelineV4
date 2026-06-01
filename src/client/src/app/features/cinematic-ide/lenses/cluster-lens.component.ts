import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ClusterLensSnapshot } from './lens.types';

/**
 * BNOS Commit 9b — Cluster Lens.
 * Groups characters / assets by cluster id. Each cluster gets its own card.
 */
@Component({
  selector: 'bcp-cluster-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="lens" data-bnos-lens-id="cluster">
      <header><h3>Cluster</h3></header>
      <ng-container *ngIf="snapshot && snapshot.nodes.length; else noData">
        <div class="clusters">
          <div class="cluster-card" *ngFor="let group of grouped()">
            <div class="cluster-head">
              <span class="cluster-id">{{ group.cluster }}</span>
              <span class="cluster-size">{{ group.nodes.length }}</span>
            </div>
            <ul>
              <li *ngFor="let n of group.nodes">
                <span class="dot" [style.opacity]="n.weight"></span>
                {{ n.label }}
              </li>
            </ul>
          </div>
        </div>
      </ng-container>
      <ng-template #noData><p class="hint">— no clusters formed —</p></ng-template>
    </article>
  `,
  styles: [`
    .lens{border:1px solid #e5e5e5;border-radius:6px;padding:.75rem;background:#fff}
    .lens header h3{margin:0 0 .5rem;font:600 13px/1 system-ui;color:#333}
    .clusters{display:flex;flex-wrap:wrap;gap:.5rem}
    .cluster-card{flex:1 1 140px;border:1px solid #eee;border-radius:4px;padding:.4rem;background:#fafafa}
    .cluster-head{display:flex;justify-content:space-between;font:11px monospace;color:#555;margin-bottom:.25rem}
    .cluster-size{color:#999}
    ul{list-style:none;padding:0;margin:0;font:12px system-ui}
    li{padding:.1rem 0;display:flex;align-items:center;gap:.35rem}
    .dot{width:6px;height:6px;border-radius:50%;background:#7c3aed}
    .hint{font:11px system-ui;color:#888;font-style:italic;margin:.25rem 0}
  `]
})
export class ClusterLensComponent {
  @Input() snapshot: ClusterLensSnapshot | null = null;

  /** Pure grouping — deterministic iteration order. */
  grouped(): ReadonlyArray<{ cluster: string; nodes: { id: string; label: string; weight: number }[] }> {
    if (!this.snapshot) return [];
    const map = new Map<string, { id: string; label: string; weight: number }[]>();
    for (const n of this.snapshot.nodes) {
      if (!map.has(n.cluster)) map.set(n.cluster, []);
      map.get(n.cluster)!.push({ id: n.id, label: n.label, weight: n.weight });
    }
    return Array.from(map.entries()).map(([cluster, nodes]) => ({ cluster, nodes }));
  }
}
