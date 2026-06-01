// UX.A.4 — Empty state primitive.
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'bharat-empty',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col items-center justify-center text-center p-8 gap-2"
         role="status">
      <div class="w-12 h-12 rounded-pill bg-elevated text-fg-subtle text-2xl flex items-center justify-center">
        {{ icon() }}
      </div>
      <h3 class="text-base font-semibold text-fg-primary">{{ title() }}</h3>
      @if (description()) {
        <p class="text-sm text-fg-muted max-w-sm">{{ description() }}</p>
      }
      <ng-content />
    </div>
  `,
})
export class BharatEmptyComponent {
  title = input.required<string>();
  description = input<string | null>(null);
  icon = input<string>('∅');
}
