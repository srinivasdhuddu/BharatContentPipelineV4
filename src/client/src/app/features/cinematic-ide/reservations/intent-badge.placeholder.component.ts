import { Component } from '@angular/core';

/**
 * BNOS Commit 9a — IntentBadge placeholder (reserved slot).
 *
 * RESERVATION FOR BNOS Commit 13 — Intent Primitives Layer.
 * This placeholder lives in the Cinematic IDE Spine header and will be
 * populated with `NarrativeIntent` data (theme, core conflict, stakes,
 * urgency, emotional weight) once Commit 13 lands.
 *
 * Today: zero behaviour, static markup. Do NOT add logic here — it goes
 * in the real component shipped by Commit 13.
 *
 * See: docs/CRITIC_RESPONSE_2026-05-02.md §5
 */
@Component({
  selector: 'bcp-intent-badge-placeholder',
  standalone: true,
  template: `
    <span class="intent-badge intent-badge--placeholder"
          data-bnos-reservation="C13"
          title="Intent Primitives — coming in BNOS Commit 13">
      <span class="dot"></span>
      <span class="label">intent · pending</span>
    </span>
  `,
  styles: [`
    .intent-badge{
      display:inline-flex;align-items:center;gap:.4rem;
      padding:.15rem .55rem;border:1px dashed #888;border-radius:999px;
      font:11px/1.3 system-ui;color:#888;background:#fafafa;
    }
    .intent-badge--placeholder .dot{
      width:8px;height:8px;border-radius:50%;background:#ccc;
    }
  `]
})
export class IntentBadgePlaceholderComponent {}
