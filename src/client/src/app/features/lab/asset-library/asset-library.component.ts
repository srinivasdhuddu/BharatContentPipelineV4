import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule, DecimalPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { LabService, LabAssetKind, AssetRow } from '../../../core/services/lab.service';

type FilterKind = 'All' | LabAssetKind;

interface KindChip {
  key: FilterKind;
  label: string;
  icon: string;
  accent: string;     // tailwind color family used for focused ring / count badge
  gradient: string;   // tailwind bg gradient classes
}

const KIND_CHIPS: KindChip[] = [
  { key: 'All',             label: 'Everything',      icon: '✨', accent: 'violet',  gradient: 'from-violet-500/20 via-fuchsia-500/10 to-transparent' },
  { key: 'CinematicVideo',  label: 'Cinematic Reels', icon: '🎬', accent: 'amber',   gradient: 'from-amber-500/20 via-orange-500/10 to-transparent' },
  { key: 'SceneImage',      label: 'Scene Images',    icon: '🖼️', accent: 'cyan',    gradient: 'from-cyan-500/20 via-sky-500/10 to-transparent' },
  { key: 'CharacterImage',  label: 'Characters',      icon: '🧝', accent: 'rose',    gradient: 'from-rose-500/20 via-pink-500/10 to-transparent' },
  { key: 'BackgroundMusic', label: 'Background Music',icon: '🎼', accent: 'emerald', gradient: 'from-emerald-500/20 via-teal-500/10 to-transparent' },
  { key: 'VoiceAudio',      label: 'Narration Takes', icon: '🎙️', accent: 'indigo',  gradient: 'from-indigo-500/20 via-blue-500/10 to-transparent' },
  { key: 'ThumbnailImage',  label: 'Thumbnails',      icon: '🔖', accent: 'lime',    gradient: 'from-lime-500/20 via-green-500/10 to-transparent' }
];

