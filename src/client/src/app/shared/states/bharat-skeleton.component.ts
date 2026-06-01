// UX.A.4 — Skeleton placeholder for loading states.
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'bharat-skeleton',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div
      class="animate-pulse rounded bg-elevated"
      [style.height]="height()"
      [style.width]="width()"
      [attr.aria-busy]="'true'"
      role="status"
      [attr.aria-label]="ariaLabel()"></div>
  `,
})
export class BharatSkeletonComponent {
  width = input<string>('100%');
  height = input<string>('1rem');
  ariaLabel = input<string>('Loading…');
}
