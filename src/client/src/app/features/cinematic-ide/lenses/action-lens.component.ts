import { Component, Input, Output, EventEmitter } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActionLensSnapshot, ActionLensRow } from './lens.types';

/**
 * BNOS Commit 9b — Action Lens.
 * Pending operator actions (mutate / review / rerender / park) emerging from
 * the self-correction loop (Commit 8c). Click → emits the row to parent;
 * actual dispatching is wired later by Commit 9c (BrainHub).
 */
@Component({
  selector: 'bcp-action-lens',
  standalone: true,
  imports: [CommonModule],
  template: `
    <article class="lens" data-bnos-lens-id="action">
      <header><h3>Action</h3></header>
      <ng-container *ngIf="snapshot && snapshot.rows.length; else noData">
        <ul>
          <li *ngFor="let r of snapshot.rows" [class]="'kind-' + r.kind">
            <button type="button" (click)="invoked.emit(r)" [attr.data-bnos-action-id]="r.id">
              <span class="kind">{{ r.kind }}</span>
              <span class="iter">i{{ r.iteration }}</span>
              <span class="reason">{{ r.reason }}</span>
            </button>
          </li>
        </ul>
      </ng-container>
      <ng-template #noData><p class="hint">— no pending actions —</p></ng-template>
    </article>
  `,
  styles: [`
    .lens{border:1px solid #e5e5e5;border-radius:6px;padding:.75rem;background:#fff}
    .lens header h3{margin:0 0 .5rem;font:600 13px/1 system-ui;color:#333}
    ul{list-style:none;padding:0;margin:0}
    li{padding:.15rem 0}
    button{display:flex;width:100%;gap:.5rem;align-items:baseline;
      background:none;border:1px solid #eee;border-radius:4px;padding:.35rem .5rem;
      cursor:pointer;text-align:left;font:12px system-ui;color:#333}
    button:hover{background:#fafafa;border-color:#ccc}
    .kind{font:10px monospace;text-transform:uppercase;padding:.05rem .35rem;border-radius:3px;background:#f0f0f0}
    .kind-mutate .kind{background:#e0e7ff;color:#3730a3}
    .kind-review .kind{background:#fef3c7;color:#854d0e}
    .kind-rerender .kind{background:#dcfce7;color:#166534}
    .kind-park .kind{background:#fee2e2;color:#991b1b}
    .iter{font:10px monospace;color:#888}
    .reason{flex:1}
    .hint{font:11px system-ui;color:#888;font-style:italic;margin:.25rem 0}
  `]
})
export class ActionLensComponent {
  @Input() snapshot: ActionLensSnapshot | null = null;
  @Output() invoked = new EventEmitter<ActionLensRow>();
}