@Component({
  selector: 'app-asset-library',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, DecimalPipe, DatePipe],
  template: `
  <!-- ═══════════════════════════════════════════════════════════════════ -->
  <!-- Asset Library Lab — hero header with aurora background               -->
  <!-- ═══════════════════════════════════════════════════════════════════ -->
  <div class="relative overflow-hidden rounded-2xl border border-slate-800 bg-gradient-to-br from-slate-900 via-slate-900 to-slate-950 p-6 mb-6">
    <!-- aurora blobs -->
    <div class="pointer-events-none absolute -top-16 -left-12 w-72 h-72 rounded-full bg-fuchsia-500/20 blur-3xl"></div>
    <div class="pointer-events-none absolute -bottom-16 -right-10 w-80 h-80 rounded-full bg-cyan-400/20 blur-3xl"></div>

    <div class="relative flex flex-col md:flex-row md:items-end md:justify-between gap-4">
      <div>
        <div class="inline-flex items-center gap-2 px-2.5 py-1 rounded-full bg-white/5 border border-white/10 text-xs text-slate-300 mb-3">
          <span class="w-1.5 h-1.5 rounded-full bg-emerald-400 animate-pulse"></span>
          Creator Studio · Asset Library Lab
        </div>
        <h1 class="text-3xl md:text-4xl font-bold text-white tracking-tight">
          Every frame, voice & rhythm you've ever created —
          <span class="bg-gradient-to-r from-amber-300 via-fuchsia-400 to-cyan-300 bg-clip-text text-transparent">
            one beautiful canvas.
          </span>
        </h1>
        <p class="text-slate-400 text-sm mt-2 max-w-2xl">
          Search, tag and favorite cinematic reels, scene images, character refs, BGM tracks and narration takes.
          Drop any favorite into a new job to compound your craft.
        </p>
      </div>

      <!-- quick stats -->
      @if (stats(); as s) {
      <div class="grid grid-cols-3 md:grid-cols-6 gap-2 text-center min-w-[280px]">
        <div class="rounded-lg bg-white/5 border border-white/10 px-2 py-2">
          <div class="text-amber-300 text-lg font-semibold">{{ s.cinematicVideos }}</div>
          <div class="text-[10px] text-slate-400 uppercase tracking-wider">Reels</div>
        </div>
        <div class="rounded-lg bg-white/5 border border-white/10 px-2 py-2">
          <div class="text-cyan-300 text-lg font-semibold">{{ s.sceneImages }}</div>
          <div class="text-[10px] text-slate-400 uppercase tracking-wider">Scenes</div>
        </div>
        <div class="rounded-lg bg-white/5 border border-white/10 px-2 py-2">
          <div class="text-rose-300 text-lg font-semibold">{{ s.characterImages }}</div>
          <div class="text-[10px] text-slate-400 uppercase tracking-wider">Chars</div>
        </div>
        <div class="rounded-lg bg-white/5 border border-white/10 px-2 py-2">
          <div class="text-emerald-300 text-lg font-semibold">{{ s.backgroundMusic }}</div>
          <div class="text-[10px] text-slate-400 uppercase tracking-wider">BGM</div>
        </div>
        <div class="rounded-lg bg-white/5 border border-white/10 px-2 py-2">
          <div class="text-indigo-300 text-lg font-semibold">{{ s.voiceAudio }}</div>
          <div class="text-[10px] text-slate-400 uppercase tracking-wider">Voices</div>
        </div>
        <div class="rounded-lg bg-white/5 border border-white/10 px-2 py-2">
          <div class="text-pink-300 text-lg font-semibold">{{ s.favorites }}</div>
          <div class="text-[10px] text-slate-400 uppercase tracking-wider">Favs</div>
        </div>
      </div>
      }
    </div>
  </div>

  <!-- ═══════════════════════════════════════════════════════════════════ -->
  <!-- Filter chips                                                        -->
  <!-- ═══════════════════════════════════════════════════════════════════ -->
  <div class="flex items-center gap-2 mb-4 overflow-x-auto pb-2">
    @for (chip of chips; track chip.key) {
      <button (click)="selectKind(chip.key)"
        [class.ring-2]="activeKind() === chip.key"
        [class.ring-amber-400]="activeKind() === chip.key"
        class="group flex items-center gap-2 px-3 py-2 rounded-xl border border-white/10 bg-slate-900/80 hover:bg-slate-800/80 transition-all shrink-0">
        <span class="text-lg leading-none">{{ chip.icon }}</span>
        <span class="text-sm text-slate-200 font-medium">{{ chip.label }}</span>
        @if (countFor(chip.key) > 0) {
          <span class="text-[10px] px-1.5 py-0.5 rounded-full bg-white/10 text-slate-300">{{ countFor(chip.key) }}</span>
        }
      </button>
    }
    <div class="flex-1"></div>
    <!-- Generate new asset -->
    <button (click)="openGenerate()"
      class="flex items-center gap-2 px-3.5 py-2 rounded-xl bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 text-white font-semibold text-sm shadow-lg shadow-fuchsia-500/30 transition-all shrink-0">
      <svg class="w-4 h-4" fill="none" stroke="currentColor" stroke-width="2.5" viewBox="0 0 24 24">
        <path stroke-linecap="round" stroke-linejoin="round" d="M12 4v16m8-8H4"/>
      </svg>
      Generate
    </button>
    <!-- favorites toggle -->
    <button (click)="toggleFavOnly()"
      [class.bg-pink-500]="favoritesOnly()"
      [class.text-white]="favoritesOnly()"
      [class.bg-slate-900]="!favoritesOnly()"
      [class.text-slate-300]="!favoritesOnly()"
      class="flex items-center gap-2 px-3 py-2 rounded-xl border border-white/10 hover:bg-pink-500/80 transition-all shrink-0">
      <span class="text-sm font-medium">★ Favorites</span>
    </button>
  </div>

  <!-- Search -->
  <div class="relative mb-6">
    <svg class="absolute left-3 top-2.5 w-4 h-4 text-slate-500" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
      <path stroke-linecap="round" stroke-linejoin="round" d="M21 21l-6-6m2-5a7 7 0 11-14 0 7 7 0 0114 0z"/>
    </svg>
    <input type="text" [(ngModel)]="query"
      (keyup.enter)="applyFilters()"
      placeholder="Search by name, tag, or relative path …"
      class="w-full pl-10 pr-4 py-2.5 rounded-xl bg-slate-900/60 border border-slate-800 text-sm text-slate-200 placeholder-slate-500 focus:outline-none focus:ring-2 focus:ring-amber-400/40"/>
  </div>

  <!-- ═══════════════════════════════════════════════════════════════════ -->
  <!-- Asset grid                                                          -->
  <!-- ═══════════════════════════════════════════════════════════════════ -->
  @if (lab.loading()) {
    <div class="text-center py-16 text-slate-500 text-sm">Loading assets…</div>
  } @else if (lab.assets().length === 0) {
    <div class="text-center py-16 text-slate-500 text-sm">
      No assets yet. Generate your first cinematic job and come back — this gallery fills up as you create.
    </div>
  } @else {
    <div class="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-4 xl:grid-cols-5 gap-4">
      @for (a of lab.assets(); track a.relativePath) {
        <div class="group relative rounded-xl overflow-hidden border border-slate-800 bg-slate-900/60 hover:border-amber-400/40 transition-all">
          <!-- preview -->
          <div class="aspect-video bg-slate-950 flex items-center justify-center overflow-hidden">
            @switch (a.kind) {
              @case ('CinematicVideo')   { <video [src]="a.url" class="w-full h-full object-cover" muted preload="metadata"></video> }
              @case ('SceneImage')       { <img [src]="a.url" class="w-full h-full object-cover" loading="lazy"/> }
              @case ('CharacterImage')   { <img [src]="a.url" class="w-full h-full object-cover" loading="lazy"/> }
              @case ('ThumbnailImage')   { <img [src]="a.url" class="w-full h-full object-cover" loading="lazy"/> }
              @case ('BackgroundMusic')  { <div class="text-emerald-300 text-4xl">🎼</div> }
              @case ('VoiceAudio')       { <div class="text-indigo-300 text-4xl">🎙️</div> }
              @default                   { <div class="text-slate-500 text-4xl">📄</div> }
            }
          </div>

          <!-- overlay on hover -->
          <div class="absolute inset-0 bg-gradient-to-t from-slate-950/95 via-slate-950/30 to-transparent opacity-0 group-hover:opacity-100 transition-opacity">
            @if (a.kind === 'BackgroundMusic' || a.kind === 'VoiceAudio') {
              <audio [src]="a.url" controls class="absolute bottom-3 left-3 right-3 w-[calc(100%-24px)]"></audio>
            } @else if (a.kind === 'CinematicVideo') {
              <button (click)="playPreview($event, a)" class="absolute inset-0 w-full h-full flex items-center justify-center">
                <span class="w-12 h-12 rounded-full bg-white/90 text-slate-900 flex items-center justify-center text-xl">▶</span>
              </button>
            }
          </div>

          <!-- meta -->
          <div class="p-3">
            <div class="flex items-center gap-2 mb-1">
              <span class="text-[10px] uppercase tracking-wider text-slate-500 font-semibold">{{ a.kind }}</span>
              @if (a.reuseCount > 0) {
                <span class="text-[10px] px-1.5 py-0.5 rounded-full bg-violet-500/20 text-violet-300">↺ {{ a.reuseCount }}</span>
              }
            </div>
            <div class="text-sm text-slate-200 truncate" [title]="a.displayName">{{ a.displayName }}</div>
            <div class="flex items-center justify-between mt-2 text-[11px] text-slate-500">
              <span>{{ a.fileSizeBytes / 1024 | number:'1.0-0' }} KB</span>
              <span>{{ a.modifiedUtc | date:'MMM d, HH:mm' }}</span>
            </div>
          </div>

          <!-- fav button -->
          <button (click)="toggleFav(a)"
            class="absolute top-2 right-2 w-8 h-8 rounded-full backdrop-blur bg-slate-900/70 border border-white/10 flex items-center justify-center hover:bg-pink-500/80 transition-colors"
            [class.text-pink-400]="a.isFavorite"
            [class.text-slate-400]="!a.isFavorite">
            ★
          </button>
        </div>
      }
    </div>

    <!-- pagination -->
    <div class="flex items-center justify-center gap-3 mt-6">
      <button [disabled]="page() <= 1" (click)="prevPage()"
        class="px-3 py-1.5 rounded-lg bg-slate-900 border border-slate-800 text-sm text-slate-300 disabled:opacity-40 hover:bg-slate-800">← Prev</button>
      <span class="text-sm text-slate-400">Page {{ page() }} · {{ lab.totalAssets() }} total</span>
      <button [disabled]="page() * pageSize >= lab.totalAssets()" (click)="nextPage()"
        class="px-3 py-1.5 rounded-lg bg-slate-900 border border-slate-800 text-sm text-slate-300 disabled:opacity-40 hover:bg-slate-800">Next →</button>
    </div>
  }

  <!-- ═══════════════════════════════════════════════════════════════════ -->
  <!-- Generate modal                                                      -->
  <!-- ═══════════════════════════════════════════════════════════════════ -->
  @if (generateOpen()) {
    <div class="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-950/80 backdrop-blur-sm" (click)="closeGenerate()">
      <div class="relative w-full max-w-xl rounded-2xl border border-white/10 bg-slate-900/95 backdrop-blur-xl p-6 shadow-2xl shadow-fuchsia-500/10" (click)="$event.stopPropagation()">
        <div class="absolute -top-20 -right-20 w-64 h-64 rounded-full bg-fuchsia-500/20 blur-3xl pointer-events-none"></div>
        <div class="absolute -bottom-20 -left-20 w-64 h-64 rounded-full bg-amber-500/15 blur-3xl pointer-events-none"></div>

        <div class="relative">
          <div class="flex items-center justify-between mb-4">
            <div>
              <div class="inline-flex items-center gap-2 px-2.5 py-0.5 rounded-full bg-white/5 border border-white/10 mb-1.5">
                <span class="w-1.5 h-1.5 rounded-full bg-amber-400 animate-pulse"></span>
                <span class="text-[10px] font-medium uppercase tracking-widest text-slate-300">GPT-Image</span>
              </div>
              <h2 class="text-xl font-bold bg-gradient-to-r from-amber-200 via-fuchsia-200 to-cyan-200 bg-clip-text text-transparent">Generate new asset</h2>
              <p class="text-slate-400 text-xs mt-1">Describe what you want — scene or character — and we'll paint it into your library.</p>
            </div>
            <button (click)="closeGenerate()" class="p-1.5 rounded-lg text-slate-400 hover:text-white hover:bg-white/10">
              <svg class="w-5 h-5" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" d="M6 18L18 6M6 6l12 12"/>
              </svg>
            </button>
          </div>

          <!-- Kind toggle -->
          <div class="grid grid-cols-2 gap-2 mb-4">
            <button (click)="genKind.set('SceneImage')"
                    [class.border-amber-400]="genKind() === 'SceneImage'"
                    [class.bg-gradient-to-br]="genKind() === 'SceneImage'"
                    [class.from-amber-500\/20]="genKind() === 'SceneImage'"
                    [class.to-cyan-500\/10]="genKind() === 'SceneImage'"
                    class="flex items-center gap-3 p-3 rounded-xl border border-white/10 bg-slate-950/40 hover:bg-white/5 transition-all text-left">
              <div class="text-2xl">🖼️</div>
              <div>
                <div class="text-sm font-semibold text-white">Scene Image</div>
                <div class="text-[11px] text-slate-400">Cinematic wide shot</div>
              </div>
            </button>
            <button (click)="genKind.set('CharacterImage')"
                    [class.border-amber-400]="genKind() === 'CharacterImage'"
                    [class.bg-gradient-to-br]="genKind() === 'CharacterImage'"
                    [class.from-rose-500\/20]="genKind() === 'CharacterImage'"
                    [class.to-fuchsia-500\/10]="genKind() === 'CharacterImage'"
                    class="flex items-center gap-3 p-3 rounded-xl border border-white/10 bg-slate-950/40 hover:bg-white/5 transition-all text-left">
              <div class="text-2xl">🧝</div>
              <div>
                <div class="text-sm font-semibold text-white">Character Portrait</div>
                <div class="text-[11px] text-slate-400">Canonical reference</div>
              </div>
            </button>
          </div>

          <!-- Prompt -->
          <label class="block text-xs font-semibold text-slate-300 uppercase tracking-wider mb-1.5">
            Prompt <span class="text-amber-300">*</span>
          </label>
          <textarea [(ngModel)]="genPrompt" rows="4" [disabled]="generating()"
                    placeholder="e.g. A young Indian sage meditating under a banyan tree at sunrise, golden rays piercing through leaves, mist rolling over a calm river in the background."
                    class="w-full bg-slate-950/60 border border-white/10 text-slate-100 placeholder-slate-500 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/60 focus:ring-2 focus:ring-amber-400/20 resize-none"></textarea>

          <!-- Art style (optional) -->
          <label class="block text-xs font-semibold text-slate-300 uppercase tracking-wider mt-4 mb-1.5">
            Art style <span class="text-slate-500 font-normal normal-case">· optional · defaults to cinematic 2.5D</span>
          </label>
          <input type="text" [(ngModel)]="genArtStyle" [disabled]="generating()"
                 placeholder="Traditional Indian painting · watercolour · photoreal · anime …"
                 class="w-full bg-slate-950/60 border border-white/10 text-slate-100 placeholder-slate-500 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/60 focus:ring-2 focus:ring-amber-400/20"/>

          <!-- Status -->
          @if (genError()) {
            <div class="mt-4 p-3 rounded-lg bg-rose-500/10 border border-rose-500/30 text-rose-200 text-sm">
              {{ genError() }}
            </div>
          }

          <!-- Actions -->
          <div class="flex items-center gap-3 mt-5">
            <button (click)="submitGenerate()"
                    [disabled]="generating() || !genPrompt.trim()"
                    class="flex-1 inline-flex items-center justify-center gap-2 px-5 py-2.5 rounded-xl bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 disabled:opacity-40 disabled:cursor-not-allowed text-white font-semibold text-sm shadow-lg shadow-fuchsia-500/30 transition-all">
              @if (generating()) {
                <svg class="w-4 h-4 animate-spin" fill="none" viewBox="0 0 24 24">
                  <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"/>
                  <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4z"/>
                </svg>
                Painting…
              } @else {
                ✨ Generate
              }
            </button>
            <button (click)="closeGenerate()" [disabled]="generating()"
                    class="px-4 py-2.5 rounded-xl bg-white/5 border border-white/10 hover:bg-white/10 text-slate-300 text-sm">
              Cancel
            </button>
          </div>
          <p class="text-[11px] text-slate-500 mt-3">
            Scene images take ~15–25s · character portraits ~20–30s. The result will appear at the top of your library.
          </p>
        </div>
      </div>
    </div>
  }
  `,
})
export class AssetLibraryComponent implements OnInit {
  readonly lab = inject(LabService);

