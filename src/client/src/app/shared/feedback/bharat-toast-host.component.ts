// UX.A.5 — Toast host. Mounted once at shell level; subscribes to ToastService.
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ToastService } from './toast.service';

@Component({
  selector: 'bharat-toast-host',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div role="region" aria-label="Notifications" aria-live="polite"
         class="fixed top-4 right-4 z-[100] flex flex-col gap-2 max-w-sm w-full pointer-events-none">
      @for (t of toasts.toasts(); track t.id) {
        <div role="status"
             class="rounded-lg shadow-md p-4 pr-10 text-sm pointer-events-auto bg-surface border"
             [class.border-success]="t.kind === 'success'"
             [class.border-info]="t.kind === 'info'"
             [class.border-warning]="t.kind === 'warn'"
             [class.border-danger]="t.kind === 'error'">
          <div class="flex flex-col gap-1">
            <strong class="text-fg-primary">{{ t.title }}</strong>
            @if (t.message) { <span class="text-fg-muted">{{ t.message }}</span> }
          </div>
          <button type="button"
                  (click)="toasts.dismiss(t.id)"
                  aria-label="Dismiss"
                  class="absolute top-2 right-2 text-fg-subtle hover:text-fg-primary">×</button>
        </div>
      }
    </div>
  `,
  styles: [`:host > div > div { position: relative; }`],
})
export class BharatToastHostComponent {
  protected readonly toasts = inject(ToastService);
}
