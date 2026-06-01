import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';

/**
 * Slice 8 — WorldState diff drawer.
 * Renders a side-by-side view of two WorldState versions — layer keys whose
 * ContentHash differs are highlighted.
 */
@Component({
  selector: 'bcp-worldstate-diff',
  standalone: true,
  imports: [CommonModule],
  template: `
    <table class="diff">
      <tr><th>Layer</th><th>v{{ a?.version }}</th><th>v{{ b?.version }}</th></tr>
      <tr *ngFor="let k of keys" [class.changed]="differs(k)">
        <td>{{ k }}</td>
        <td>{{ summary(a?.[k]) }}</td>
        <td>{{ summary(b?.[k]) }}</td>
      </tr>
    </table>
  `,
  styles: [`
    .diff{border-collapse:collapse;width:100%}
    .diff td,.diff th{border:1px solid #ddd;padding:.25rem .5rem;font:12px/1.3 monospace}
    .diff tr.changed{background:#fff7dc}
  `]
})
export class WorldStateDiffComponent {
  @Input() a: any;
  @Input() b: any;
  keys = ['script', 'reasoning', 'continuity', 'style', 'plan', 'assets', 'timeline', 'renderIR'];

  differs(k: string) {
    const av = this.a?.[k], bv = this.b?.[k];
    return JSON.stringify(av ?? null) !== JSON.stringify(bv ?? null);
  }
  summary(v: any): string {
    if (v == null) return '—';
    if (typeof v === 'object') return `<${Object.keys(v).length} fields>`;
    return String(v);
  }
}
