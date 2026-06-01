import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';

import { BnosLensesSnapshot, ActionLensRow } from './lens.types';
import { ModeLensComponent } from './mode-lens.component';
import { QualityLensComponent } from './quality-lens.component';
import { RiskLensComponent } from './risk-lens.component';
import { BottleneckLensComponent } from './bottleneck-lens.component';
import { ClusterLensComponent } from './cluster-lens.component';
import { PrewarmLensComponent } from './prewarm-lens.component';
import { BudgetLensComponent } from './budget-lens.component';
import { HeatmapLensComponent } from './heatmap-lens.component';
import { ActionLensComponent } from './action-lens.component';

/**
 * BNOS Commit 9b — BNOS Lens Panel.
 *
 * Hosts the 9 BNOS Lenses (Mode · Quality · Risk · Bottleneck · Cluster ·
 * Prewarm · Budget · Heatmap · Action) inside the Cinematic IDE shell.
 * Pure layout — receives a single composite snapshot and forwards each
 * field to the matching lens.
 *
 * Wired into `cinematic-ide-shell.component.ts` as a new region BELOW the
 * existing 7 bcp-* slot grid, ABOVE the AudienceLens / ThreadLens reservations.
 *
 * Real data feed wiring lands in Commit 9c (SignalR BrainHub).
 */
@Component({
  selector: 'bcp-bnos-lenses-panel',
  standalone: true,
  imports: [
    CommonModule,
    ModeLensComponent,
    QualityLensComponent,
    RiskLensComponent,
    BottleneckLensComponent,
    ClusterLensComponent,
    PrewarmLensComponent,
    BudgetLensComponent,
    HeatmapLensComponent,
    ActionLensComponent,
  ],
  template: `
    <section class="bnos-lenses" data-bnos-region="bnos-lenses">
      <header class="panel-head">
        <h2>BNOS Lenses</h2>
        <span class="panel-sub">9 cognitive views · stub feed · live in C9c</span>
      </header>
      <div class="grid">
        <bcp-mode-lens       [snapshot]="snapshot?.mode       ?? null"></bcp-mode-lens>
        <bcp-quality-lens    [snapshot]="snapshot?.quality    ?? null"></bcp-quality-lens>
        <bcp-risk-lens       [snapshot]="snapshot?.risk       ?? null"></bcp-risk-lens>
        <bcp-bottleneck-lens [snapshot]="snapshot?.bottleneck ?? null"></bcp-bottleneck-lens>
        <bcp-cluster-lens    [snapshot]="snapshot?.cluster    ?? null"></bcp-cluster-lens>
        <bcp-prewarm-lens    [snapshot]="snapshot?.prewarm    ?? null"></bcp-prewarm-lens>
        <bcp-budget-lens     [snapshot]="snapshot?.budget     ?? null"></bcp-budget-lens>
        <bcp-heatmap-lens    [snapshot]="snapshot?.heatmap    ?? null"></bcp-heatmap-lens>
        <bcp-action-lens     [snapshot]="snapshot?.action     ?? null"
                             (invoked)="onAction($event)"></bcp-action-lens>
      </div>
    </section>
  `,
  styles: [`
    :host{display:block}
    .bnos-lenses{padding:.5rem 0;border-top:1px solid #e5e5e5;margin-top:.75rem}
    .panel-head{display:flex;align-items:baseline;justify-content:space-between;
      margin-bottom:.5rem;padding:0 .25rem}
    .panel-head h2{margin:0;font:600 13px/1 system-ui;color:#333;
      text-transform:uppercase;letter-spacing:.04em}
    .panel-sub{font:10px monospace;color:#999}
    .grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(280px,1fr));gap:.5rem}
  `]
})
export class BnosLensesPanelComponent {
  @Input() snapshot: BnosLensesSnapshot | null = null;

  /** Hook for Commit 9c — today just logs to console for visibility. */
  onAction(row: ActionLensRow): void {
    // eslint-disable-next-line no-console
    console.info('[BNOS C9b] action invoked (no-op until C9c)', row);
  }
}
