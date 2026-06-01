import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule, DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { PipelineService } from '../../../core/services/pipeline.service';
import { JobStatusResponse, VariantStatus, Language, JobStatus } from '../../../core/models/pipeline.models';

interface EditableTarget {
  jobId: string;
  topic: string;
  language: Language;
  languageLabel: string;
  statusName: string;
  videoFilePath?: string;
  youTubeUrl?: string;
  updated: string;
}

const LANG_LABEL: Record<number, string> = {
  0: 'English', 1: 'Hindi', 2: 'Tamil', 3: 'Telugu', 4: 'Kannada',
  5: 'Malayalam', 6: 'Bengali', 7: 'Gujarati', 8: 'Marathi', 9: 'Punjabi', 10: 'Urdu'
};

@Component({
  selector: 'app-video-edit-hub',
  standalone: true,
  imports: [CommonModule, RouterLink, DatePipe],
  template: `
  <!-- ═══════════════════════════════════════════════════════════════════ -->
  <!-- Video Edit Lab — hub page listing editable cinematic variants       -->
  <!-- ═══════════════════════════════════════════════════════════════════ -->
  <div class="relative overflow-hidden rounded-2xl border border-slate-800 bg-gradient-to-br from-slate-900 via-slate-900 to-slate-950 p-6 mb-6">
    <div class="pointer-events-none absolute -top-16 -left-12 w-72 h-72 rounded-full bg-amber-500/20 blur-3xl"></div>
    <div class="pointer-events-none absolute -bottom-16 -right-10 w-80 h-80 rounded-full bg-fuchsia-500/20 blur-3xl"></div>

    <div class="relative flex flex-col md:flex-row md:items-end md:justify-between gap-4">
      <div>
        <div class="inline-flex items-center gap-2 px-2.5 py-1 rounded-full bg-white/5 border border-white/10 text-xs text-slate-300 mb-3">
          <span class="w-1.5 h-1.5 rounded-full bg-amber-400 animate-pulse"></span>
          Creator Studio · Video Edit Lab
        </div>
        <h1 class="text-3xl md:text-4xl font-bold text-white tracking-tight">
          Re-cut, re-score, re-imagine —
          <span class="bg-gradient-to-r from-amber-300 via-fuchsia-400 to-cyan-300 bg-clip-text text-transparent">
            every finished reel is a living canvas.
          </span>
        </h1>
        <p class="text-slate-400 text-sm mt-2 max-w-2xl">
          Pick any completed cinematic variant below to dive into the scene editor — swap shots, retime, replace voice, regenerate frames.
        </p>
      </div>
      <div class="flex items-center gap-3">
        <button (click)="refresh()" [disabled]="loading()"
          class="px-4 py-2 rounded-xl bg-white/5 border border-white/10 hover:bg-white/10 text-slate-200 text-sm font-medium disabled:opacity-50">
          {{ loading() ? 'Loading…' : '↻ Refresh' }}
        </button>
      </div>
    </div>

    <!-- stats strip -->
    <div class="relative grid grid-cols-2 md:grid-cols-4 gap-3 mt-6">
      <div class="rounded-xl bg-slate-950/50 border border-white/5 p-3">
        <div class="text-[11px] uppercase tracking-wider text-slate-400">Editable reels</div>
        <div class="text-2xl font-bold text-white mt-0.5">{{ targets().length }}</div>
      </div>
      <div class="rounded-xl bg-slate-950/50 border border-white/5 p-3">
        <div class="text-[11px] uppercase tracking-wider text-slate-400">Jobs covered</div>
        <div class="text-2xl font-bold text-white mt-0.5">{{ uniqueJobs() }}</div>
      </div>
      <div class="rounded-xl bg-slate-950/50 border border-white/5 p-3">
        <div class="text-[11px] uppercase tracking-wider text-slate-400">Published</div>
        <div class="text-2xl font-bold text-white mt-0.5">{{ publishedCount() }}</div>
      </div>
      <div class="rounded-xl bg-slate-950/50 border border-white/5 p-3">
        <div class="text-[11px] uppercase tracking-wider text-slate-400">Awaiting polish</div>
        <div class="text-2xl font-bold text-white mt-0.5">{{ draftCount() }}</div>
      </div>
    </div>
  </div>

  <!-- grid -->
  @if (loading() && targets().length === 0) {
    <div class="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
      @for (_ of [1,2,3,4,5,6]; track $index) {
        <div class="rounded-2xl border border-slate-800 bg-slate-900/50 h-56 animate-pulse"></div>
      }
    </div>
  } @else if (targets().length === 0) {
    <div class="rounded-2xl border border-slate-800 bg-slate-900/50 p-12 text-center">
      <div class="text-5xl mb-3">🎬</div>
      <h3 class="text-xl font-bold text-white mb-1">No editable reels yet</h3>
      <p class="text-slate-400 text-sm">Finish a cinematic job on the main pipeline, then come back — every completed variant will show up here for editing.</p>
      <a routerLink="/jobs/new" class="inline-block mt-4 px-5 py-2 rounded-xl bg-gradient-to-r from-amber-500 to-fuchsia-500 text-white text-sm font-semibold shadow-lg shadow-fuchsia-500/30">
        + Start a new job
      </a>
    </div>
  } @else {
    <div class="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
      @for (t of targets(); track t.jobId + '-' + t.language) {
        <a [routerLink]="['/lab/editor', t.jobId, t.language]"
           class="group relative overflow-hidden rounded-2xl border border-slate-800 bg-gradient-to-br from-slate-900 to-slate-950 hover:border-amber-400/40 transition-all">
          <!-- gradient glow on hover -->
          <div class="pointer-events-none absolute inset-0 opacity-0 group-hover:opacity-100 transition-opacity">
            <div class="absolute -top-20 -right-20 w-48 h-48 rounded-full bg-fuchsia-500/20 blur-3xl"></div>
            <div class="absolute -bottom-20 -left-20 w-48 h-48 rounded-full bg-amber-500/20 blur-3xl"></div>
          </div>

          <div class="relative p-5">
            <div class="flex items-center justify-between mb-3">
              <span class="inline-flex items-center gap-1.5 px-2 py-0.5 rounded-full bg-amber-500/10 border border-amber-400/20 text-[10px] font-semibold uppercase tracking-wider text-amber-200">
                🎬 {{ t.languageLabel }}
              </span>
              <span class="text-[10px] uppercase tracking-wider text-slate-500">{{ t.statusName }}</span>
            </div>
            <h3 class="text-lg font-bold text-white line-clamp-2 mb-2 group-hover:text-amber-200 transition-colors">{{ t.topic }}</h3>
            <div class="text-[11px] text-slate-500 mb-4">Updated {{ t.updated | date:'MMM d, h:mm a' }}</div>

            <div class="flex items-center justify-between">
              <div class="flex items-center gap-2">
                @if (t.youTubeUrl) {
                  <span class="text-[10px] px-2 py-0.5 rounded bg-rose-500/10 border border-rose-500/20 text-rose-300">● Live on YT</span>
                } @else {
                  <span class="text-[10px] px-2 py-0.5 rounded bg-slate-800/80 border border-slate-700 text-slate-400">Local draft</span>
                }
              </div>
              <span class="inline-flex items-center gap-1 text-sm font-semibold bg-gradient-to-r from-amber-300 to-fuchsia-300 bg-clip-text text-transparent group-hover:gap-2 transition-all">
                Edit Scenes →
              </span>
            </div>
          </div>
        </a>
      }
    </div>
  }
  `,
})
export class VideoEditHubComponent implements OnInit {
  private readonly pipeline = inject(PipelineService);

