// UX.A.1 — Bharat Input (signals-based, ControlValueAccessor for forms).
import { ChangeDetectionStrategy, Component, forwardRef, input, model } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

@Component({
  selector: 'bharat-input',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => BharatInputComponent), multi: true }],
  template: `
    <label class="flex flex-col gap-1">
      @if (label()) {
        <span class="text-xs font-medium text-fg-muted">{{ label() }}</span>
      }
      <input
        [type]="type()"
        [placeholder]="placeholder()"
        [disabled]="disabled()"
        [value]="value()"
        [attr.aria-invalid]="invalid() ? 'true' : null"
        [attr.aria-describedby]="errorMessage() ? helpId : null"
        (input)="onInput($event)"
        (blur)="onTouched()"
        class="w-full rounded bg-canvas border border-border px-3 py-2 text-sm text-fg-primary
               placeholder:text-fg-subtle focus:outline-none focus:ring-2 focus:ring-saffron-500
               disabled:opacity-50 transition-colors duration-fast" />
      @if (errorMessage()) {
        <span [id]="helpId" class="text-xs text-danger">{{ errorMessage() }}</span>
      }
    </label>
  `,
})
export class BharatInputComponent implements ControlValueAccessor {
  label = input<string | null>(null);
  placeholder = input('');
  type = input<'text' | 'email' | 'password' | 'number' | 'search' | 'url'>('text');
  errorMessage = input<string | null>(null);
  invalid = input(false);
  disabled = model(false);
  value = model<string>('');
  protected helpId = `bharat-input-help-${Math.random().toString(36).slice(2, 8)}`;

  private onChange: (v: string) => void = () => {};
  protected onTouched: () => void = () => {};

  writeValue(v: string): void { this.value.set(v ?? ''); }
  registerOnChange(fn: (v: string) => void): void { this.onChange = fn; }
  registerOnTouched(fn: () => void): void { this.onTouched = fn; }
  setDisabledState(isDisabled: boolean): void { this.disabled.set(isDisabled); }

  protected onInput(e: Event): void {
    const v = (e.target as HTMLInputElement).value;
    this.value.set(v);
    this.onChange(v);
  }
}
