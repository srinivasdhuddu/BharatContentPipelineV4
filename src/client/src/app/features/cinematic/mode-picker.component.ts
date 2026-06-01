import { Component, Input, Output, EventEmitter, signal } from '@angular/core';
import { CommonModule } from '@angular/common';

/**
 * Slice 8 — ModePicker
 * Lets the operator flip between Slideshow (Shotstack legacy) and Cinematic (V3.1)
 * RenderMode. The choice is posted through OrchestratorService and gated by the
 * orchestrator reducer so only one render path runs per job.
 */
@Component({
  selector: 'bcp-mode-picker',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="mode-picker">
      <label>Render mode:</label>
      <select [value]="mode()" (change)="onChange($any($event.target).value)">
        <option value="slideshow">Slideshow (Shotstack)</option>
        <option value="cinematic">Cinematic (V3.1)</option>
        <option value="both">Both (dual-publish)</option>
      </select>
    </div>
  `,
  styles: [`.mode-picker{display:flex;gap:.5rem;align-items:center}`]
})
export class ModePickerComponent {
  @Input() initial: 'slideshow' | 'cinematic' | 'both' = 'slideshow';
  @Output() changed = new EventEmitter<'slideshow' | 'cinematic' | 'both'>();

  mode = signal<'slideshow' | 'cinematic' | 'both'>(this.initial);

  onChange(v: 'slideshow' | 'cinematic' | 'both') {
    this.mode.set(v);
    this.changed.emit(v);
  }
}
