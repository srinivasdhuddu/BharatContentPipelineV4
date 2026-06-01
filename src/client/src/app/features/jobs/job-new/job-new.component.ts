import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { PipelineService } from '../../../core/services/pipeline.service';
import { CreateJobRequest, Niche, NICHE_META, Language, LANGUAGE_META, RenderMode } from '../../../core/models/pipeline.models';

const TONE_OPTIONS = [
  { value: 'Educational, engaging, respectful, inspiring',    label: 'Educational',    desc: 'Clear, informative, fact-driven' },
  { value: 'Storytelling, narrative, vivid, dramatic',        label: 'Storytelling',   desc: 'Narrative-driven with drama' },
  { value: 'Conversational, friendly, modern, relatable',     label: 'Conversational', desc: 'Casual & easy to follow' },
  { value: 'Devotional, reverent, lyrical, meditative',       label: 'Devotional',     desc: 'Spiritual & reverential' },
];

// RM.8 — render-mode picker. Four cards exactly (one per IRenderEngine).
// Default highlighted = CinematicBasic (Cinematic 2.5D, the RM.2 sweet-spot
// default per ADR-0002). Slideshow stays available as the fast/safe option;
// Blender 3D and Auto-direct surface RM.3 / RM.4 to power users.
const RENDER_MODE_OPTIONS = [
  { value: RenderMode.CinematicBasic,      icon: '🎞️', label: 'Cinematic 2.5D',  desc: 'Parallax + Ken Burns + lip-sync (default — best balance)', isDefault: true,  badge: 'Default · ~8 min/min' },
  { value: RenderMode.Slideshow,           icon: '🖼️', label: 'Slideshow',       desc: 'Shotstack slideshow (fast & cheapest)',                    isDefault: false, badge: 'Fastest · ~2 min/min' },
  { value: RenderMode.BlenderParametric,   icon: '🎮', label: 'Blender 3D',      desc: 'Parametric 3D render — high quality, async queue',          isDefault: false, badge: 'Premium · ~30 min/min' },
  { value: RenderMode.BlenderAutoDirected, icon: '�', label: 'Auto-direct',     desc: 'AI picks Blender camera/archetype from emotion + complexity', isDefault: false, badge: 'Smart · ~30 min/min' },
];

const ART_STYLE_OPTIONS = [
  { value: '',                       label: 'Auto',        desc: 'Let Style service decide' },
  { value: 'realistic-cinematic',    label: 'Cinematic',   desc: 'Photorealistic · shallow DOF' },
  { value: 'watercolor-storybook',   label: 'Watercolor',  desc: 'Soft, painterly, storybook' },
  { value: 'anime-2d',               label: 'Anime 2D',    desc: 'Hand-drawn cel-shaded' },
  { value: 'oil-painting',           label: 'Oil Paint',   desc: 'Rich textures, classical feel' },
];

