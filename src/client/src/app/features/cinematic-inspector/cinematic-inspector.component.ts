import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  CinematicService, CinematicIdentity, CinematicLightingPreset, CinematicPlanResponse
} from '../../core/services/cinematic.service';

/**
 * INNOVATION-LOCK Phase 5 — Cinematic 3D Inspector.
 * Renders character/lighting picker and the resulting 3D / 3D+2.5D manifest
 * with per-shot Q-policy shot type, identity drift, and intrinsics.
 */
@Component({
  selector: 'app-cinematic-inspector',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
  <div class="max-w-5xl mx-auto px-4 py-6 space-y-6" data-test="cinematic-inspector-root">
    <header class="flex items-center justify-between">
      <div>
        <div class="inline-flex items-center gap-2 px-2.5 py-0.5 rounded-full bg-white/5 border border-white/10 mb-1.5">
          <span class="w-1.5 h-1.5 rounded-full bg-amber-400 animate-pulse"></span>
          <span class="text-[10px] font-medium uppercase tracking-widest text-slate-300">Phase 5 · Cinematic 3D</span>
        </div>
        <h1 class="text-2xl sm:text-3xl font-bold bg-gradient-to-r from-white via-amber-100 to-rose-200 bg-clip-text text-transparent">
          3D + 2.5D Hybrid Inspector
        </h1>
        <p class="text-slate-400 text-sm mt-1">
          Identity-persistent character · Q-learned shot language · Catmull-Rom parallax background.
        </p>
      </div>
      <a routerLink="/" class="text-slate-400 hover:text-white text-sm">← Home</a>
    </header>

    <section class="p-4 rounded-xl border border-white/10 bg-slate-900/40 space-y-3">
      <div class="grid grid-cols-1 sm:grid-cols-3 gap-2">
        <label class="flex flex-col gap-1">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Archetype</span>
          <select class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                  [(ngModel)]="form.archetype" data-test="form-archetype">
            @for (a of archetypes(); track a) { <option [value]="a">{{ a }}</option> }
          </select>
        </label>
        <label class="flex flex-col gap-1">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Outfit</span>
          <select class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                  [(ngModel)]="form.outfit" data-test="form-outfit">
            @for (o of outfits(); track o) { <option [value]="o">{{ o }}</option> }
          </select>
        </label>
        <label class="flex flex-col gap-1">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Lighting</span>
          <select class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                  [(ngModel)]="form.lightingName" data-test="form-light">
            @for (l of lighting(); track l.name) { <option [value]="l.name">{{ l.name }} ({{ l.kelvin }}K)</option> }
          </select>
        </label>
      </div>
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
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Mode</span>
          <select class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                  [(ngModel)]="form.hybrid" data-test="form-hybrid">
            <option [ngValue]="false">3D only</option>
            <option [ngValue]="true">3D + 2.5D hybrid</option>
          </select>
        </label>
      </div>
      <button (click)="run()" data-test="btn-plan"
        class="bg-amber-500/15 border border-amber-400/30 text-amber-200 hover:bg-amber-500/25 rounded px-3 py-1.5 text-sm font-medium">
        Plan cinematic
      </button>
    </section>

    @if (result(); as r) {
      <section class="p-4 rounded-xl border border-white/10 bg-slate-900/40 text-sm space-y-1" data-test="plan-result">
        <div class="font-mono text-[11px] text-amber-300" data-test="manifest-hash">
          mode={{ r.mode }} · manifestHash: {{ r.manifestHash.slice(0, 32) }}…
        </div>
        @if (r.backgroundParallaxHash) {
          <div class="font-mono text-[11px] text-cyan-300">bg(parallax): {{ r.backgroundParallaxHash.slice(0, 32) }}…</div>
        }
        <div class="font-mono text-[11px] text-slate-400">
          identityDrift={{ r.identityDriftMax.toFixed(6) }} · mvMax={{ r.motionVectorMax.toFixed(4) }}
          · K[fx={{ r.intrinsics.fx.toFixed(2) }}, fy={{ r.intrinsics.fy.toFixed(2) }}, cx={{ r.intrinsics.cx }}, cy={{ r.intrinsics.cy }}]
        </div>
      </section>

      @for (s of r.shots; track s.index) {
        <div class="p-3 rounded-xl border border-white/10 bg-slate-900/40">
          <div class="flex items-center justify-between text-xs">
            <span class="font-mono text-slate-100">Shot {{ s.index }} · {{ s.stateLabel }}</span>
            <span class="px-2 py-0.5 rounded-full bg-amber-500/10 border border-amber-400/30 text-amber-200 font-mono">{{ s.shotType }}</span>
          </div>
          <div class="font-mono text-[10px] text-slate-500 mt-1">
            char={{ s.characterId }} · light={{ s.lightingPreset }} · frames={{ s.frames }} · {{ s.durationSeconds.toFixed(2) }}s
            · blender={{ s.blenderHash }}
          </div>
        </div>
      }
    }
  </div>
  `,
})
export class CinematicInspectorComponent {
  private readonly api = inject(CinematicService);
  readonly archetypes = signal<string[]>([]);
  readonly outfits = signal<string[]>([]);
  readonly lighting = signal<CinematicLightingPreset[]>([]);
  readonly result = signal<CinematicPlanResponse | null>(null);
  form = {
    jobId: 'cine-job', seed: 4242,
    archetype: 'scholar', outfit: 'modern', lightingName: 'three-point',
    hybrid: true,
  };

  constructor() {
    this.api.characters().subscribe(c => {
      this.archetypes.set(c.archetypes); this.outfits.set(c.outfits);
    });
    this.api.lighting().subscribe(l => this.lighting.set(l.presets));
  }

  run(): void {
    this.api.plan({
      jobId: this.form.jobId, seed: Number(this.form.seed),
      prompts: ['intro', 'body-a', 'body-b', 'outro'],
      archetype: this.form.archetype, outfit: this.form.outfit,
      lightingName: this.form.lightingName, hybrid: this.form.hybrid,
      width: 320, height: 180, fps: 24,
    }).subscribe(r => this.result.set(r));
  }
}
