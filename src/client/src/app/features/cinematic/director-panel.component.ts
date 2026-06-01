import { Component, Input, Output, EventEmitter } from '@angular/core';
import { CommonModule } from '@angular/common';

export interface DirectorSuggestion {
  id: string;
  kind: string;
  sceneId: string;
  rationale: string;
  parameters?: Record<string, string>;
}

/**
 * Slice 8 — Director Agent panel.
 * Lists suggestions served by TimelineService /api/timeline/director/suggest;
 * Accept posts to /director/accept which emits the DirectorEdit job event.
 */
@Component({
  selector: 'bcp-director-panel',
  standalone: true,
  imports: [CommonModule],
  template: `
    <ul class="director">
      <li *ngFor="let s of suggestions" [class.pending]="!accepted[s.id]">
        <div>
          <b>{{ s.kind }}</b>
          <small>· scene {{ s.sceneId }}</small>
          <p class="why">{{ s.rationale }}</p>
        </div>
        <button (click)="accept(s)" [disabled]="accepted[s.id]">
          {{ accepted[s.id] ? 'Accepted' : 'Accept' }}
        </button>
      </li>
    </ul>
  `,
  styles: [`
    .director{list-style:none;padding:0;margin:0;display:flex;flex-direction:column;gap:.25rem}
    .director li{display:flex;justify-content:space-between;align-items:center;
                 padding:.5rem .75rem;border:1px solid #ddd;border-radius:.4rem}
    .director li.pending{background:#fffbe8}
    .why{margin:.1rem 0 0;color:#555;font-size:.85rem}
  `]
})
export class DirectorPanelComponent {
  @Input() suggestions: DirectorSuggestion[] = [];
  @Output() acceptOne = new EventEmitter<DirectorSuggestion>();

  accepted: Record<string, boolean> = {};

  accept(s: DirectorSuggestion) {
    this.accepted[s.id] = true;
    this.acceptOne.emit(s);
  }
}
