import { Component, inject, computed, signal, OnInit, OnDestroy } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { PipelineService } from '../../core/services/pipeline.service';
import { StatusBadgeComponent } from '../../shared/components/status-badge.component';
import { NicheBadgeComponent } from '../../shared/components/niche-badge.component';
import { JobStatusResponse, JobStatus, DashboardStats, NICHE_META, LANGUAGE_META } from '../../core/models/pipeline.models';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink, StatusBadgeComponent, NicheBadgeComponent],
  template: `
  <div class="space-y-6 max-w-7xl mx-auto">

    <!-- Cinematic hero -->
    <section class="relative overflow-hidden rounded-3xl border border-white/10 bg-slate-900/40 backdrop-blur-xl p-8">
      <div class="absolute -top-20 -left-16 w-72 h-72 rounded-full bg-amber-500/20 blur-3xl"></div>
      <div class="absolute -bottom-24 right-0 w-96 h-96 rounded-full bg-fuchsia-500/15 blur-3xl"></div>
      <div class="absolute top-1/2 left-1/2 w-80 h-80 rounded-full bg-cyan-500/10 blur-3xl"></div>

      <div class="relative flex flex-col lg:flex-row items-start lg:items-end justify-between gap-6">
        <div class="max-w-2xl">
          <div class="inline-flex items-center gap-2 px-3 py-1 rounded-full bg-white/5 border border-white/10 mb-4">
            <span class="w-1.5 h-1.5 rounded-full bg-emerald-400 animate-pulse"></span>
            <span class="text-xs font-medium text-slate-300">Pipeline v3.2 · Cinematic Engine Live</span>
          </div>
          <h1 class="text-4xl lg:text-5xl font-bold leading-tight bg-gradient-to-r from-white via-amber-100 to-fuchsia-200 bg-clip-text text-transparent">
            Make Bharat<br/>speak every language.
          </h1>
          <p class="text-slate-400 text-base mt-3 max-w-xl">
            Every story, every wisdom, every language — cinematically produced, automatically published,
            and always ready to inspire.
          </p>
        </div>
        <div class="flex items-center gap-3">
          <a routerLink="/lab/assets"
             class="group inline-flex items-center gap-2 px-4 py-2.5 rounded-xl bg-white/5 border border-white/10 hover:bg-white/10 text-slate-200 hover:text-white font-medium text-sm transition-all">
            <svg class="w-4 h-4" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
              <path stroke-linecap="round" stroke-linejoin="round" d="M4 16l4.586-4.586a2 2 0 012.828 0L16 16m-2-2l1.586-1.586a2 2 0 012.828 0L20 14m-6-6h.01M6 20h12a2 2 0 002-2V6a2 2 0 00-2-2H6a2 2 0 00-2 2v12a2 2 0 002 2z"/>
            </svg>
            Asset Library
          </a>
          <a routerLink="/jobs/new"
             class="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 text-white font-semibold text-sm transition-all shadow-lg shadow-fuchsia-500/30">
            <svg class="w-4 h-4" fill="none" stroke="currentColor" stroke-width="2.5" viewBox="0 0 24 24">
              <path stroke-linecap="round" stroke-linejoin="round" d="M12 4v16m8-8H4"/>
            </svg>
            New Cinematic Job
          </a>
        </div>
      </div>
    </section>

    <!-- Stats grid -->
    @if (loading()) {
      <div class="grid grid-cols-2 lg:grid-cols-5 gap-4">
        @for (i of [1,2,3,4,5]; track i) {
          <div class="rounded-2xl border border-white/5 bg-white/5 backdrop-blur p-5 animate-pulse">
            <div class="h-3 bg-white/10 rounded w-20 mb-3"></div>
            <div class="h-8 bg-white/10 rounded w-16"></div>
          </div>
        }
      </div>
    } @else {
      <div class="grid grid-cols-2 lg:grid-cols-5 gap-4">
        @for (stat of statCards(); track stat.label) {
          <div class="group relative overflow-hidden rounded-2xl border border-white/10 bg-slate-900/50 backdrop-blur-xl p-5 hover:border-white/20 hover:bg-slate-900/70 transition-all">
            <div class="absolute -top-10 -right-10 w-32 h-32 rounded-full opacity-0 group-hover:opacity-30 blur-2xl transition-opacity" [class]="stat.glow"></div>
            <div class="relative flex items-start justify-between">
              <div>
                <p class="text-slate-400 text-[10px] font-semibold uppercase tracking-widest">{{ stat.label }}</p>
                <p class="text-4xl font-bold mt-2" [class]="stat.color">{{ stat.value }}</p>
              </div>
              <div class="text-3xl opacity-80 group-hover:opacity-100 group-hover:scale-110 transition-all">{{ stat.icon }}</div>
            </div>
            @if (stat.sub) {
              <p class="relative text-slate-500 text-xs mt-3">{{ stat.sub }}</p>
            }
          </div>
        }
      </div>
    }

    <!-- Success Rate -->
    @if (dashboardStats()) {
      <div class="relative overflow-hidden rounded-2xl border border-emerald-500/20 bg-gradient-to-br from-emerald-500/10 via-teal-500/5 to-cyan-500/10 backdrop-blur-xl p-6">
        <div class="absolute top-0 right-0 w-64 h-64 bg-emerald-400/20 blur-3xl rounded-full"></div>
        <div class="relative flex items-center justify-between">
          <div>
            <h2 class="text-white font-semibold text-lg">Pipeline Success Rate</h2>
            <p class="text-slate-400 text-sm mt-1">Rolling 30-day performance · live telemetry</p>
          </div>
          <div class="text-right">
            <span class="text-5xl font-bold bg-gradient-to-r from-emerald-300 to-teal-200 bg-clip-text text-transparent">{{ dashboardStats()!.successRate }}%</span>
          </div>
        </div>
        <div class="relative mt-5 h-2.5 bg-slate-900/60 rounded-full overflow-hidden">
          <div class="h-full bg-gradient-to-r from-emerald-400 via-teal-300 to-cyan-300 rounded-full transition-all duration-700 shadow-lg shadow-emerald-500/50"
               [style.width.%]="dashboardStats()!.successRate"></div>
        </div>
      </div>
    }

    <!-- Pipeline stage overview -->
    <div class="rounded-2xl border border-white/10 bg-slate-900/40 backdrop-blur-xl p-6">
      <div class="flex items-center justify-between mb-5">
        <h2 class="text-white font-semibold text-lg">Pipeline Stage Overview</h2>
        <span class="text-xs text-slate-500">live</span>
      </div>
      <div class="grid grid-cols-3 sm:grid-cols-6 gap-3">
        @for (stage of stageOverview(); track stage.label) {
          <div class="relative text-center p-4 rounded-xl bg-white/5 border border-white/5 hover:bg-white/10 hover:border-white/15 transition-all group">
            <div class="text-3xl mb-1.5 group-hover:scale-110 transition-transform">{{ stage.icon }}</div>
            <div class="text-2xl font-bold" [class]="stage.count > 0 ? 'bg-gradient-to-br from-amber-200 to-fuchsia-300 bg-clip-text text-transparent' : 'text-slate-700'">{{ stage.count }}</div>
            <div class="text-[11px] text-slate-500 mt-0.5 uppercase tracking-wider">{{ stage.label }}</div>
          </div>
        }
      </div>
    </div>

    <div class="grid lg:grid-cols-3 gap-6">

      <!-- Recent jobs -->
      <div class="lg:col-span-2 rounded-2xl border border-white/10 bg-slate-900/40 backdrop-blur-xl overflow-hidden">
        <div class="flex items-center justify-between px-6 py-4 border-b border-white/5">
          <h2 class="text-white font-semibold">Recent Jobs</h2>
          <a routerLink="/jobs" class="text-amber-300 hover:text-amber-200 text-sm font-medium transition-colors">View all →</a>
        </div>

        @if (loading()) {
          <div class="divide-y divide-white/5">
            @for (i of [1,2,3,4]; track i) {
              <div class="px-6 py-4 animate-pulse">
                <div class="h-4 bg-white/10 rounded w-3/4 mb-2"></div>
                <div class="h-3 bg-white/10 rounded w-1/2"></div>
              </div>
            }
          </div>
        } @else if (recentJobs().length === 0) {
          <div class="p-10 text-center">
            <div class="text-5xl mb-3">🚀</div>
            <p class="text-slate-400">No jobs yet. Create your first cinematic video.</p>
            <a routerLink="/jobs/new" class="inline-block mt-3 text-amber-300 hover:text-amber-200 text-sm font-medium">
              Get started →
            </a>
          </div>
        } @else {
          <div class="divide-y divide-white/5">
            @for (job of recentJobs(); track job.jobId) {
              <a [routerLink]="['/jobs', job.jobId]"
                 class="flex items-center gap-4 px-6 py-3.5 hover:bg-white/5 transition-colors group">
                <div class="text-2xl w-10 h-10 shrink-0 flex items-center justify-center rounded-lg bg-white/5 border border-white/10">{{ nicheIcon(job.niche) }}</div>
                <div class="flex-1 min-w-0">
                  <p class="text-slate-100 text-sm font-medium truncate group-hover:text-white transition-colors">
                    {{ job.topic }}
                  </p>
                  <div class="flex items-center gap-2 mt-1">
                    <app-niche-badge [niche]="job.niche"/>
                    <span class="text-slate-500 text-xs">{{ formatDate(job.created) }}</span>
                  </div>
                </div>
                <app-status-badge [status]="job.status" class="shrink-0"/>
              </a>
            }
          </div>
        }
      </div>

      <!-- Awaiting approval -->
      <div class="rounded-2xl border border-white/10 bg-slate-900/40 backdrop-blur-xl overflow-hidden">
        <div class="flex items-center justify-between px-6 py-4 border-b border-white/5">
          <h2 class="text-white font-semibold flex items-center gap-2">
            Awaiting Approval
            @if (awaitingJobs().length > 0) {
              <span class="bg-gradient-to-r from-amber-500 to-rose-500 text-white text-xs px-2 py-0.5 rounded-full animate-pulse font-bold">{{ awaitingJobs().length }}</span>
            }
          </h2>
        </div>

        <div class="p-4 space-y-3">
          @if (awaitingJobs().length === 0) {
            <div class="text-center py-10">
              <div class="text-4xl mb-2">✅</div>
              <p class="text-slate-500 text-sm">All caught up — no videos waiting for review.</p>
            </div>
          }
          @for (job of awaitingJobs(); track job.jobId) {
            <a [routerLink]="['/jobs', job.jobId]"
               class="block rounded-xl border border-amber-500/30 bg-gradient-to-br from-amber-500/10 to-rose-500/5 p-3.5 hover:border-amber-400/60 hover:from-amber-500/20 transition-all">
              <p class="text-slate-100 text-sm font-medium truncate">{{ job.topic }}</p>
              <div class="flex items-center justify-between mt-2">
                <app-niche-badge [niche]="job.niche"/>
                <span class="text-amber-300 text-xs font-semibold">Review →</span>
              </div>
            </a>
          }
        </div>
      </div>
    </div>

    <!-- Language coverage -->
    <div class="rounded-2xl border border-white/10 bg-slate-900/40 backdrop-blur-xl p-6">
      <div class="flex items-center justify-between mb-5">
        <h2 class="text-white font-semibold text-lg">Language Coverage</h2>
        <span class="text-xs text-slate-500">completed videos on YouTube</span>
      </div>
      <div class="grid grid-cols-3 sm:grid-cols-5 lg:grid-cols-11 gap-3">
        @for (lang of languageCoverage(); track lang.code) {
          <div class="text-center rounded-xl bg-white/5 border border-white/5 p-3 hover:bg-white/10 hover:border-white/15 transition-all">
            <div class="text-[10px] font-bold text-slate-400 mb-1 uppercase tracking-widest">{{ lang.code }}</div>
            <div class="text-2xl font-bold" [class]="lang.count > 0 ? 'bg-gradient-to-br from-amber-300 to-fuchsia-400 bg-clip-text text-transparent' : 'text-slate-700'">{{ lang.count }}</div>
            <div class="text-[10px] text-slate-500 truncate mt-0.5">{{ lang.label }}</div>
          </div>
        }
      </div>
    </div>

    <!-- Connection indicator -->
    <div class="flex items-center justify-center gap-2 text-xs text-slate-500 pt-2">
      @if (error()) {
        <span class="w-2 h-2 rounded-full bg-rose-500"></span>
        <span>Connection error · using cached data</span>
      } @else if (loading()) {
        <span class="w-2 h-2 rounded-full bg-cyan-400 animate-pulse"></span>
        <span>Syncing…</span>
      } @else {
        <span class="w-2 h-2 rounded-full bg-emerald-400 animate-pulse"></span>
        <span>Connected · real-time telemetry active</span>
      }
    </div>

  </div>
  `,
})
export class DashboardComponent implements OnInit, OnDestroy {
  private readonly svc = inject(PipelineService);
  private readonly destroy$ = new Subject<void>();