  chips = KIND_CHIPS;
  readonly activeKind = signal<FilterKind>('All');
  readonly favoritesOnly = signal(false);
  readonly page = signal(1);
  readonly pageSize = 60;
  query = '';

  // Generate modal state
  readonly generateOpen = signal(false);
  readonly genKind = signal<'SceneImage' | 'CharacterImage'>('SceneImage');
  readonly generating = signal(false);
  readonly genError = signal<string | null>(null);
  genPrompt = '';
  genArtStyle = '';

  stats = this.lab.stats;

  ngOnInit() {
    this.applyFilters();
    this.lab.refreshStats();
  }

  countFor(kind: FilterKind): number {
    if (kind === 'All') return this.lab.totalAssets();
    return this.lab.countsByKind()[kind] ?? 0;
  }

  selectKind(k: FilterKind) { this.activeKind.set(k); this.page.set(1); this.applyFilters(); }
  toggleFavOnly()           { this.favoritesOnly.update(v => !v); this.page.set(1); this.applyFilters(); }
  prevPage()                { this.page.update(p => Math.max(1, p - 1)); this.applyFilters(); }
  nextPage()                { this.page.update(p => p + 1); this.applyFilters(); }

  applyFilters() {
    this.lab.refreshAssets({
      kind: this.activeKind() === 'All' ? undefined : this.activeKind() as LabAssetKind,
      q: this.query || undefined,
      favoritesOnly: this.favoritesOnly(),
      page: this.page(),
      pageSize: this.pageSize
    });
  }

