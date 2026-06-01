// Cinema OS · A.9 KAN-11 — ShotPlan strip.
// One row per shot. Engine selector triggers per-shot override (changes hash).

import { Component, EventEmitter, Output, computed, input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import type { ShotEntry, ShotPlan } from './cinema-workspace.state';

const ENGINES: ShotEntry['engine'][] = [
  'Parallax2_5D', 'Cinematic3D', 'TalkingCharacter2D', 'TalkingCharacter3D', 'Slideshow'
];

@Component({
  selector: 'shot-plan-strip',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
  <section class="strip">
    <header>
      <h3>ShotPlan · {{ p().shots.length }} shots · {{ p().totalDurationSec | number:'1.0-1' }}s</h3>
      <code class="hash" [title]="p().cognitiveBundleHash">
        hash {{ p().cognitiveBundleHash.substring(0, 12) }}…
      </code>
    </header>

    <ol class="shots">
      <li *ngFor="let s of p().shots; trackBy: trackByIndex" class="shot">
        <span class="shot__idx">#{{ s.index + 1 }}</span>
        <div class="shot__meta">
          <span class="shot__beat">{{ s.beatId }}</span>
          <span class="shot__shot">{{ s.shot }} · {{ s.lens }} · {{ s.camera }}</span>
          <span class="shot__lighting">{{ s.lighting }} · {{ s.bgmMood }} · cut {{ s.cutToNext }}</span>
          <span class="shot__dialogue" *ngIf="s.dialogue">"{{ s.dialogue }}"</span>
        </div>
        <span class="shot__dur">{{ s.durationSec | number:'1.0-1' }}s</span>
        <select class="shot__engine"
                [ngModel]="s.engine"
                (ngModelChange)="overrideEngine.emit({ beatId: s.beatId, engine: $event })">
          <option *ngFor="let e of engines" [ngValue]="e">{{ e }}</option>
        </select>
      </li>
    </ol>
  </section>`,
  styles: [`
    .strip { background:#18181d; border:1px solid #26262c; border-radius:12px; padding:1rem; }
    header { display:flex; align-items:baseline; justify-content:space-between; gap:1rem; margin-bottom:.5rem; }
    header h3 { margin:0; }
    .hash { color:#9a9aa2; font-size:.8rem; cursor:help; }
    .shots { list-style:none; margin:0; padding:0; display:flex; flex-direction:column; gap:.4rem; }
    .shot { display:grid; grid-template-columns:2rem 1fr 4rem 11rem; gap:.6rem; align-items:center; background:#0f0f13; border:1px solid #26262c; border-radius:8px; padding:.5rem .6rem; }
    .shot__idx { color:#9a9aa2; font-variant-numeric:tabular-nums; }
    .shot__meta { display:flex; flex-direction:column; gap:.1rem; min-width:0; }
    .shot__beat { font-weight:500; }
    .shot__shot, .shot__lighting { color:#c8c8d0; font-size:.8rem; }
    .shot__dialogue { color:#9a9aa2; font-size:.78rem; font-style:italic; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
    .shot__dur { color:#c8c8d0; font-variant-numeric:tabular-nums; text-align:right; }
    .shot__engine { background:#0f0f13; border:1px solid #2a2a2f; color:#e8e8ea; border-radius:6px; padding:.3rem .4rem; }
  `]
})
export class ShotPlanStripComponent {
  readonly plan = input.required<ShotPlan>();
  @Output() overrideEngine = new EventEmitter<{ beatId: string; engine: string }>();

  readonly engines = ENGINES;
  p = computed(() => this.plan());

  trackByIndex(_: number, s: ShotEntry) { return s.index; }
}
