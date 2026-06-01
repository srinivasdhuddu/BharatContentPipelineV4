import { Component, inject, signal, computed, OnInit, OnDestroy } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Subject, takeUntil, forkJoin } from 'rxjs';
import { PipelineService } from '../../core/services/pipeline.service';
import {
  AnalyticsStats, PipelineStageTime, LanguageVideoCount, NicheVideoCount,
  BgmUsageHeatmap, TopBgmTrack, CharacterUsageStat,
  LANGUAGE_META, NICHE_META, Language, Niche
} from '../../core/models/pipeline.models';

interface StatCard {
  title: string;
  value: string | number;
  change: number;
  icon: string;
  color: string;
}

@Component({
  selector: 'app-analytics',
  standalone: true,
  imports: [FormsModule],
  template: `
  <div class="space-y-6 max-w-7xl mx-auto">

    <!-- Page Header -->
    <div class="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
      <div>
        <h1 class="text-2xl font-bold text-white flex items-center gap-2">
          <span class="text-2xl">📊</span> Analytics Dashboard
        </h1>
        <p class="text-slate-400 text-sm mt-0.5">Content pipeline performance metrics and insights</p>
      </div>
      <select [(ngModel)]="selectedPeriod" (ngModelChange)="onPeriodChange()"
              class="bg-slate-950/60 border border-white/10 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70">
        @for (period of periods; track period.value) {
          <option [value]="period.value">{{ period.label }}</option>
        }
      </select>
    </div>

    <!-- Loading State -->
    @if (loading()) {
      <div class="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-4">
        @for (i of [1,2,3,4,5,6]; track i) {
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-4 animate-pulse">
            <div class="h-3 bg-slate-700 rounded w-16 mb-3"></div>
            <div class="h-8 bg-slate-700 rounded w-20"></div>
          </div>
        }
      </div>
    } @else {
      <!-- Stats Grid -->
      <div class="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-4">
        @for (stat of statCards(); track stat.title) {
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-4 hover:border-slate-600/50 transition-colors">
            <div class="flex items-start justify-between">
              <div>
                <p class="text-slate-400 text-xs font-medium uppercase tracking-wider">{{ stat.title }}</p>
                <p class="text-2xl font-bold text-white mt-1">{{ stat.value }}</p>
              </div>
              <div class="text-xl" [style.background]="stat.color"
                   class="w-8 h-8 rounded-lg flex items-center justify-center text-white text-sm">
                {{ stat.icon }}
              </div>
            </div>
            <div class="flex items-center gap-1 mt-2 text-xs"
                 [class]="stat.change >= 0 ? 'text-green-400' : 'text-red-400'">
              <span>{{ stat.change >= 0 ? '↑' : '↓' }}</span>
              <span>{{ stat.change >= 0 ? '+' : '' }}{{ stat.change }}%</span>
            </div>
          </div>
        }
      </div>
    }

    <!-- Tabs -->
    <div class="border-b border-slate-700">
      <nav class="flex gap-1">
        @for (tab of tabs; track tab.id) {
          <button (click)="activeTab.set(tab.id)"
                  [class]="activeTab() === tab.id
                    ? 'border-b-2 border-amber-400/70 text-amber-300'
                    : 'text-slate-400 hover:text-white'"
                  class="px-4 py-3 text-sm font-medium flex items-center gap-2 transition-colors">
            <span>{{ tab.icon }}</span>
            {{ tab.label }}
          </button>
        }
      </nav>
    </div>

    <!-- Tab Content -->
    @switch (activeTab()) {
      @case ('overview') {
        <div class="grid lg:grid-cols-2 gap-6">
          <!-- Videos per Language -->
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5">
            <h3 class="text-white font-semibold mb-4 flex items-center gap-2">
              <span>🌐</span> Videos per Language
            </h3>
            <div class="space-y-3">
              @for (lang of languageStats(); track lang.language) {
                <div class="flex items-center gap-3">
                  <span class="text-slate-400 text-xs w-20 truncate">{{ getLanguageName(lang.language) }}</span>
                  <div class="flex-1 h-6 bg-slate-900 rounded-full overflow-hidden">
                    <div class="h-full bg-gradient-to-r from-blue-500 to-cyan-400 rounded-full transition-all duration-500"
                         [style.width.%]="getLanguagePercent(lang.count)"></div>
                  </div>
                  <span class="text-white text-sm font-medium w-12 text-right">{{ lang.count }}</span>
                </div>
              }
            </div>
          </div>

          <!-- Content by Niche -->
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5">
            <h3 class="text-white font-semibold mb-4 flex items-center gap-2">
              <span>📁</span> Content by Niche
            </h3>
            <div class="grid grid-cols-2 gap-3">
              @for (niche of nicheStats(); track niche.niche) {
                <div class="bg-slate-900/50 rounded-lg p-3 flex items-center gap-3">
                  <span class="text-2xl">{{ getNicheIcon(niche.niche) }}</span>
                  <div class="flex-1 min-w-0">
                    <p class="text-slate-300 text-sm truncate">{{ getNicheName(niche.niche) }}</p>
                    <p class="text-white font-bold">{{ niche.count }}</p>
                  </div>
                </div>
              }
            </div>
          </div>

          <!-- Production Trends -->
          <div class="lg:col-span-2 bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5">
            <h3 class="text-white font-semibold mb-4 flex items-center gap-2">
              <span>📈</span> Production Trends (Last 4 Weeks)
            </h3>
            <div class="h-48 flex items-end justify-around gap-4">
              @for (week of weeklyTrends(); track week.label; let i = $index) {
                <div class="flex-1 flex flex-col items-center gap-2">
                  <div class="w-full flex gap-1 items-end justify-center h-36">
                    <div class="w-8 bg-blue-500/80 rounded-t transition-all duration-500"
                         [style.height.%]="week.created / maxTrend() * 100"
                         title="Created: {{ week.created }}"></div>
                    <div class="w-8 bg-green-500/80 rounded-t transition-all duration-500"
                         [style.height.%]="week.published / maxTrend() * 100"
                         title="Published: {{ week.published }}"></div>
                  </div>
                  <span class="text-slate-400 text-xs">Week {{ i + 1 }}</span>
                </div>
              }
            </div>
            <div class="flex justify-center gap-6 mt-4 text-xs">
              <span class="flex items-center gap-2"><span class="w-3 h-3 bg-blue-500 rounded"></span> Created</span>
              <span class="flex items-center gap-2"><span class="w-3 h-3 bg-green-500 rounded"></span> Published</span>
            </div>
          </div>
        </div>
      }

      @case ('pipeline') {
        <div class="space-y-6">
          <!-- Pipeline Stage Times -->
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5">
            <h3 class="text-white font-semibold mb-4 flex items-center gap-2">
              <span>⏱️</span> Pipeline Time per Stage
            </h3>
            <div class="space-y-4">
              @for (stage of pipelineStages(); track stage.stage) {
                <div class="space-y-2">
                  <div class="flex items-center justify-between text-sm">
                    <span class="text-slate-300">{{ stage.stage }}</span>
                    <span class="text-slate-400">{{ stage.averageMinutes }} min avg · {{ stage.bestMinutes }} min best</span>
                  </div>
                  <div class="h-3 bg-slate-900 rounded-full overflow-hidden flex">
                    <div class="h-full bg-blue-500 transition-all duration-500"
                         [style.width.%]="stage.averageMinutes / maxStageTime() * 100"></div>
                  </div>
                </div>
              }
            </div>
          </div>

          <!-- Pipeline Stage Cards -->
          <div class="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-5 gap-4">
            @for (stage of pipelineStageCards; track stage.name) {
              <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-4 text-center">
                <div class="w-12 h-12 mx-auto rounded-full flex items-center justify-center text-2xl mb-3"
                     [style.background]="stage.color + '20'">
                  {{ stage.icon }}
                </div>
                <p class="text-slate-300 text-sm">{{ stage.name }}</p>
                <p class="text-white font-bold mt-1">~{{ stage.avgTime }} min</p>
              </div>
            }
          </div>
        </div>
      }

      @case ('bgm') {
        <div class="grid lg:grid-cols-2 gap-6">
          <!-- BGM Usage Heatmap -->
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5">
            <h3 class="text-white font-semibold mb-4 flex items-center gap-2">
              <span>🎵</span> BGM Usage Heatmap
            </h3>
            <div class="overflow-x-auto">
              <div class="min-w-[400px]">
                <!-- Header -->
                <div class="flex">
                  <div class="w-20 shrink-0"></div>
                  @for (mood of bgmMoods; track mood) {
                    <div class="flex-1 text-center text-xs text-slate-400 pb-2">{{ mood }}</div>
                  }
                </div>
                <!-- Rows -->
                @for (niche of bgmNiches; track niche) {
                  <div class="flex">
                    <div class="w-20 shrink-0 text-xs text-slate-400 py-2 pr-2 text-right">{{ niche }}</div>
                    @for (mood of bgmMoods; track mood) {
                      @if (getHeatmapCell(niche, mood); as cell) {
                        <div class="flex-1 p-1">
                          <div class="h-8 rounded flex items-center justify-center text-xs font-medium transition-colors"
                               [style.background-color]="getHeatmapColor(cell.count)"
                               [style.color]="cell.count > 25 ? 'white' : '#94a3b8'"
                               [title]="niche + ' + ' + mood + ': ' + cell.count + ' uses'">
                            {{ cell.count }}
                          </div>
                        </div>
                      }
                    }
                  </div>
                }
              </div>
            </div>
            <div class="flex justify-center items-center gap-2 mt-4 text-xs text-slate-400">
              <span>Low</span>
              <div class="w-24 h-2 rounded bg-gradient-to-r from-slate-700 to-blue-500"></div>
              <span>High</span>
            </div>
          </div>

          <!-- Top BGM Tracks -->
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5">
            <h3 class="text-white font-semibold mb-4 flex items-center gap-2">
              <span>⭐</span> Top BGM Tracks
            </h3>
            <div class="space-y-3">
              @for (track of topBgmTracks(); track track.title; let i = $index) {
                <div class="flex items-center gap-3 bg-slate-900/50 rounded-lg p-3">
                  <span class="text-amber-300 font-bold text-lg w-6">#{{ i + 1 }}</span>
                  <div class="flex-1 min-w-0">
                    <p class="text-white text-sm font-medium truncate">{{ track.title }}</p>
                    <p class="text-slate-400 text-xs">{{ track.niche }} · {{ track.mood }}</p>
                  </div>
                  <div class="text-right">
                    <p class="text-white font-bold">{{ track.usageCount }}</p>
                    <p class="text-slate-500 text-xs">uses</p>
                  </div>
                </div>
              }
            </div>
          </div>
        </div>
      }

      @case ('characters') {
        <div class="space-y-6">
          <!-- Character Usage Stats -->
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5">
            <h3 class="text-white font-semibold mb-4 flex items-center gap-2">
              <span>👤</span> Top Character Usage
            </h3>
            <div class="grid sm:grid-cols-2 lg:grid-cols-5 gap-4">
              @for (char of characterStats(); track char.name; let i = $index) {
                <div class="bg-slate-900/50 rounded-xl p-4 text-center">
                  <div class="w-16 h-16 mx-auto rounded-full bg-gradient-to-br from-purple-500 to-pink-500 flex items-center justify-center text-white font-bold text-xl mb-3">
                    {{ char.name.charAt(0) }}
                  </div>
                  <p class="text-white font-medium truncate">{{ char.name }}</p>
                  <p class="text-slate-400 text-xs truncate">{{ char.role }}</p>
                  <p class="text-amber-300 font-bold mt-2">{{ char.sceneCount }} scenes</p>
                </div>
              }
            </div>
          </div>

          <!-- Character Role Distribution -->
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5">
            <h3 class="text-white font-semibold mb-4 flex items-center gap-2">
              <span>🎭</span> Character Role Distribution
            </h3>
            <div class="grid grid-cols-2 md:grid-cols-5 gap-4">
              @for (role of roleDistribution; track role.name) {
                <div class="bg-slate-900/50 rounded-xl p-4 text-center">
                  <div class="text-3xl mb-2">{{ role.icon }}</div>
                  <p class="text-2xl font-bold text-white">{{ role.count }}</p>
                  <p class="text-slate-400 text-sm">{{ role.name }}</p>
                </div>
              }
            </div>
          </div>
        </div>
      }
    }

  </div>
  `,
})
export class AnalyticsComponent implements OnInit, OnDestroy {
  private readonly svc = inject(PipelineService);
  private readonly destroy$ = new Subject<void>();

