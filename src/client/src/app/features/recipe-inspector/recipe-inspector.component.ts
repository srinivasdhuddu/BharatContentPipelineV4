import { Component, inject, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { SlideshowRecipeService } from '../../core/services/slideshow-recipe.service';
import { SlideshowRecipe, RecipeVerifyResult, ReasonTraceDto } from '../../core/models/slideshow-recipe.models';

/**
 * INNOVATION-LOCK Phase 1.9 — Recipe Inspector.
 *
 * Surface the deterministic SlideshowRecipe to the user so the determinism
 * claim is visible, not buried. Renders:
 *   - signature badge (RSA verify status from the server)
 *   - content hash + canonical metadata
 *   - per-shot timeline (caption, duration, prompt-seed)
 *   - reason inspector grouped by VL.cog.* axis
 *   - download recipe.json button
 *   - re-fetch button used by 02-determinism Playwright spec to assert
 *     identical contentHash across two runs.
 *
 * Route binding: /recipe-inspector?jobId=...&seed=...&language=hi
 */
@Component({
  selector: 'app-recipe-inspector',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
  <div class="max-w-5xl mx-auto px-4 py-6 space-y-6" data-test="recipe-inspector-root">
    <header class="flex items-center justify-between">
      <div>
        <div class="inline-flex items-center gap-2 px-2.5 py-0.5 rounded-full bg-white/5 border border-white/10 mb-1.5">
          <span class="w-1.5 h-1.5 rounded-full bg-emerald-400 animate-pulse"></span>
          <span class="text-[10px] font-medium uppercase tracking-widest text-slate-300">Phase 1.9 · Recipe Inspector</span>
        </div>
        <h1 class="text-2xl sm:text-3xl font-bold bg-gradient-to-r from-white via-emerald-100 to-cyan-200 bg-clip-text text-transparent">
          Deterministic Slideshow Recipe
        </h1>
        <p class="text-slate-400 text-sm mt-1">
          Same (jobId, seed) → byte-equal recipe + RSA-signed.
        </p>
      </div>
      <a routerLink="/" class="text-slate-400 hover:text-white text-sm">← Home</a>
    </header>

    <!-- Inputs -->
    <section class="grid grid-cols-1 sm:grid-cols-5 gap-3 p-4 rounded-xl border border-white/10 bg-slate-900/40">
      <label class="flex flex-col gap-1 sm:col-span-2">
        <span class="text-[11px] uppercase tracking-wider text-slate-400">Job ID</span>
        <input data-test="input-jobId" class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
               [(ngModel)]="jobId" (change)="reload()" />
      </label>
      <label class="flex flex-col gap-1">
        <span class="text-[11px] uppercase tracking-wider text-slate-400">Seed</span>
        <input data-test="input-seed" type="number" class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
               [(ngModel)]="seed" (change)="reload()" />
      </label>
      <label class="flex flex-col gap-1">
        <span class="text-[11px] uppercase tracking-wider text-slate-400">Language</span>
        <select data-test="select-language" class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                [(ngModel)]="language" (change)="reload()">
          <option value="hi">हिन्दी (hi)</option>
          <option value="en">English (en)</option>
        </select>
      </label>
      <button data-test="btn-reload" (click)="reload()"
              class="bg-emerald-500/15 border border-emerald-400/30 text-emerald-200 hover:bg-emerald-500/25 rounded px-3 py-1.5 text-sm font-medium">
        Re-fetch
      </button>
    </section>

    @if (loading()) {
      <div class="text-slate-400 text-sm" data-test="recipe-loading">Loading recipe…</div>
    }
    @if (error()) {
      <div class="text-red-400 text-sm" data-test="recipe-error">{{ error() }}</div>
    }

    @if (recipe(); as r) {
      <!-- Signature badge -->
      <section class="p-4 rounded-xl border border-white/10 bg-slate-900/40 flex flex-wrap items-center gap-4"
               data-test="signature-section">
        <div class="flex items-center gap-2">
          @if (verifyResult()?.valid) {
            <span class="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-emerald-500/15 border border-emerald-400/30 text-emerald-200 text-xs font-semibold uppercase tracking-wider"
                  data-test="signature-badge-valid">
              <span class="w-1.5 h-1.5 rounded-full bg-emerald-400"></span>
              RSA-signed · verified
            </span>
          } @else if (verifyResult() !== null) {
            <span class="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-red-500/15 border border-red-400/30 text-red-200 text-xs font-semibold uppercase tracking-wider"
                  data-test="signature-badge-invalid">
              <span class="w-1.5 h-1.5 rounded-full bg-red-400"></span>
              Signature failed
            </span>
          } @else {
            <span class="text-xs text-slate-400" data-test="signature-badge-pending">Verifying…</span>
          }
        </div>
        <div class="text-xs text-slate-400">
          <span class="text-slate-500">content-hash:</span>
          <span class="font-mono text-slate-200" data-test="content-hash">{{ r.contentHashBlake2b }}</span>
        </div>
        <div class="text-xs text-slate-400">
          <span class="text-slate-500">signature:</span>
          <span class="font-mono text-slate-200" data-test="signature-hex">{{ r.signatureHex }}</span>
        </div>
        <div class="ml-auto flex gap-2">
          <button data-test="btn-download" (click)="download()"
                  class="bg-white/5 border border-white/10 hover:bg-white/10 text-slate-200 rounded px-3 py-1.5 text-xs">
            ⬇ Download recipe.json
          </button>
        </div>
      </section>

      <!-- Shot timeline -->
      <section class="p-4 rounded-xl border border-white/10 bg-slate-900/40" data-test="shots-section">
        <h2 class="text-sm font-semibold text-slate-200 mb-3">
          Shot Timeline · {{ r.plan.shots.length }} shots
        </h2>
        <ul class="divide-y divide-white/5">
          @for (s of r.plan.shots; track s.index) {
            <li class="py-2 flex items-center gap-3 text-sm" [attr.data-test]="'shot-' + s.index">
              <span class="text-xs font-mono text-slate-500 w-8">#{{ s.index }}</span>
              <span class="text-slate-100 flex-1">{{ s.captionText }}</span>
              <span class="text-xs text-slate-400">{{ s.durationSeconds.toFixed(2) }}s</span>
              <span class="text-[10px] font-mono text-slate-500">{{ s.imagePromptSeed }}</span>
            </li>
          }
        </ul>
      </section>

      <!-- Reason trace -->
      <section class="p-4 rounded-xl border border-white/10 bg-slate-900/40" data-test="reasons-section">
        <h2 class="text-sm font-semibold text-slate-200 mb-3">
          Cognition Reasons · {{ r.reasons.length }} traces · {{ namespaceCount() }} kernel axes
        </h2>
        @for (group of reasonGroups(); track group.namespace) {
          <details class="mb-2 group" [attr.data-test]="'reason-group-' + group.namespace">
            <summary class="cursor-pointer text-xs font-mono text-cyan-300 group-open:text-cyan-200">
              <span class="px-1.5 py-0.5 rounded bg-cyan-500/10 border border-cyan-400/20">{{ group.namespace }}</span>
              <span class="text-slate-500 ml-2">{{ group.items.length }} reason(s)</span>
            </summary>
            <ul class="mt-1.5 ml-4 space-y-1">
              @for (it of group.items; track it.message) {
                <li class="text-xs text-slate-300 font-mono"
                    [attr.data-test-ns]="group.namespace">
                  <span class="text-slate-600">[{{ it.stageId }}]</span> {{ it.message }}
                </li>
              }
            </ul>
          </details>
        }
      </section>
    }
  </div>
  `,
})
export class RecipeInspectorComponent {
  private readonly api = inject(SlideshowRecipeService);
  private readonly route = inject(ActivatedRoute);

  jobId = 'demo-job-001';
  seed = 12345;
  language = 'hi';

  readonly recipe = signal<SlideshowRecipe | null>(null);
  readonly verifyResult = signal<RecipeVerifyResult | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  readonly reasonGroups = computed(() => {
    const r = this.recipe();
    if (!r) return [] as { namespace: string; items: ReasonTraceDto[] }[];
    const m = new Map<string, ReasonTraceDto[]>();
    for (const t of r.reasons) {
      const ns = t.namespace || 'unknown';
      if (!m.has(ns)) m.set(ns, []);
      m.get(ns)!.push(t);
    }
    return Array.from(m.entries())
      .map(([namespace, items]) => ({ namespace, items }))
      .sort((a, b) => a.namespace.localeCompare(b.namespace));
  });

  readonly namespaceCount = computed(() => this.reasonGroups().length);

  constructor() {
    const q = this.route.snapshot.queryParamMap;
    if (q.get('jobId')) this.jobId = q.get('jobId')!;
    if (q.get('seed')) this.seed = Number(q.get('seed'));
    if (q.get('language')) this.language = q.get('language')!;
    this.reload();
  }

  reload(): void {
    this.loading.set(true);
    this.error.set(null);
    this.recipe.set(null);
    this.verifyResult.set(null);
    const opts = { jobId: this.jobId, seed: Number(this.seed), language: this.language };
    this.api.getRecipe(opts).subscribe({
      next: r => { this.recipe.set(r); this.loading.set(false); },
      error: e => { this.error.set(e?.message ?? 'Failed to load recipe'); this.loading.set(false); },
    });
    this.api.verify(opts).subscribe({
      next: v => this.verifyResult.set(v),
      error: () => this.verifyResult.set({ valid: false, jobId: this.jobId, shotCount: 0, contentHash: '', signatureHex: '', reasonCount: 0, reasonNamespaces: [] }),
    });
  }

  download(): void {
    const r = this.recipe();
    if (!r) return;
    const blob = new Blob([JSON.stringify(r, null, 2)], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `recipe-${r.jobId}.json`;
    a.setAttribute('data-test', 'download-anchor');
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  }
}
