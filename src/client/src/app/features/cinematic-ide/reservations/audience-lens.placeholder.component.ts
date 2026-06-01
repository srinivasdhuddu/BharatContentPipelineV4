import { Component } from '@angular/core';

/**
 * BNOS Commit 9a — AudienceLens placeholder (reserved Lens slot).
 *
 * RESERVATION FOR BNOS Commit 14 — Heuristic Audience Model + AudienceLens.
 * This Lens slot will visualize the deterministic AudienceState trajectory
 * (engagement / emotional resonance / cognitive load / fatigue) over the
 * Time Spine, with red zones for low-engagement / high-fatigue regions.
 *
 * Today: zero behaviour, static "Coming in BNOS C14" copy.
 *
 * See: docs/CRITIC_RESPONSE_2026-05-02.md §5
 */
@Component({
  selector: 'bcp-audience-lens-placeholder',
  standalone: true,
  template: `
    <article class="lens-placeholder" data-bnos-reservation="C14">
      <header>
        <span class="lens-icon" aria-hidden="true">👁</span>
        <h3>Audience Lens</h3>
        <span class="badge">Reserved · BNOS C14</span>
      </header>
      <p class="copy">
        Visualizes the viewer experience trajectory — engagement,
        emotional resonance, cognitive load, fatigue — once the
        Heuristic Audience Model lands in Commit 14.
      </p>
      <footer class="hint">Click-through to suggested fixes will activate when populated.</footer>
    </article>
  `,
  styles: [`
    .lens-placeholder{
      border:1px dashed #999;border-radius:6px;padding:.75rem 1rem;
      background:#fafafa;color:#555;font:13px/1.4 system-ui;
    }
    header{display:flex;align-items:center;gap:.5rem;margin-bottom:.5rem}
    h3{margin:0;font-size:14px;font-weight:600;color:#333}
    .badge{margin-left:auto;font-size:10px;padding:.1rem .5rem;
      border:1px solid #aaa;border-radius:999px;color:#888;background:#fff}
    .copy{margin:.25rem 0;color:#666}
    .hint{font-size:11px;color:#999;font-style:italic}
  `]
})
export class AudienceLensPlaceholderComponent {}
