// UX.A.1 — Bharat Tabs (signals-based, keyboard-accessible).
import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';

export interface BharatTab { id: string; label: string; disabled?: boolean; }

@Component({
  selector: 'bharat-tabs',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div role="tablist" class="flex gap-1 border-b border-border" (keydown)="onKey($event)">
      @for (tab of tabs(); track tab.id) {
        <button
          role="tab"
          [id]="'tab-' + tab.id"
          [attr.aria-selected]="active() === tab.id"
          [attr.aria-controls]="'panel-' + tab.id"
          [tabindex]="active() === tab.id ? 0 : -1"
          [disabled]="!!tab.disabled"
          (click)="select(tab.id)"
          class="px-4 py-2 text-sm border-b-2 transition-colors duration-fast disabled:opacity-50"
          [class.border-saffron-500]="active() === tab.id"
          [class.text-saffron-500]="active() === tab.id"
          [class.border-transparent]="active() !== tab.id"
          [class.text-fg-muted]="active() !== tab.id">
          {{ tab.label }}
        </button>
      }
    </div>
  `,
})
export class BharatTabsComponent {
  tabs = input<BharatTab[]>([]);
  active = model<string>('');

  protected select(id: string): void {
    const tab = this.tabs().find(t => t.id === id);
    if (tab && !tab.disabled) this.active.set(id);
  }

  protected onKey(e: KeyboardEvent): void {
    const ids = this.tabs().filter(t => !t.disabled).map(t => t.id);
    const cur = ids.indexOf(this.active());
    if (e.key === 'ArrowRight' && cur >= 0) {
      e.preventDefault();
      this.select(ids[(cur + 1) % ids.length]);
    } else if (e.key === 'ArrowLeft' && cur >= 0) {
      e.preventDefault();
      this.select(ids[(cur - 1 + ids.length) % ids.length]);
    }
  }
}
