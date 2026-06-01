import { Component, Input, Output, EventEmitter, signal } from '@angular/core';
import { CommonModule } from '@angular/common';

export interface StyleChoice {
  id: string;
  artStyle: string;
  colorPalette: string;
  lineStyle: string;
  textureStyle: string;
}

/**
 * Slice 8 — StylePicker
 * Posts to StyleService /api/style/lock to produce a deterministic StyleProfile.
 * The returned ContentHash becomes part of every asset prompt.
 */
@Component({
  selector: 'bcp-style-picker',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="style-picker">
      <div *ngFor="let c of choices" class="card" [class.active]="c.id === selected()"
           (click)="pick(c)">
        <b>{{ c.artStyle }}</b>
        <small>{{ c.colorPalette }} · {{ c.textureStyle }}</small>
      </div>
    </div>
  `,
  styles: [`
    .style-picker{display:flex;gap:.5rem;flex-wrap:wrap}
    .card{padding:.75rem;border:1px solid #ccc;border-radius:.5rem;cursor:pointer;min-width:12rem}
    .card.active{border-color:#0a7;box-shadow:0 0 0 2px #0a7 inset}
    .card b{display:block}
    .card small{color:#555}
  `]
})
export class StylePickerComponent {
  @Input() choices: StyleChoice[] = [];
  @Output() locked = new EventEmitter<StyleChoice>();

  selected = signal<string | null>(null);

  pick(c: StyleChoice) {
    this.selected.set(c.id);
    this.locked.emit(c);
  }
}
