// UX.A.1 — Bharat Select.
import { ChangeDetectionStrategy, Component, forwardRef, input, model } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

export interface BharatSelectOption<T = string> {
  value: T;
  label: string;
  disabled?: boolean;
}

@Component({
  selector: 'bharat-select',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => BharatSelectComponent), multi: true }],
  template: `
    <label class="flex flex-col gap-1">
      @if (label()) {
        <span class="text-xs font-medium text-fg-muted">{{ label() }}</span>
      }
      <select
        [disabled]="disabled()"
        [value]="value()"
        (change)="onChange($event)"
        (blur)="onTouched()"
        class="rounded bg-canvas border border-border px-3 py-2 text-sm text-fg-primary
               focus:outline-none focus:ring-2 focus:ring-saffron-500 disabled:opacity-50">
        @for (opt of options(); track opt.value) {
          <option [value]="opt.value" [disabled]="!!opt.disabled">{{ opt.label }}</option>
        }
      </select>
    </label>
  `,
})
export class BharatSelectComponent implements ControlValueAccessor {
  label = input<string | null>(null);
  options = input<BharatSelectOption[]>([]);
  disabled = model(false);
  value = model<string>('');

  private cb: (v: string) => void = () => {};
  protected onTouched: () => void = () => {};

  writeValue(v: string): void { this.value.set(v ?? ''); }
  registerOnChange(fn: (v: string) => void): void { this.cb = fn; }
  registerOnTouched(fn: () => void): void { this.onTouched = fn; }
  setDisabledState(isDisabled: boolean): void { this.disabled.set(isDisabled); }

  protected onChange(e: Event): void {
    const v = (e.target as HTMLSelectElement).value;
    this.value.set(v);
    this.cb(v);
  }
}