@Component({
  selector: 'app-job-new',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
  <div class="max-w-3xl mx-auto space-y-6 px-2 sm:px-0">

    <!-- Cinematic header -->
    <section class="relative overflow-hidden rounded-2xl border border-white/10 bg-slate-900/40 backdrop-blur-xl p-6">
      <div class="absolute -top-16 -right-16 w-64 h-64 rounded-full bg-fuchsia-500/15 blur-3xl"></div>
      <div class="absolute -bottom-16 -left-16 w-72 h-72 rounded-full bg-amber-500/10 blur-3xl"></div>
      <div class="relative flex items-center gap-3">
        <a routerLink="/jobs" class="p-2 text-slate-400 hover:text-white hover:bg-white/10 rounded-lg transition-colors">
          <svg class="w-5 h-5" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
            <path stroke-linecap="round" stroke-linejoin="round" d="M15 19l-7-7 7-7"/>
          </svg>
        </a>
        <div>
          <div class="inline-flex items-center gap-2 px-2.5 py-0.5 rounded-full bg-white/5 border border-white/10 mb-1.5">
            <span class="w-1.5 h-1.5 rounded-full bg-amber-400 animate-pulse"></span>
            <span class="text-[10px] font-medium uppercase tracking-widest text-slate-300">New Creation</span>
          </div>
          <h1 class="text-2xl sm:text-3xl font-bold bg-gradient-to-r from-white via-amber-100 to-fuchsia-200 bg-clip-text text-transparent">Generate New Content</h1>
          <p class="text-slate-400 text-sm mt-1">One topic → 11 language videos, fully automated</p>
        </div>
      </div>
    </section>

    @if (submitted()) {
      <!-- Success state -->
      <div class="relative overflow-hidden rounded-2xl border border-emerald-500/30 bg-gradient-to-br from-emerald-500/15 via-teal-500/5 to-cyan-500/10 backdrop-blur-xl p-8 text-center">
        <div class="absolute -top-16 -right-16 w-64 h-64 rounded-full bg-emerald-400/20 blur-3xl"></div>
        <div class="relative">
          <div class="text-5xl mb-3">🚀</div>
          <h2 class="text-white text-xl font-bold mb-2">Job Created!</h2>
          <p class="text-slate-300 text-sm mb-5">Your content pipeline is now running. 11 language videos will be generated automatically.</p>
          <div class="flex flex-col sm:flex-row items-center justify-center gap-3">
            <a [routerLink]="['/jobs', createdJobId()]"
               class="w-full sm:w-auto px-5 py-2.5 bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 text-white font-semibold rounded-xl transition-all text-sm text-center shadow-lg shadow-fuchsia-500/30">
              Track Progress →
            </a>
            <a routerLink="/jobs/new"
               (click)="reset()"
               class="w-full sm:w-auto px-5 py-2.5 bg-white/10 border border-white/10 hover:bg-white/15 text-slate-200 font-medium rounded-xl transition-colors text-sm text-center">
              New Job
            </a>
          </div>
        </div>
      </div>
    } @else {
      <!-- Form -->
      <form (ngSubmit)="submit()" #f="ngForm" class="space-y-4 sm:space-y-6">

        <!-- Topic -->
        <div class="bg-slate-800/50 border border-slate-700/50 rounded-xl p-4 sm:p-5">
          <label class="block text-white font-medium mb-1 sm:mb-2 text-sm sm:text-base">
            Topic <span class="text-amber-300">*</span>
          </label>
          <p class="text-slate-400 text-[10px] sm:text-xs mb-2 sm:mb-3">Be specific — better topics produce richer scripts. Include the chapter, era, or angle.</p>
          <textarea name="topic" [(ngModel)]="form.topic" required minlength="10" maxlength="300"
                    rows="3"
                    placeholder="e.g. Bhagavad Gita Chapter 2 Verse 47 — Karma Yoga: Act Without Attachment to Results"
                    class="w-full bg-slate-900 border border-slate-700 text-slate-200 placeholder-slate-500 rounded-lg px-3 sm:px-4 py-2 sm:py-3 text-xs sm:text-sm focus:outline-none focus:border-amber-400/60 focus:ring-2 focus:ring-amber-400/20 transition-all resize-none"
                    [class.border-red-500]="f.submitted && f.controls['topic']?.invalid">
          </textarea>
          <div class="flex justify-between mt-1">
            @if (f.submitted && f.controls['topic']?.invalid) {
              <span class="text-red-400 text-[10px] sm:text-xs">Please enter a topic (at least 10 characters)</span>
            } @else {
              <span></span>
            }
            <span class="text-slate-500 text-[10px] sm:text-xs">{{ form.topic.length }}/300</span>
          </div>
        </div>

        <!-- Niche -->
        <div class="bg-slate-800/50 border border-slate-700/50 rounded-xl p-4 sm:p-5">
          <label class="block text-white font-medium mb-1 sm:mb-2 text-sm sm:text-base">
            Content Niche <span class="text-amber-300">*</span>
          </label>
          <p class="text-slate-400 text-[10px] sm:text-xs mb-3 sm:mb-4">OpenAI is fine-tuned with deep knowledge for each niche.</p>
          <div class="grid grid-cols-2 xs:grid-cols-3 sm:grid-cols-4 gap-2 sm:gap-3">
            @for (n of nicheOptions; track n.value) {
              <button type="button"
                      (click)="form.niche = n.value"
                      [class]="nicheCardClass(n.value)">
                <span class="text-xl sm:text-2xl">{{ n.icon }}</span>
                <span class="text-[10px] sm:text-xs font-medium text-center leading-tight">{{ n.label }}</span>
                @if (form.niche === n.value) {
                  <span class="absolute top-1 right-1 sm:top-2 sm:right-2 w-3 h-3 sm:w-4 sm:h-4 bg-gradient-to-br from-amber-400 to-fuchsia-500 rounded-full flex items-center justify-center shadow-lg shadow-fuchsia-500/40">
                    <svg class="w-2 h-2 sm:w-2.5 sm:h-2.5 text-white" fill="currentColor" viewBox="0 0 20 20">
                      <path fill-rule="evenodd" d="M16.707 5.293a1 1 0 010 1.414l-8 8a1 1 0 01-1.414 0l-4-4a1 1 0 011.414-1.414L8 12.586l7.293-7.293a1 1 0 011.414 0z" clip-rule="evenodd"/>
                    </svg>
                  </span>
                }
              </button>
            }
          </div>
          @if (f.submitted && form.niche === null) {
            <p class="text-red-400 text-[10px] sm:text-xs mt-2">Please select a content niche</p>
          }
        </div>

        <!-- Tone -->
        <div class="bg-slate-800/50 border border-slate-700/50 rounded-xl p-4 sm:p-5">
          <label class="block text-white font-medium mb-1 sm:mb-2 text-sm sm:text-base">Tone & Style</label>
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-2 sm:gap-3">
            @for (t of toneOptions; track t.value) {
              <button type="button"
                      (click)="form.toneStyle = t.value"
                      [class]="toneCardClass(t.value)">
                <span class="font-medium text-xs sm:text-sm">{{ t.label }}</span>
                <span class="text-[10px] sm:text-xs text-slate-400 mt-0.5">{{ t.desc }}</span>
              </button>
            }
          </div>
        </div>

        <!-- Render Mode (V3.1 Cognitive Cinematic Engine) -->
        <div class="bg-slate-800/50 border border-slate-700/50 rounded-xl p-4 sm:p-5">
          <label class="block text-white font-medium mb-1 sm:mb-2 text-sm sm:text-base">
            Render Mode <span class="text-slate-500 text-xs font-normal">· V3.1 · 4 engines</span>
          </label>
          <p class="text-slate-400 text-[10px] sm:text-xs mb-3 sm:mb-4">
            Pick how the video gets rendered. <span class="text-amber-300">Cinematic 2.5D</span> is the
            default — best balance of quality and speed. Slideshow is fastest. Blender 3D is highest
            quality (queues async). Auto-direct lets AI pick Blender camera/archetype per scene.
          </p>
          <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-2 sm:gap-3">
            @for (m of renderModeOptions; track m.value) {
              <button type="button"
                      (click)="form.renderMode = m.value"
                      [class]="renderModeCardClass(m.value)">
                <span class="text-xl sm:text-2xl">{{ m.icon }}</span>
                <span class="font-medium text-xs sm:text-sm mt-1">{{ m.label }}</span>
                <span class="text-[10px] sm:text-xs text-slate-400 mt-0.5 text-center">{{ m.desc }}</span>
                <span class="text-[9px] sm:text-[10px] uppercase tracking-wider text-amber-300/80 mt-1.5 px-1.5 py-0.5 rounded bg-amber-500/10 border border-amber-500/20">{{ m.badge }}</span>
              </button>
            }
          </div>
        </div>

        <!-- Style Hint (only when Cinematic/Both) -->
        @if (form.renderMode !== undefined && form.renderMode !== 0) {
          <div class="bg-slate-800/50 border border-slate-700/50 rounded-xl p-4 sm:p-5">
            <label class="block text-white font-medium mb-1 sm:mb-2 text-sm sm:text-base">
              Art Style <span class="text-slate-500 text-xs font-normal">· locks deterministic StyleProfile</span>
            </label>
            <p class="text-slate-400 text-[10px] sm:text-xs mb-3 sm:mb-4">
              Style is independent of Render Mode — both Cinematic 2.5D and Cinematic Full offer the
              same palette. StyleService computes a stable ContentHash from this choice so every
              asset (character portraits, scene images, overlays) uses the identical look.
            </p>
            <div class="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-5 gap-2 sm:gap-3">
              @for (s of artStyleOptions; track s.value) {
                <button type="button"
                        (click)="setArtStyle(s.value)"
                        [class]="artStyleCardClass(s.value)">
                  <span class="font-medium text-xs sm:text-sm">{{ s.label }}</span>
                  <span class="text-[10px] sm:text-xs text-slate-400 mt-0.5 text-center leading-tight">{{ s.desc }}</span>
                </button>
              }
            </div>
          </div>
        }

        <!-- Primary Language -->
        <div class="bg-slate-800/50 border border-slate-700/50 rounded-xl p-4 sm:p-5">
          <label class="block text-white font-medium mb-1 sm:mb-2 text-sm sm:text-base">
            Primary Language <span class="text-amber-300">*</span>
          </label>
          <p class="text-slate-400 text-[10px] sm:text-xs mb-3 sm:mb-4">
            The primary language script will be the source of truth. After approval, it will be locked and translated to other languages.
          </p>
          <div class="grid grid-cols-3 xs:grid-cols-4 sm:grid-cols-5 md:grid-cols-6 gap-1.5 sm:gap-2">
            @for (lang of languageOptions; track lang.value) {
              <button type="button"
                      (click)="form.primaryLanguage = lang.value"
                      [class]="languageCardClass(lang.value)">
                <span class="text-base sm:text-lg">{{ lang.flag }}</span>
                <span class="text-[10px] sm:text-xs font-medium truncate w-full text-center">{{ lang.label }}</span>
                <span class="text-[8px] sm:text-[10px] text-slate-500">{{ lang.code }}</span>
                @if (form.primaryLanguage === lang.value) {
                  <span class="absolute top-0.5 right-0.5 sm:top-1 sm:right-1 w-2.5 h-2.5 sm:w-3 sm:h-3 bg-gradient-to-br from-amber-400 to-fuchsia-500 rounded-full flex items-center justify-center shadow-lg shadow-fuchsia-500/40">
                    <svg class="w-1.5 h-1.5 sm:w-2 sm:h-2 text-white" fill="currentColor" viewBox="0 0 20 20">
                      <path fill-rule="evenodd" d="M16.707 5.293a1 1 0 010 1.414l-8 8a1 1 0 01-1.414 0l-4-4a1 1 0 011.414-1.414L8 12.586l7.293-7.293a1 1 0 011.414 0z" clip-rule="evenodd"/>
                    </svg>
                  </span>
                }
              </button>
            }
          </div>
        </div>

        <!-- Duration Slider -->
        <div class="bg-slate-800/50 border border-slate-700/50 rounded-xl p-4 sm:p-5">
          <label class="block text-white font-medium mb-1 sm:mb-2 text-sm sm:text-base">
            Video Duration
          </label>
          <p class="text-slate-400 text-[10px] sm:text-xs mb-3 sm:mb-4">Select target video length (5-30 minutes). Longer videos cost more but provide deeper content.</p>
          
          <div class="space-y-3 sm:space-y-4">
            <!-- Slider -->
            <div class="relative">
              <input type="range" 
                     name="durationMinutes" 
                     [(ngModel)]="form.durationMinutes" 
                     min="5" max="30" step="1"
                     class="w-full h-2 bg-slate-700 rounded-lg appearance-none cursor-pointer accent-amber-500">
              
              <!-- Duration Labels -->
              <div class="flex justify-between mt-1 sm:mt-2">
                <span class="text-slate-500 text-[10px] sm:text-xs">5 min</span>
                <span class="text-slate-500 text-[10px] sm:text-xs">15 min</span>
                <span class="text-slate-500 text-[10px] sm:text-xs">30 min</span>
              </div>
            </div>
            
            <!-- Current Selection Display -->
            <div class="flex flex-col sm:flex-row items-start sm:items-center justify-between bg-slate-900/50 border border-slate-700/50 rounded-lg p-2.5 sm:p-3 gap-2 sm:gap-0">
              <div class="flex items-center gap-2 sm:gap-3">
                <div class="w-10 h-10 sm:w-12 sm:h-12 bg-gradient-to-br from-amber-500/20 to-fuchsia-500/15 border border-amber-400/40 rounded-lg flex items-center justify-center">
                  <span class="text-amber-300 text-base sm:text-lg font-bold">{{ form.durationMinutes }}</span>
                </div>
                <div>
                  <p class="text-white font-medium text-sm sm:text-base">{{ form.durationMinutes }} minutes</p>
                  <p class="text-slate-400 text-[10px] sm:text-xs">
                    {{ getDurationDescription(form.durationMinutes) }}
                  </p>
                </div>
              </div>
              
              <div class="text-left sm:text-right w-full sm:w-auto mt-1 sm:mt-0 pl-12 sm:pl-0">
                <p class="text-slate-300 text-xs sm:text-sm">Est. {{ getEstimatedWords(form.durationMinutes) }} words</p>
                <p class="text-slate-500 text-[10px] sm:text-xs">~{{ getEstimatedScenes(form.durationMinutes) }} scenes</p>
              </div>
            </div>
            
            <!-- Cost Estimate -->
            <div class="bg-amber-900/20 border border-amber-700/30 rounded-lg p-2.5 sm:p-3 flex items-center justify-between">
              <div class="flex items-center gap-1.5 sm:gap-2">
                <svg class="w-3.5 h-3.5 sm:w-4 sm:h-4 text-amber-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 8c-1.657 0-3 .895-3 2s1.343 2 3 2 3 .895 3 2-1.343 2-3 2m0-8c1.11 0 2.08.402 2.599 1M12 8V7m0 1v8m0 0v1m0-1c-1.11 0-2.08-.402-2.599-1M21 12a9 9 0 11-18 0 9 9 0 0118 0z"/>
                </svg>
                <span class="text-amber-300 text-xs sm:text-sm">Estimated Cost (11 languages)</span>
              </div>
              <span class="text-amber-400 font-bold text-sm sm:text-base">{{ formatCost(getEstimatedCost(form.durationMinutes)) }}</span>
            </div>
          </div>
        </div>

        <!-- Preview -->
        @if (form.topic && form.niche !== null) {
          <div class="relative overflow-hidden rounded-xl border border-amber-500/30 bg-gradient-to-br from-amber-500/15 via-fuchsia-500/5 to-cyan-500/10 backdrop-blur-xl p-4">
            <div class="absolute -top-10 -right-10 w-40 h-40 rounded-full bg-amber-400/20 blur-3xl"></div>
            <p class="relative text-amber-300 text-xs font-semibold uppercase tracking-widest mb-2">Preview</p>
            <p class="relative text-slate-100 text-sm font-medium line-clamp-2">{{ form.topic }}</p>
            <div class="relative flex items-center gap-2 mt-2 text-xs text-slate-400 flex-wrap">
              <span>{{ nicheIcon(form.niche) }} {{ nicheName(form.niche) }}</span>
              <span>·</span>
              <span class="text-amber-300 font-semibold">{{ languageName(form.primaryLanguage) }} (primary)</span>
              <span>·</span>
              <span>11 languages</span>
              <span>·</span>
              <span>~{{ form.durationMinutes }} min video</span>
              <span>·</span>
              <span class="text-fuchsia-300 font-semibold">{{ formatCost(getEstimatedCost(form.durationMinutes)) }}</span>
            </div>
          </div>
        }

        <!-- Submit -->
        <div class="flex flex-col sm:flex-row items-stretch sm:items-center gap-3 sm:gap-4 pb-4 sm:pb-0">
          <button type="submit"
                  [disabled]="submitting()"
                  class="w-full sm:w-auto px-8 py-3 bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 disabled:opacity-50 disabled:cursor-not-allowed text-white font-semibold rounded-xl transition-all flex items-center justify-center gap-2 text-base shadow-lg shadow-fuchsia-500/30">
            @if (submitting()) {
              <svg class="w-4 h-4 animate-spin" fill="none" viewBox="0 0 24 24">
                <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"/>
                <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4z"/>
              </svg>
              Starting pipeline…
            } @else {
              🚀 Generate Content
            }
          </button>
          <p class="text-slate-500 text-[10px] sm:text-xs text-center sm:text-left">
            OpenAI will generate scripts, translate to 10 languages,<br class="hidden sm:block">
            create voice narration, and assemble videos.
          </p>
        </div>

      </form>
    }

  </div>
  `,
})
export class JobNewComponent {
  private readonly svc    = inject(PipelineService);
  private readonly router = inject(Router);

  form: CreateJobRequest = {
    topic: '',
    niche: null as unknown as Niche,
    toneStyle: TONE_OPTIONS[0].value,
    durationMinutes: 6,
    primaryLanguage: Language.Telugu, // Default to Telugu
    renderMode: RenderMode.CinematicBasic, // RM.8 — default = Cinematic 2.5D (per ADR-0002)
    styleHint: { artStyle: '' },
  };
  durationOptions = Array.from({ length: 26 }, (_, i) => i + 5); // 5 to 30

  submitting   = signal(false);
  submitted    = signal(false);
  createdJobId = signal('');


  nicheOptions = Object.entries(NICHE_META).map(([val, meta]) => ({
    value: +val as Niche, label: meta.label, icon: meta.icon
  }));
  toneOptions = TONE_OPTIONS;
  renderModeOptions = RENDER_MODE_OPTIONS;
  artStyleOptions   = ART_STYLE_OPTIONS;

  // Language options with flags
  languageFlags: Record<Language, string> = {
    [Language.English]: '🇬🇧',
    [Language.Hindi]: '🇮🇳',
    [Language.Telugu]: '🇮🇳',
    [Language.Tamil]: '🇮🇳',
    [Language.Kannada]: '🇮🇳',
    [Language.Malayalam]: '🇮🇳',
    [Language.Bengali]: '🇮🇳',
    [Language.Marathi]: '🇮🇳',
    [Language.Gujarati]: '🇮🇳',
    [Language.Punjabi]: '🇮🇳',
    [Language.Odia]: '🇮🇳',
  };

  languageOptions = Object.entries(LANGUAGE_META).map(([val, meta]) => ({
    value: +val as Language,
    label: meta.label,
    code: meta.code,
    flag: this.languageFlags[+val as Language] || '🌐'
  }));

  nicheCardClass(niche: Niche) {
    const base = 'relative flex flex-col items-center gap-1.5 p-3 rounded-xl border transition-all cursor-pointer ';
    return this.form.niche === niche
      ? base + 'border-amber-400/70 bg-gradient-to-br from-amber-500/15 to-fuchsia-500/10 text-white shadow-lg shadow-fuchsia-500/20'
      : base + 'border-white/10 bg-slate-950/40 text-slate-400 hover:border-slate-500 hover:text-slate-200';
  }

  toneCardClass(tone: string) {
    const base = 'flex flex-col items-start p-3 rounded-xl border transition-all cursor-pointer text-left ';
    return this.form.toneStyle === tone
      ? base + 'border-amber-400/70 bg-gradient-to-br from-amber-500/15 to-fuchsia-500/10 text-white shadow-lg shadow-fuchsia-500/20'
      : base + 'border-white/10 bg-slate-950/40 text-slate-300 hover:border-slate-500';
  }

  languageCardClass(lang: Language) {
    const base = 'relative flex flex-col items-center gap-0.5 p-2 rounded-lg border transition-all cursor-pointer ';
    return this.form.primaryLanguage === lang
      ? base + 'border-amber-400/70 bg-gradient-to-br from-amber-500/15 to-fuchsia-500/10 text-white shadow-lg shadow-fuchsia-500/20'
      : base + 'border-white/10 bg-slate-950/40 text-slate-400 hover:border-slate-500 hover:text-slate-200';
  }

  renderModeCardClass(m: RenderMode) {
    const base = 'flex flex-col items-center p-3 rounded-xl border transition-all cursor-pointer text-center ';
    return this.form.renderMode === m
      ? base + 'border-amber-400/70 bg-gradient-to-br from-amber-500/15 to-fuchsia-500/10 text-white shadow-lg shadow-fuchsia-500/20'
      : base + 'border-white/10 bg-slate-950/40 text-slate-300 hover:border-slate-500';
  }

  artStyleCardClass(value: string) {
    const base = 'flex flex-col items-center p-2.5 rounded-lg border transition-all cursor-pointer ';
    const current = this.form.styleHint?.artStyle ?? '';
    return current === value
      ? base + 'border-amber-400/70 bg-gradient-to-br from-amber-500/15 to-fuchsia-500/10 text-white shadow-lg shadow-fuchsia-500/20'
      : base + 'border-white/10 bg-slate-950/40 text-slate-300 hover:border-slate-500';
  }

  setArtStyle(value: string) {
    this.form.styleHint = { ...(this.form.styleHint ?? {}), artStyle: value };
  }

  nicheIcon(niche: Niche | null) {
    if (niche === null) return '';
    return NICHE_META[niche]?.icon ?? '';
  }
  nicheName(niche: Niche | null) {
    if (niche === null) return '';
    return NICHE_META[niche]?.label ?? '';
  }
  
  languageName(lang: Language | undefined) {
    if (lang === undefined) return 'Not Selected';
    return LANGUAGE_META[lang]?.label ?? 'Unknown';
  }

  submit() {
    if (!this.form.topic || this.form.topic.length < 10 || this.form.niche === null) return;
    this.submitting.set(true);
    this.svc.createJob(this.form).subscribe({
      next: (id) => {
        this.createdJobId.set(id);
        this.submitting.set(false);
        this.submitted.set(true);
      },
      error: () => this.submitting.set(false),
    });
  }

  reset() {
  this.submitted.set(false);
  this.form = { topic: '', niche: null as unknown as Niche, toneStyle: TONE_OPTIONS[0].value, durationMinutes: 6, primaryLanguage: Language.Telugu, renderMode: RenderMode.CinematicBasic, styleHint: { artStyle: '' } };
  }

  // Duration helpers
  getDurationDescription(minutes: number): string {
    if (minutes <= 7) return 'Short explainer, quick overview';
    if (minutes <= 12) return 'Standard educational content';
    if (minutes <= 18) return 'In-depth exploration with examples';
    if (minutes <= 24) return 'Comprehensive deep-dive';
    return 'Extended documentary-style content';
  }

  getEstimatedWords(minutes: number): number {
    // ~150 words per minute for narration
    return Math.round(minutes * 150);
  }

  getEstimatedScenes(minutes: number): number {
    // ~2 scenes per minute
    return Math.round(minutes * 2);
  }

  getEstimatedCost(minutes: number): number {
    // Base cost + per-minute scaling for 11 languages
    const baseCost = 0.50;
    const perMinuteCost = 0.15;
    return baseCost + (minutes * perMinuteCost);
  }

  formatCost(value: number): string {
    return '$' + value.toFixed(2);
  }
}
