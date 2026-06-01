// Cinema OS · A.9 KAN-11 — Analyzer graphs.
// SVG-only sparkline + bar charts. No chart-lib dep.

import { Component, computed, input } from '@angular/core';
import { CommonModule } from '@angular/common';
import type { ScriptAnalysis } from './cinema-workspace.state';

@Component({
  selector: 'analyzer-graphs',
  standalone: true,
  imports: [CommonModule],
  template: `
  <section class="analyzer">
    <header>
      <h3>Script Analysis</h3>
      <span class="meta">
        {{ a().totalBeats }} beats · {{ a().totalScenes }} scenes ·
        {{ a().totalDurationSec | number:'1.0-1' }}s ·
        dialogue {{ (a().dialogueRatio * 100) | number:'1.0-0' }}%
      </span>
    </header>

    <div class="grid">
      <figure>
        <figcaption>Beat density (BPM)</figcaption>
        <svg [attr.viewBox]="'0 0 ' + W + ' ' + H" preserveAspectRatio="none">
          <polyline [attr.points]="density()" fill="none" stroke="#7e7eff" stroke-width="2"/>
        </svg>
      </figure>

      <figure>
        <figcaption>Emotion intensity arc</figcaption>
        <svg [attr.viewBox]="'0 0 ' + W + ' ' + H" preserveAspectRatio="none">
          <polyline [attr.points]="emotion()" fill="none" stroke="#ff9b6a" stroke-width="2"/>
        </svg>
      </figure>

      <figure>
        <figcaption>Speaker balance</figcaption>
        <ul class="bars">
          <li *ngFor="let s of a().speakerBalance">
            <span class="bars__name">{{ s.speaker }}</span>
            <span class="bars__bar"><span class="bars__fill" [style.width.%]="s.share * 100"></span></span>
            <span class="bars__pct">{{ (s.share * 100) | number:'1.0-0' }}%</span>
          </li>
        </ul>
      </figure>

      <figure>
        <figcaption>Pacing per scene</figcaption>
        <ul class="pacing">
          <li *ngFor="let p of a().pacing">
            {{ p.sceneId }} · {{ p.beatCount }} beats · avg {{ p.avgBeatSec | number:'1.0-1' }}s
          </li>
        </ul>
      </figure>
    </div>
  </section>`,
  styles: [`
    .analyzer { background:#18181d; border:1px solid #26262c; border-radius:12px; padding:1rem; }
    header { display:flex; align-items:baseline; justify-content:space-between; gap:1rem; }
    header h3 { margin:0 0 .5rem; }
    header .meta { color:#9a9aa2; font-size:.85rem; }
    .grid { display:grid; grid-template-columns:1fr 1fr; gap:1rem; }
    figure { margin:0; background:#0f0f13; border:1px solid #26262c; border-radius:8px; padding:.6rem; }
    figcaption { color:#c8c8d0; font-size:.8rem; margin-bottom:.4rem; }
    svg { width:100%; height:80px; display:block; }
    .bars, .pacing { list-style:none; margin:0; padding:0; font-size:.85rem; }
    .bars li { display:grid; grid-template-columns:6rem 1fr 3rem; gap:.4rem; align-items:center; padding:.15rem 0; }
    .bars__bar { background:#2a2a2f; border-radius:4px; height:8px; overflow:hidden; }
    .bars__fill { display:block; height:100%; background:#2b2bd6; }
    .bars__pct { text-align:right; color:#9a9aa2; }
    .pacing li { padding:.15rem 0; color:#c8c8d0; }
  `]
})
export class AnalyzerGraphsComponent {
  readonly analysis = input.required<ScriptAnalysis>();
  readonly W = 320;
  readonly H = 80;

  // input.required is a signal — wrap for cleaner template usage.
  a = computed(() => this.analysis());

  density = computed(() => {
    const d = this.a().density;
    if (!d.length) return '';
    const maxBpm = Math.max(1, ...d.map(p => p.beatsPerMin));
    const totalT = Math.max(1, d[d.length - 1].tSec);
    return d.map(p => {
      const x = (p.tSec / totalT) * this.W;
      const y = this.H - (p.beatsPerMin / maxBpm) * (this.H - 4) - 2;
      return `${x.toFixed(1)},${y.toFixed(1)}`;
    }).join(' ');
  });

  emotion = computed(() => {
    const e = this.a().emotionArc;
    if (!e.length) return '';
    const totalT = Math.max(1, e[e.length - 1].tSec);
    return e.map(p => {
      const x = (p.tSec / totalT) * this.W;
      const y = this.H - p.intensity * (this.H - 4) - 2;
      return `${x.toFixed(1)},${y.toFixed(1)}`;
    }).join(' ');
  });
}
