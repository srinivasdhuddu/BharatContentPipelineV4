import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { LabService, SceneDto, SceneListResponse } from '../../../core/services/lab.service';

@Component({
  selector: 'app-scene-editor',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, DecimalPipe],
  template: `
  <!-- Hero -->
  <div class="relative overflow-hidden rounded-2xl border border-slate-800 bg-gradient-to-br from-slate-900 via-slate-900 to-slate-950 p-6 mb-6">
    <div class="pointer-events-none absolute -top-16 -right-10 w-80 h-80 rounded-full bg-amber-500/15 blur-3xl"></div>
    <div class="pointer-events-none absolute -bottom-16 -left-12 w-72 h-72 rounded-full bg-fuchsia-500/10 blur-3xl"></div>
    <div class="relative flex items-center justify-between flex-wrap gap-4">
      <div>
        <div class="inline-flex items-center gap-2 px-2.5 py-1 rounded-full bg-white/5 border border-white/10 text-xs text-slate-300 mb-2">
          <span class="w-1.5 h-1.5 rounded-full bg-amber-300 animate-pulse"></span>
          Creator Studio · Video Edit Lab
        </div>
        <h1 class="text-2xl md:text-3xl font-bold text-white tracking-tight">
          Sculpt every scene —
          <span class="bg-gradient-to-r from-amber-300 via-orange-400 to-fuchsia-400 bg-clip-text text-transparent">
            frame by frame.
          </span>
        </h1>
        <p class="text-slate-400 text-xs mt-1">
          Job <code class="text-slate-300">{{ jobId.slice(0,8) }}…</code> ·
          Language <span class="text-amber-300">{{ language }}</span>
          @if (data()?.totalDurationSec) { · <span>{{ data()!.totalDurationSec! | number:'1.0-1' }}s narration</span> }
        </p>
      </div>
      <div class="flex items-center gap-2">
        <a routerLink="/lab/assets"
           class="px-3 py-2 rounded-lg bg-slate-900 border border-slate-800 text-sm text-slate-300 hover:bg-slate-800">← Asset Library</a>
        <a [routerLink]="['/jobs', jobId]"
           class="px-3 py-2 rounded-lg bg-slate-900 border border-slate-800 text-sm text-slate-300 hover:bg-slate-800">Job detail</a>
      </div>
    </div>
  </div>

  @if (loading()) {
    <div class="text-center py-16 text-slate-500 text-sm">Loading scenes…</div>
  } @else if (error()) {
    <div class="rounded-xl border border-rose-500/30 bg-rose-500/10 text-rose-200 px-4 py-3 text-sm">
      {{ error() }}
    </div>
  } @else if (!data() || data()!.scenes.length === 0) {
    <div class="text-center py-16 text-slate-500 text-sm">No scenes for this job yet.</div>
  } @else {
    <!-- Timeline summary -->
    <div class="rounded-xl border border-slate-800 bg-slate-900/40 p-3 mb-4 flex items-center gap-1 overflow-x-auto">
      @for (s of data()!.scenes; track s.sceneNumber) {
        <button (click)="selectScene(s.sceneNumber)"
          class="shrink-0 px-3 py-2 rounded-lg border text-xs font-semibold transition-all"
          [class.bg-amber-500]="selectedScene() === s.sceneNumber"
          [class.text-slate-900]="selectedScene() === s.sceneNumber"
          [class.border-amber-400]="selectedScene() === s.sceneNumber"
          [class.bg-slate-900]="selectedScene() !== s.sceneNumber"
          [class.text-slate-300]="selectedScene() !== s.sceneNumber"
          [class.border-slate-800]="selectedScene() !== s.sceneNumber">
          #{{ s.sceneNumber }}
          @if (s.hasEdits) { <span class="ml-1 text-[10px] opacity-80">v{{ s.version }}</span> }
        </button>
      }
    </div>

    <!-- Two-column editor: scene list + selected scene detail -->
    <div class="grid grid-cols-1 lg:grid-cols-[320px_1fr] gap-4">

      <!-- Scene list (mini-cards) -->
      <div class="space-y-2 max-h-[70vh] overflow-y-auto pr-1">
        @for (s of data()!.scenes; track s.sceneNumber) {
          <button (click)="selectScene(s.sceneNumber)"
            class="w-full text-left rounded-xl overflow-hidden border transition-all group"
            [class.border-amber-400]="selectedScene() === s.sceneNumber"
            [class.ring-2]="selectedScene() === s.sceneNumber"
            [class.ring-amber-400]="selectedScene() === s.sceneNumber"
            [class.border-slate-800]="selectedScene() !== s.sceneNumber"
            [class.bg-slate-900]="true">
            <div class="aspect-video bg-slate-950 flex items-center justify-center">
              @if (s.imageUrl) {
                <img [src]="s.imageUrl" class="w-full h-full object-cover" loading="lazy"/>
              } @else {
                <div class="text-slate-600 text-xs">Scene #{{ s.sceneNumber }}</div>
              }
            </div>
            <div class="p-2">
              <div class="flex items-center justify-between mb-1">
                <span class="text-[10px] uppercase tracking-wider text-slate-500 font-semibold">Scene {{ s.sceneNumber }}</span>
                @if (s.hasEdits) { <span class="text-[10px] text-amber-300">● edited</span> }
              </div>
              <div class="text-xs text-slate-300 line-clamp-2">{{ s.narrationSegment }}</div>
            </div>
          </button>
        }
      </div>

      <!-- Scene detail pane -->
      @if (selected(); as cur) {
        <div class="rounded-2xl border border-slate-800 bg-slate-900/60 overflow-hidden">
          <div class="aspect-video bg-slate-950 flex items-center justify-center">
            @if (cur.imageUrl) {
              <img [src]="cur.imageUrl" class="w-full h-full object-cover"/>
            } @else {
              <div class="text-slate-500 text-sm">No image for this scene yet.</div>
            }
          </div>

          <div class="p-5 space-y-4">
            <div class="flex items-center justify-between">
              <h2 class="text-lg font-semibold text-white">Scene #{{ cur.sceneNumber }}
                <span class="text-xs text-slate-500 ml-2">v{{ cur.version }}{{ cur.hasEdits ? ' · edited' : '' }}</span>
              </h2>
              <button (click)="regenerate(cur)"
                [disabled]="regenerating()"
                class="inline-flex items-center gap-2 px-3 py-2 rounded-lg bg-gradient-to-br from-fuchsia-500 to-amber-500 hover:from-fuchsia-400 hover:to-amber-400 text-slate-900 text-sm font-semibold transition-all disabled:opacity-50">
                @if (regenerating()) { <span>⏳ Regenerating…</span> }
                @else                  { <span>✨ Regenerate image</span> }
              </button>
            </div>

            <!-- narration editor -->
            <div>
              <label class="block text-xs font-semibold text-slate-400 uppercase tracking-wider mb-1">Narration</label>
              <textarea [(ngModel)]="narrationDraft" rows="4"
                class="w-full rounded-lg bg-slate-950 border border-slate-800 text-sm text-slate-200 p-3 focus:outline-none focus:ring-2 focus:ring-amber-400/40 resize-y"></textarea>
            </div>

            <!-- timing -->
            <div class="grid grid-cols-2 gap-3">
              <div>
                <label class="block text-xs font-semibold text-slate-400 uppercase tracking-wider mb-1">Start (ms)</label>
                <input type="number" [(ngModel)]="startMsDraft"
                  class="w-full rounded-lg bg-slate-950 border border-slate-800 text-sm text-slate-200 px-3 py-2 focus:outline-none focus:ring-2 focus:ring-amber-400/40"/>
              </div>
              <div>
                <label class="block text-xs font-semibold text-slate-400 uppercase tracking-wider mb-1">Duration (ms)</label>
                <input type="number" [(ngModel)]="durationMsDraft"
                  class="w-full rounded-lg bg-slate-950 border border-slate-800 text-sm text-slate-200 px-3 py-2 focus:outline-none focus:ring-2 focus:ring-amber-400/40"/>
              </div>
            </div>

            <!-- visual hint (for image regeneration) -->
            <div>
              <label class="block text-xs font-semibold text-slate-400 uppercase tracking-wider mb-1">Visual hint (used when regenerating)</label>
              <input type="text" [(ngModel)]="visualHintDraft"
                placeholder="e.g. Krishna on the banks of Yamuna at dawn, golden mist"
                class="w-full rounded-lg bg-slate-950 border border-slate-800 text-sm text-slate-200 px-3 py-2 focus:outline-none focus:ring-2 focus:ring-amber-400/40"/>
            </div>

            <!-- actions -->
            <div class="flex items-center justify-between pt-2 border-t border-slate-800">
              <div class="text-xs text-slate-500">
                Changes are versioned. Nothing is destructive — each save creates a new edit row.
              </div>
              <div class="flex items-center gap-2">
                <button (click)="resetDraft()"
                  class="px-3 py-2 rounded-lg bg-slate-900 border border-slate-800 text-sm text-slate-300 hover:bg-slate-800">Reset</button>
                <button (click)="saveEdit(cur)"
                  [disabled]="saving()"
                  class="px-3 py-2 rounded-lg bg-amber-500 hover:bg-amber-400 text-slate-900 text-sm font-semibold disabled:opacity-50">
                  @if (saving()) { 💾 Saving… } @else { 💾 Save edit }
                </button>
              </div>
            </div>
          </div>
        </div>
      }
    </div>
  }
  `,
})
export class SceneEditorComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly lab   = inject(LabService);

  jobId = '';
  language = '';

  readonly data = signal<SceneListResponse | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly selectedScene = signal<number>(1);
  readonly saving = signal(false);
  readonly regenerating = signal(false);

  narrationDraft = '';
  startMsDraft: number | null = null;
  durationMsDraft: number | null = null;
  visualHintDraft = '';

  ngOnInit() {
    this.route.paramMap.subscribe(pm => {
      this.jobId    = pm.get('jobId') ?? '';
      this.language = pm.get('language') ?? '';
      if (this.jobId && this.language) this.load();
    });
  }

  load() {
    this.loading.set(true);
    this.error.set(null);
    this.lab.getScenes(this.jobId, this.language).subscribe({
      next: resp => {
        this.data.set(resp);
        this.loading.set(false);
        if (resp.scenes.length > 0) this.selectScene(resp.scenes[0].sceneNumber);
      },
      error: err => {
        this.error.set(err?.error ?? err?.message ?? 'Failed to load scenes');
        this.loading.set(false);
      }
    });
  }

  selected(): SceneDto | null {
    const d = this.data();
    if (!d) return null;
    return d.scenes.find(s => s.sceneNumber === this.selectedScene()) ?? null;
  }

  selectScene(n: number) {
    this.selectedScene.set(n);
    const cur = this.selected();
    if (cur) {
      this.narrationDraft   = cur.narrationSegment;
      this.startMsDraft     = cur.startMs ?? null;
      this.durationMsDraft  = cur.durationMs ?? null;
      this.visualHintDraft  = '';
    }
  }

  resetDraft() { this.selectScene(this.selectedScene()); }

  saveEdit(cur: SceneDto) {
    this.saving.set(true);
    this.lab.updateScene(this.jobId, this.language, cur.sceneNumber, {
      narrationText:   this.narrationDraft !== cur.narrationSegment ? this.narrationDraft : undefined,
      startMs:         this.startMsDraft ?? undefined,
      durationMs:      this.durationMsDraft ?? undefined,
      editedBy:        'studio-user'
    }).subscribe({
      next: () => { this.saving.set(false); this.load(); },
      error: err => { this.saving.set(false); this.error.set(err?.error ?? err?.message ?? 'Save failed'); }
    });
  }

  regenerate(cur: SceneDto) {
    this.regenerating.set(true);
    this.lab.regenerateSceneImage(this.jobId, this.language, cur.sceneNumber, {
      visualDescription: this.visualHintDraft || this.narrationDraft || cur.narrationSegment,
      editedBy:          'studio-user'
    }).subscribe({
      next: () => { this.regenerating.set(false); this.load(); },
      error: err => { this.regenerating.set(false); this.error.set(err?.error ?? err?.message ?? 'Regenerate failed'); }
    });
  }
}
