// UX.A.1 — Bharat Button (signals-based, design-token-driven).
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

export type BharatButtonVariant = 'primary' | 'secondary' | 'ghost' | 'danger';
export type BharatButtonSize = 'sm' | 'md' | 'lg';

@Component({
  selector: 'bharat-button',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      [type]="type()"
      [disabled]="disabled() || loading()"
      [attr.aria-busy]="loading() ? 'true' : null"
      [class]="classes()"
      (click)="pressed.emit($event)">
      @if (loading()) {
        <span class="inline-block h-3 w-3 animate-spin rounded-pill border-2 border-current border-r-transparent" aria-hidden="true"></span>
      }
      <ng-content />
    </button>
  `,
})
export class BharatButtonComponent {
  variant = input<BharatButtonVariant>('primary');
  size = input<BharatButtonSize>('md');
  type = input<'button' | 'submit' | 'reset'>('button');
  disabled = input(false);
  loading = input(false);
  pressed = output<MouseEvent>();

  protected classes = computed(() => {
    const base =
      'inline-flex items-center justify-center gap-2 rounded font-medium ' +
      'transition-colors duration-fast ease-standard ' +
      'focus-visible:outline focus-visible:outline-2 focus-visible:outline-saffron-500 ' +
      'disabled:cursor-not-allowed disabled:opacity-50';
    const sizes: Record<BharatButtonSize, string> = {
      sm: 'px-3 py-1 text-xs',
      md: 'px-4 py-2 text-sm',
      lg: 'px-6 py-3 text-base',
    };
    const variants: Record<BharatButtonVariant, string> = {
      primary:   'bg-saffron-500 text-white hover:bg-saffron-600 active:bg-saffron-700',
      secondary: 'bg-elevated text-fg-primary hover:bg-surface border border-border',
      ghost:     'bg-transparent text-fg-primary hover:bg-elevated',
      danger:    'bg-danger text-white hover:opacity-90',
    };
    return `${base} ${sizes[this.size()]} ${variants[this.variant()]}`;
  });
}