  toggleFav(a: AssetRow) {
    const next = !a.isFavorite;
    this.lab.toggleFavorite(a.relativePath, a.kind, next).subscribe({
      next: () => {
        this.lab.assets.update(arr =>
          arr.map(r => r.relativePath === a.relativePath ? { ...r, isFavorite: next } : r));
        this.lab.refreshStats();
      }
    });
  }

  playPreview(ev: Event, a: AssetRow) {
    ev.stopPropagation();
    const btn = ev.currentTarget as HTMLElement;
    const card = btn.closest('.group');
    const vid = card?.querySelector('video');
    if (vid) { vid.muted = false; vid.play(); }
  }

  // ─── Generate ─────────────────────────────────────────────────────
  openGenerate() {
    this.genPrompt = '';
    this.genArtStyle = '';
    this.genError.set(null);
    this.generateOpen.set(true);
  }
  closeGenerate() {
    if (this.generating()) return;
    this.generateOpen.set(false);
  }
  submitGenerate() {
    const prompt = this.genPrompt.trim();
    if (!prompt) { this.genError.set('Prompt is required.'); return; }
    this.generating.set(true);
    this.genError.set(null);
    this.lab.generateAsset({
      kind: this.genKind(),
      prompt,
      artStyle: this.genArtStyle.trim() || undefined
    }).subscribe({
      next: resp => {
        this.generating.set(false);
        if (resp.success) {
          this.generateOpen.set(false);
          this.activeKind.set(this.genKind());
          this.page.set(1);
          this.applyFilters();
          this.lab.refreshStats();
        } else {
          this.genError.set(resp.message ?? 'Generation failed.');
        }
      },
      error: err => {
        this.generating.set(false);
        this.genError.set(err?.error?.message ?? err?.message ?? 'Network error while generating.');
      }
    });
  }
}
