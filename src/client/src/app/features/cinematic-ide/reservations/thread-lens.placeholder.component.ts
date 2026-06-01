import { Component } from '@angular/core';

/**
 * BNOS Commit 9a — ThreadLens placeholder (reserved Lens slot).
 *
 * RESERVATION FOR BNOS Commit 15 — Narrative Memory Graph.
 * This Lens slot will visualize the Setup/Payoff Ledger as a thread map
 * over the Time Spine — red = open thread, green = resolved, amber =
 * at-risk (approaching expected payoff window with no resolution).
 *
 * Today: zero behaviour, static "Coming in BNOS C15" copy.
 *
 * See: docs/CRITIC_RESPONSE_2026-05-02.md §5
 */
@Component({
  selector: 'bcp-thread-lens-placeholder',
  standalone: true,
  template: `
    <article class="lens-placeholder" data-bnos-reservation="C15">
      <header>
        <span class="lens-icon" aria-hidden="true">🧵</span>
        <h3>Thread Lens</h3>
        <span class="badge">Reserved · BNOS C15</span>
      </header>
      <p class="copy">
        Tracks setups, payoffs, and unresolved foreshadowing across the
        timeline. Chekhov's gun becomes detectable once the Narrative
        Memory Graph lands in Commit 15.
      </p>
      <footer class="hint">Open / resolved / at-risk threads will overlay on the Time Spine when populated.</footer>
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
export class ThreadLensPlaceholderComponent {}