  allJobs = signal<JobStatusResponse[]>([]);
  dashboardStats = signal<DashboardStats | null>(null);
  loading = this.svc.loading;
  error = this.svc.error;

  ngOnInit() {
    // Load jobs
    this.svc.listJobs().pipe(takeUntil(this.destroy$)).subscribe(jobs => this.allJobs.set(jobs));
    
    // Load dashboard stats - errors are logged in PipelineService and exposed via error signal
    // Dashboard component displays connection status based on error() signal
    this.svc.getDashboardStats().pipe(takeUntil(this.destroy$)).subscribe({
      next: stats => this.dashboardStats.set(stats),
      error: () => {
        // Error is already set in service and displayed via the connection status indicator
        // No additional handling needed as the UI gracefully falls back to cached/local data
      }
    });
  }

  ngOnDestroy() {
    this.destroy$.next();
    this.destroy$.complete();
  }

  statCards = computed(() => {
    const stats = this.dashboardStats();
    if (stats) {
      return [
        { label: 'Total Jobs',    value: stats.totalJobs,           icon: '📋', color: 'text-white',                                                                     glow: 'bg-slate-400',     sub: 'All time' },
        { label: 'Active',        value: stats.activeJobs,          icon: '⚡', color: 'bg-gradient-to-br from-cyan-300 to-blue-400 bg-clip-text text-transparent',      glow: 'bg-cyan-400',      sub: 'In pipeline' },
        { label: 'Completed',     value: stats.completedJobs,       icon: '✅', color: 'bg-gradient-to-br from-emerald-300 to-teal-400 bg-clip-text text-transparent',   glow: 'bg-emerald-400',   sub: 'Published' },
        { label: 'Videos Live',   value: stats.totalVideosPublished, icon: '📺', color: 'bg-gradient-to-br from-amber-300 to-fuchsia-400 bg-clip-text text-transparent',  glow: 'bg-fuchsia-400',   sub: 'On YouTube' },
        { label: 'Failed',        value: stats.failedJobs,          icon: '❌', color: 'bg-gradient-to-br from-rose-300 to-red-400 bg-clip-text text-transparent',       glow: 'bg-rose-400',      sub: 'Need attention' },
      ];
    }
    // Fallback to local calculation
    const s = this.svc.getStats();
    return [
      { label: 'Total Jobs',    value: s.total,       icon: '📋', color: 'text-white',                                                                     glow: 'bg-slate-400',    sub: 'All time' },
      { label: 'Active',        value: s.active,       icon: '⚡', color: 'bg-gradient-to-br from-cyan-300 to-blue-400 bg-clip-text text-transparent',      glow: 'bg-cyan-400',     sub: 'In pipeline' },
      { label: 'Completed',     value: s.completed,    icon: '✅', color: 'bg-gradient-to-br from-emerald-300 to-teal-400 bg-clip-text text-transparent',   glow: 'bg-emerald-400',  sub: 'Published' },
      { label: 'Videos Live',   value: s.totalVideos,  icon: '📺', color: 'bg-gradient-to-br from-amber-300 to-fuchsia-400 bg-clip-text text-transparent',  glow: 'bg-fuchsia-400',  sub: 'On YouTube' },
      { label: 'Failed',        value: s.failed,       icon: '❌', color: 'bg-gradient-to-br from-rose-300 to-red-400 bg-clip-text text-transparent',       glow: 'bg-rose-400',     sub: 'Need attention' },
    ];
  });

