// UX.A.1 — Bharat Card (token-driven container with optional header/footer slots).
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'bharat-card',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section
      class="rounded-lg bg-surface border border-border shadow-sm overflow-hidden"
      [attr.aria-label]="ariaLabel() || null">
      @if (heading()) {
        <header class="px-6 py-4 border-b border-border">
          <h2 class="text-lg font-semibold text-fg-primary">{{ heading() }}</h2>
          @if (subheading()) {
            <p class="text-sm text-fg-muted mt-1">{{ subheading() }}</p>
          }
        </header>
      }
      <div [class]="paddless() ? '' : 'px-6 py-4'">
        <ng-content />
      </div>
      <ng-content select="[card-footer]" />
    </section>
  `,
})
export class BharatCardComponent {
  heading = input<string | null>(null);
  subheading = input<string | null>(null);
  ariaLabel = input<string | null>(null);
  paddless = input(false);
}