  readonly loading = signal(false);
  readonly jobs = signal<JobStatusResponse[]>([]);

  readonly targets = computed<EditableTarget[]>(() => {
    const out: EditableTarget[] = [];
    for (const j of this.jobs()) {
      for (const v of j.variants ?? []) {
        // editable if there's a local file (video has been rendered)
        if (v.videoFilePath || v.youTubeUrl) {
          out.push({
            jobId: j.jobId,
            topic: j.topic,
            language: v.language,
            languageLabel: LANG_LABEL[v.language as unknown as number] ?? `Lang ${v.language}`,
            statusName: v.statusName,
            videoFilePath: v.videoFilePath,
            youTubeUrl: v.youTubeUrl,
            updated: j.updated
          });
        }
      }
    }
    // newest first
    return out.sort((a, b) => new Date(b.updated).getTime() - new Date(a.updated).getTime());
  });

  readonly uniqueJobs = computed(() => new Set(this.targets().map(t => t.jobId)).size);
  readonly publishedCount = computed(() => this.targets().filter(t => !!t.youTubeUrl).length);
  readonly draftCount = computed(() => this.targets().filter(t => !t.youTubeUrl).length);

  ngOnInit() { this.refresh(); }

  refresh() {
    this.loading.set(true);
    this.pipeline.listJobs(1, 100).subscribe({
      next: js => { this.jobs.set(js ?? []); this.loading.set(false); },
      error: () => this.loading.set(false)
    });
  }
}
