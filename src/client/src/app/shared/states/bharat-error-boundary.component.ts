// UX.A.4 — Error boundary for data-loading panels.
// Pages wrap their data-fetch result in this to render a recoverable error UI.
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

@Component({
  selector: 'bharat-error-boundary',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div role="alert" class="flex flex-col items-center justify-center text-center p-8 gap-3
                              border border-danger/40 rounded-lg bg-danger/10 text-fg-primary">
      <h3 class="text-base font-semibold text-danger">{{ title() }}</h3>
      @if (message()) {
        <p class="text-sm text-fg-muted max-w-md">{{ message() }}</p>
      }
      @if (correlationId()) {
        <p class="text-xs text-fg-subtle font-mono">Correlation: {{ correlationId() }}</p>
      }
      @if (canRetry()) {
        <button type="button"
                (click)="retried.emit()"
                class="px-3 py-1 text-sm rounded bg-danger text-white hover:opacity-90">
          Retry
        </button>
      }
    </div>
  `,
})
export class BharatErrorBoundaryComponent {
  title = input<string>('Something went wrong');
  message = input<string | null>(null);
  correlationId = input<string | null>(null);
  canRetry = input(true);
  retried = output<void>();
}
