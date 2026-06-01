// UX.A.6 — Theme toggle UI control (drop into the top bar).
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ThemeService } from './theme.service';

@Component({
  selector: 'bharat-theme-toggle',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div role="radiogroup" aria-label="Theme" class="inline-flex rounded-pill bg-elevated p-0.5 text-xs">
      <button type="button" role="radio" [attr.aria-checked]="theme.mode() === 'light'"
              (click)="theme.set('light')"
              class="px-3 py-1 rounded-pill"
              [class.bg-surface]="theme.mode() === 'light'">Light</button>
      <button type="button" role="radio" [attr.aria-checked]="theme.mode() === 'dark'"
              (click)="theme.set('dark')"
              class="px-3 py-1 rounded-pill"
              [class.bg-surface]="theme.mode() === 'dark'">Dark</button>
      <button type="button" role="radio" [attr.aria-checked]="theme.mode() === 'system'"
              (click)="theme.set('system')"
              class="px-3 py-1 rounded-pill"
              [class.bg-surface]="theme.mode() === 'system'">System</button>
    </div>
  `,
})
export class BharatThemeToggleComponent {
  protected readonly theme = inject(ThemeService);
}