  // State
  loading = signal(true);
  selectedPeriod = '30d';
  activeTab = signal<'overview' | 'pipeline' | 'bgm' | 'characters'>('overview');

  // Data signals
  stats = signal<AnalyticsStats | null>(null);
  languageStats = signal<LanguageVideoCount[]>([]);
  nicheStats = signal<NicheVideoCount[]>([]);
  pipelineStages = signal<PipelineStageTime[]>([]);
  bgmHeatmap = signal<BgmUsageHeatmap[]>([]);
  topBgmTracks = signal<TopBgmTrack[]>([]);
  characterStats = signal<CharacterUsageStat[]>([]);

  periods = [
    { value: '7d', label: 'Last 7 Days' },
    { value: '30d', label: 'Last 30 Days' },
    { value: '90d', label: 'Last 90 Days' },
    { value: '1y', label: 'Last Year' }
  ];

  tabs = [
    { id: 'overview' as const, label: 'Overview', icon: '📊' },
    { id: 'pipeline' as const, label: 'Pipeline Performance', icon: '⚡' },
    { id: 'bgm' as const, label: 'BGM Analytics', icon: '🎵' },
    { id: 'characters' as const, label: 'Character Stats', icon: '👤' },
  ];

  bgmNiches = ['Health', 'Tech', 'Education', 'Entertainment', 'Business', 'Cooking', 'Travel'];
  bgmMoods = ['Peaceful', 'Energetic', 'Inspiring', 'Dramatic', 'Happy', 'Mysterious'];