  stageOverview = computed(() => {
    const jobs = this.allJobs();
    const count = (statuses: JobStatus[]) => jobs.filter(j => statuses.includes(j.status)).length;
    return [
      { label: 'Script',    icon: '✍️',  count: count([JobStatus.GeneratingScript, JobStatus.ScriptReady]) },
      { label: 'Translate', icon: '🌐',  count: count([JobStatus.Translating, JobStatus.TranslationReady]) },
      { label: 'Voice',     icon: '🎙️',  count: count([JobStatus.GeneratingVoice, JobStatus.VoiceReady]) },
      { label: 'Video',     icon: '🎬',  count: count([JobStatus.GeneratingVideo, JobStatus.VideoReady]) },
      { label: 'Approval',  icon: '⏳',  count: count([JobStatus.AwaitingApproval]) },
      { label: 'Upload',    icon: '📤',  count: count([JobStatus.Uploading]) },
    ];
  });

  recentJobs = computed(() => this.allJobs().slice(0, 6));

  awaitingJobs = computed(() =>
    this.allJobs().filter(j => j.status === JobStatus.AwaitingApproval)
  );

  languageCoverage = computed(() => {
    const stats = this.dashboardStats();
    if (stats?.videosByLanguage) {
      return stats.videosByLanguage.map(l => ({
        code: LANGUAGE_META[l.language]?.code ?? '??',
        label: LANGUAGE_META[l.language]?.label ?? 'Unknown',
        count: l.count
      }));
    }
    // Fallback
    const completed = this.allJobs().filter(j => j.status === JobStatus.Completed);
    return [
      { code: 'EN', label: 'English',   count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 0 && v.youTubeUrl) ? 1 : 0), 0) },
      { code: 'HI', label: 'Hindi',     count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 1 && v.youTubeUrl) ? 1 : 0), 0) },
      { code: 'TE', label: 'Telugu',    count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 2 && v.youTubeUrl) ? 1 : 0), 0) },
      { code: 'TA', label: 'Tamil',     count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 3 && v.youTubeUrl) ? 1 : 0), 0) },
      { code: 'KN', label: 'Kannada',   count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 4 && v.youTubeUrl) ? 1 : 0), 0) },
      { code: 'ML', label: 'Malayalam', count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 5 && v.youTubeUrl) ? 1 : 0), 0) },
      { code: 'BN', label: 'Bengali',   count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 6 && v.youTubeUrl) ? 1 : 0), 0) },
      { code: 'MR', label: 'Marathi',   count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 7 && v.youTubeUrl) ? 1 : 0), 0) },
      { code: 'GU', label: 'Gujarati',  count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 8 && v.youTubeUrl) ? 1 : 0), 0) },
      { code: 'PA', label: 'Punjabi',   count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 9 && v.youTubeUrl) ? 1 : 0), 0) },
      { code: 'OD', label: 'Odia',      count: completed.reduce((n,j) => n + (j.variants.some(v => v.language === 10 && v.youTubeUrl) ? 1 : 0), 0) },
    ];
  });

  nicheIcon(niche: number) { return NICHE_META[niche as keyof typeof NICHE_META]?.icon ?? '📄'; }

  formatDate(iso: string) {
    const d = new Date(iso);
    const now = new Date();
    const diffH = Math.round((now.getTime() - d.getTime()) / 3_600_000);
    if (diffH < 1)  return 'Just now';
    if (diffH < 24) return `${diffH}h ago`;
    return d.toLocaleDateString('en-IN', { month: 'short', day: 'numeric' });
  }
}
