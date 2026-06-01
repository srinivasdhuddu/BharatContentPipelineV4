import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';

export interface TimelineTrack {
  lane: number;
  label: string;
  startMs: number;
  durMs: number;
  color?: string;
}

/**
 * Slice 8 — Timeline
 * SVG track visualisation. Audio waveforms should be supplied by a wavesurfer.js
 * overlay the parent lays on top of the voice/sfx/music tracks; this component
 * is a pure SVG skeleton that does not require external deps.
 */
@Component({
  selector: 'bcp-timeline',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="timeline">
      <svg [attr.width]="width" [attr.height]="laneCount * laneH">
        <g *ngFor="let t of tracks">
          <rect
            [attr.x]="px(t.startMs)"
            [attr.y]="t.lane * laneH + 2"
            [attr.width]="Math.max(2, px(t.durMs))"
            [attr.height]="laneH - 4"
            [attr.fill]="t.color ?? '#6cf'"
            rx="3" />
          <text [attr.x]="px(t.startMs) + 4" [attr.y]="t.lane * laneH + 14"
                font-size="10" fill="#111">{{ t.label }}</text>
        </g>
      </svg>
    </div>
  `,
  styles: [`.timeline{background:#f6f6f6;border:1px solid #ddd;overflow-x:auto}`]
})
export class TimelineComponent {
  @Input() tracks: TimelineTrack[] = [];
  @Input() totalMs = 10_000;
  @Input() width = 1200;
  @Input() laneH = 22;
  @Input() laneCount = 11;
  Math = Math;

  px(ms: number) { return (ms / Math.max(1, this.totalMs)) * this.width; }
}
