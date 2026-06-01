import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ParallaxService, ParallaxPlanResponse } from '../../core/services/parallax.service';

/**
 * INNOVATION-LOCK Phase 4 — Parallax Inspector.
 *
 * Visible proof of DoD #6 (depth-driven 2.5D motion + Markov-paced shot
 * lengths). Renders per-shot layer fractions, Markov state, duration
 * and the manifest hash; same seed -> same hash.
 */
@Component({
  selector: 'app-parallax-inspector',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
  <div class="max-w-5xl mx-auto px-4 py-6 space-y-6" data-test="parallax-inspector-root">
    <header class="flex items-center justify-between">
      <div>
        <div class="inline-flex items-center gap-2 px-2.5 py-0.5 rounded-full bg-white/5 border border-white/10 mb-1.5">
          <span class="w-1.5 h-1.5 rounded-full bg-cyan-400 animate-pulse"></span>
          <span class="text-[10px] font-medium uppercase tracking-widest text-slate-300">Phase 4 · 2.5D Parallax</span>
        </div>
        <h1 class="text-2xl sm:text-3xl font-bold bg-gradient-to-r from-white via-cyan-100 to-emerald-200 bg-clip-text text-transparent">
          Depth-driven Parallax Inspector
        </h1>
        <p class="text-slate-400 text-sm mt-1">
          Markov-paced shot lengths · Catmull-Rom camera spline · per-layer parallax displacement.
        </p>
      </div>
      <a routerLink="/" class="text-slate-400 hover:text-white text-sm">← Home</a>
    </header>

    <section class="p-4 rounded-xl border border-white/10 bg-slate-900/40 space-y-3">
      <div class="grid grid-cols-1 sm:grid-cols-3 gap-2">
        <label class="flex flex-col gap-1">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Job ID</span>
          <input class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                 [(ngModel)]="form.jobId" data-test="form-job" />
        </label>
        <label class="flex flex-col gap-1">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Seed</span>
          <input type="number" class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                 [(ngModel)]="form.seed" data-test="form-seed" />
        </label>
        <label class="flex flex-col gap-1">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Prompts (comma)</span>
          <input class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                 [(ngModel)]="form.prompts" data-test="form-prompts" />
        </label>
      </div>
      <button (click)="run()" data-test="btn-plan"
        class="bg-cyan-500/15 border border-cyan-400/30 text-cyan-200 hover:bg-cyan-500/25 rounded px-3 py-1.5 text-sm font-medium">
        Plan parallax
      </button>
    </section>

    @if (result(); as r) {
      <section class="space-y-3" data-test="plan-result">
        <div class="p-4 rounded-xl border border-white/10 bg-slate-900/40 text-sm space-y-1">
          <div class="font-mono text-[11px] text-cyan-300" data-test="manifest-hash">
            manifestHash: {{ r.manifestHash.slice(0, 32) }}…
          </div>
          <div class="font-mono text-[11px] text-slate-400">
            π = [{{ r.pacing.stationaryDist[0].toFixed(3) }},
                 {{ r.pacing.stationaryDist[1].toFixed(3) }},
                 {{ r.pacing.stationaryDist[2].toFixed(3) }}]
            · total = {{ r.pacing.totalSeconds.toFixed(2) }}s · {{ r.shots.length }} shots
          </div>
        </div>

        @for (s of r.shots; track s.index) {
          <div class="p-4 rounded-xl border border-white/10 bg-slate-900/40">
            <div class="flex items-center justify-between mb-2">
              <span class="font-mono text-sm text-slate-100">Shot {{ s.index }}</span>
              <span class="px-2 py-0.5 rounded-full bg-white/5 border border-white/10 text-[10px] font-mono text-slate-300">
                {{ s.state }} · {{ s.duration.toFixed(2) }}s · {{ s.samples }} poses
              </span>
            </div>
            <div class="flex h-2 rounded-full overflow-hidden bg-slate-800/60">
              <div class="bg-emerald-400" [style.width.%]="s.fg * 100" title="foreground"></div>
              <div class="bg-cyan-400" [style.width.%]="s.mg * 100" title="midground"></div>
              <div class="bg-fuchsia-400" [style.width.%]="s.bg * 100" title="background"></div>
            </div>
            <div class="flex justify-between text-[11px] font-mono text-slate-500 mt-1">
              <span>fg {{ (s.fg * 100).toFixed(1) }}%</span>
              <span>mg {{ (s.mg * 100).toFixed(1) }}%</span>
              <span>bg {{ (s.bg * 100).toFixed(1) }}%</span>
            </div>
            <div class="font-mono text-[10px] text-slate-500 mt-1">
              depth: {{ s.depthHash }} · last fgΔ=({{ s.lastPose.fgDx.toFixed(1) }}, {{ s.lastPose.fgDy.toFixed(1) }})
              · bgΔ=({{ s.lastPose.bgDx.toFixed(1) }}, {{ s.lastPose.bgDy.toFixed(1) }})
            </div>
          </div>
        }
      </section>
    }
  </div>
  `,
})
export class ParallaxInspectorComponent {
  private readonly api = inject(ParallaxService);
  readonly result = signal<ParallaxPlanResponse | null>(null);
  form = { jobId: 'p4-job', seed: 4242, prompts: 'intro,body-a,body-b,outro' };

  run(): void {
    this.api.plan({
      jobId: this.form.jobId,
      seed: Number(this.form.seed),
      prompts: this.form.prompts.split(',').map(s => s.trim()).filter(Boolean),
      width: 320, height: 180, fps: 24,
    }).subscribe(r => this.result.set(r));
  }
}