  pipelineStageCards = [
    { name: 'Script Generation', icon: '✍️', avgTime: 12, color: '#3b82f6' },
    { name: 'Voice Synthesis', icon: '🎙️', avgTime: 25, color: '#8b5cf6' },
    { name: 'Image Generation', icon: '🖼️', avgTime: 45, color: '#ec4899' },
    { name: 'Video Assembly', icon: '🎬', avgTime: 35, color: '#f59e0b' },
    { name: 'Review Queue', icon: '⏳', avgTime: 112, color: '#ef4444' },
  ];

  roleDistribution = [
    { name: 'Instructors', icon: '🎓', count: 45 },
    { name: 'Experts', icon: '🧠', count: 38 },
    { name: 'Narrators', icon: '🎤', count: 32 },
    { name: 'Hosts', icon: '👋', count: 28 },
    { name: 'Supporting', icon: '👥', count: 199 },
  ];

  // Mock weekly trends (would come from API)
  weeklyTrends = signal([
    { label: 'Week 1', created: 65, published: 58 },
    { label: 'Week 2', created: 78, published: 72 },
    { label: 'Week 3', created: 92, published: 85 },
    { label: 'Week 4', created: 110, published: 102 },
  ]);

  maxTrend = computed(() => Math.max(...this.weeklyTrends().flatMap(w => [w.created, w.published])));
  maxStageTime = computed(() => Math.max(...this.pipelineStages().map(s => s.averageMinutes), 1));

