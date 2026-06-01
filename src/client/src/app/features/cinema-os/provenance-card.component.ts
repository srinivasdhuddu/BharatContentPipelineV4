// Cinema OS · A.9 KAN-11 — Provenance card.
// Surfaces the deterministic hash + render-tier provenance so operators can
// confirm a render is reproducible byte-for-byte.

import { Component, input } from '@angular/core';
import { CommonModule } from '@angular/common';

@Component({
  selector: 'provenance-card',
  standalone: true,
  imports: [CommonModule],
  template: `
  <aside class="prov" *ngIf="planHash() || scriptId()">
    <h4>Provenance</h4>
    <dl>
      <dt>Script</dt>            <dd><code>{{ scriptId() ?? '—' }}</code></dd>
      <dt>Cognitive bundle</dt>  <dd><code class="hash" [title]="planHash() ?? ''">{{ shortHash() }}</code></dd>
      <dt>Render mode</dt>       <dd>{{ renderMode() }}</dd>
      <dt>Render tier</dt>       <dd>{{ renderTier() }}</dd>
    </dl>
    <p class="note">Same hash + same tier &rArr; byte-identical render.</p>
  </aside>`,
  styles: [`
    .prov { background:#18181d; border:1px solid #26262c; border-radius:12px; padding:1rem; }
    h4 { margin:0 0 .4rem; }
    dl { display:grid; grid-template-columns:8rem 1fr; gap:.25rem .75rem; margin:0; font-size:.85rem; }
    dt { color:#9a9aa2; }
    dd { margin:0; }
    .hash { font-variant-numeric:tabular-nums; cursor:help; }
    .note { color:#9a9aa2; font-size:.78rem; margin:.5rem 0 0; }
  `]
})
export class ProvenanceCardComponent {
  readonly planHash = input<string | null>(null);
  readonly scriptId = input<string | null>(null);
  readonly renderMode = input<string>('Auto');
  readonly renderTier = input<string>('CinemaX');

  shortHash() {
    const h = this.planHash();
    return h ? `${h.substring(0, 16)}…` : '—';
  }
}
