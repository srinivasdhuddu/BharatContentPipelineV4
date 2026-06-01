// UX.A.1 — Bharat Toggle (accessible switch).
import { ChangeDetectionStrategy, Component, forwardRef, input, model } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

@Component({
  selector: 'bharat-toggle',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => BharatToggleComponent), multi: true }],
  template: `
    <button
      type="button"
      role="switch"
      [attr.aria-checked]="checked()"
      [disabled]="disabled()"
      (click)="toggle()"
      class="inline-flex items-center gap-2 focus-visible:outline focus-visible:outline-2 focus-visible:outline-saffron-500 disabled:opacity-50">
      <span
        class="inline-block w-10 h-5 rounded-pill transition-colors duration-fast"
        [class.bg-saffron-500]="checked()"
        [class.bg-elevated]="!checked()">
        <span
          class="inline-block w-4 h-4 mt-0.5 ml-0.5 rounded-pill bg-white shadow-sm transition-transform duration-fast"
          [style.transform]="checked() ? 'translateX(20px)' : 'translateX(0)'"></span>
      </span>
      @if (label()) {
        <span class="text-sm text-fg-primary">{{ label() }}</span>
      }
    </button>
  `,
})
export class BharatToggleComponent implements ControlValueAccessor {
  label = input<string | null>(null);
  disabled = model(false);
  checked = model(false);

  private cb: (v: boolean) => void = () => {};
  protected onTouched: () => void = () => {};

  writeValue(v: boolean): void { this.checked.set(!!v); }
  registerOnChange(fn: (v: boolean) => void): void { this.cb = fn; }
  registerOnTouched(fn: () => void): void { this.onTouched = fn; }
  setDisabledState(isDisabled: boolean): void { this.disabled.set(isDisabled); }

  protected toggle(): void {
    if (this.disabled()) return;
    const next = !this.checked();
    this.checked.set(next);
    this.cb(next);
    this.onTouched();
  }
}