  statCards = computed<StatCard[]>(() => {
    const s = this.stats();
    if (!s) return [];
    return [
      { title: 'Total Videos', value: s.totalVideos, change: 18, icon: '📺', color: '#3b82f6' },
      { title: 'Languages', value: s.languagesCovered, change: 0, icon: '🌐', color: '#10b981' },
      { title: 'Avg Pipeline', value: `${s.avgPipelineTimeHours}h`, change: -12, icon: '⏱️', color: '#f59e0b' },
      { title: 'BGM Tracks', value: s.bgmTracksUsed, change: 24, icon: '🎵', color: '#ec4899' },
      { title: 'Characters', value: s.charactersCreated, change: 15, icon: '👤', color: '#8b5cf6' },
      { title: 'Pass Rate', value: `${s.reviewPassRate}%`, change: 3, icon: '✅', color: '#10b981' },
    ];
  });

  ngOnInit() {
    this.loadData();
  }

  ngOnDestroy() {
    this.destroy$.next();
    this.destroy$.complete();
  }

  onPeriodChange() {
    this.loadData();
  }

  private loadData() {
    this.loading.set(true);

    forkJoin({
      stats: this.svc.getAnalyticsStats(this.selectedPeriod),
      languages: this.svc.getVideosPerLanguage(),
      niches: this.svc.getVideosPerNiche(),
      pipelineTimes: this.svc.getPipelineStageTimes(),
      bgmHeatmap: this.svc.getBgmUsageHeatmap(),
      topBgm: this.svc.getTopBgmTracks(5),
      characters: this.svc.getCharacterUsageStats(10),
    }).pipe(takeUntil(this.destroy$)).subscribe({
      next: (data) => {
        this.stats.set(data.stats);
        this.languageStats.set(data.languages);
        this.nicheStats.set(data.niches);
        this.pipelineStages.set(data.pipelineTimes);
        this.bgmHeatmap.set(data.bgmHeatmap);
        this.topBgmTracks.set(data.topBgm);
        this.characterStats.set(data.characters);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
      }
    });
  }

  getLanguageName(lang: Language): string {
    return LANGUAGE_META[lang]?.label ?? 'Unknown';
  }

  getLanguagePercent(count: number): number {
    const max = Math.max(...this.languageStats().map(l => l.count), 1);
    return (count / max) * 100;
  }

  getNicheIcon(niche: Niche): string {
    return NICHE_META[niche]?.icon ?? '📄';
  }

  getNicheName(niche: Niche): string {
    return NICHE_META[niche]?.label ?? 'Unknown';
  }

  getHeatmapCell(niche: string, mood: string): BgmUsageHeatmap | undefined {
    return this.bgmHeatmap().find(h => h.niche === niche && h.mood === mood);
  }

  getHeatmapColor(count: number): string {
    const maxCount = 50;
    const intensity = Math.min(count / maxCount, 1);
    // Gradient from slate-700 to blue-500
    const r = Math.round(51 - intensity * 22);
    const g = Math.round(65 + intensity * 65);
    const b = Math.round(85 + intensity * 160);
    return `rgb(${r}, ${g}, ${b})`;
  }
}
