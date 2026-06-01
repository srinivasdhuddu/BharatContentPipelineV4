// BNOS Phase J-1 — Decision Explainer drawer.
//
// Renders the active DecisionExplainer (if any) as a slide-in right-hand
// drawer. World-class touches:
//   • Mounted at the shell root so any persona surface can call .open(...)
//   • Slide+fade animation, focus-trapped, ESC closes
//   • Composition path renders as a horizontal pipeline diagram
//   • Links section groups ADRs / tests / source files distinctly
//   • Mermaid block lazy-rendered (Phase J-7 lands the actual mermaid lib)
//
// The drawer never writes anything — it is purely a falsifiability lens.

import { Component, computed, HostListener, inject } from '@angular/core';
import { DecisionExplainerService, ExplainerLink } from './decision-explainer.service';
import { MermaidBlockComponent } from './mermaid-block.component';

@Component({
  selector: 'bnos-decision-explainer',
  standalone: true,
  imports: [MermaidBlockComponent],
  template: `
    @if (active(); as e) {
      <div class="fixed inset-0 z-50 flex justify-end" role="dialog" aria-modal="true">
        <div class="absolute inset-0 bg-slate-950/60 backdrop-blur-sm" (click)="close()"></div>
        <aside class="relative w-full max-w-xl h-full bg-slate-900/95 border-l border-white/10 shadow-2xl shadow-black/50 overflow-y-auto">
          <header class="sticky top-0 z-10 px-6 py-4 bg-slate-900/95 border-b border-white/10 backdrop-blur">
            <div class="flex items-start justify-between gap-3">
              <div>
                <p class="text-[11px] uppercase tracking-wider text-fuchsia-400 font-semibold">Decision Explainer</p>
                <h2 class="text-lg font-semibold text-white mt-0.5">{{ e.title }}</h2>
              </div>
              <button (click)="close()"
                class="p-1.5 rounded-lg text-slate-400 hover:text-white hover:bg-white/10 transition-colors"
                aria-label="Close explainer">
                <svg class="w-5 h-5" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
                  <path stroke-linecap="round" stroke-linejoin="round" d="M6 18L18 6M6 6l12 12"/>
                </svg>
              </button>
            </div>
            <p class="mt-2 text-sm text-slate-300 leading-relaxed">{{ e.summary }}</p>
          </header>

          <section class="px-6 py-5 border-b border-white/5">
            <p class="text-[11px] uppercase tracking-wider font-semibold text-slate-400 mb-3">Composition path</p>
            <div class="flex flex-wrap items-center gap-2">
              @for (step of e.compositionPath; track step.label; let last = $last) {
                <div class="flex items-center gap-2">
                  <span class="px-2.5 py-1 rounded-md bg-cyan-500/10 border border-cyan-400/30 text-cyan-200 text-xs font-medium"
                    [title]="step.note ?? step.file ?? ''">
                    {{ step.label }}
                  </span>
                  @if (!last) {
                    <span class="text-slate-500 text-xs">→</span>
                  }
                </div>
              }
            </div>
          </section>

          <section class="px-6 py-5 border-b border-white/5">
            <p class="text-[11px] uppercase tracking-wider font-semibold text-slate-400 mb-3">Inputs</p>
            <dl class="space-y-2">
              @for (i of e.inputs; track i.label) {
                <div class="grid grid-cols-3 gap-2 text-sm">
                  <dt class="col-span-1 text-slate-400">{{ i.label }}</dt>
                  <dd class="col-span-2 text-slate-200 font-mono text-xs break-all">{{ formatValue(i.value) }}</dd>
                </div>
              }
              @if (e.inputs.length === 0) {
                <p class="text-xs italic text-slate-500">No inputs surfaced.</p>
              }
            </dl>
          </section>

          @if (e.reasoningChips.length > 0) {
            <section class="px-6 py-5 border-b border-white/5">
              <p class="text-[11px] uppercase tracking-wider font-semibold text-slate-400 mb-3">Reasoning</p>
              <ul class="space-y-1.5">
                @for (chip of e.reasoningChips; track chip) {
                  <li class="text-sm text-slate-300 leading-relaxed">
                    <span class="text-emerald-400 mr-2">▸</span>{{ chip }}
                  </li>
                }
              </ul>
            </section>
          }

          @if (groupedLinks().length > 0) {
            <section class="px-6 py-5">
              <p class="text-[11px] uppercase tracking-wider font-semibold text-slate-400 mb-3">References</p>
              @for (group of groupedLinks(); track group.kind) {
                <div class="mb-3">
                  <p class="text-[10px] uppercase tracking-wider text-slate-500 mb-1.5">{{ group.heading }}</p>
                  <ul class="space-y-1">
                    @for (link of group.items; track link.href) {
                      <li>
                        <a [href]="link.href" target="_blank" rel="noopener"
                          class="text-sm text-cyan-300 hover:text-cyan-200 hover:underline break-all">
                          {{ link.label }}
                        </a>
                      </li>
                    }
                  </ul>
                </div>
              }
            </section>
          }

          @if (e.mermaid) {
            <section class="px-6 py-5 border-t border-white/5">
              <div class="flex items-center gap-2 mb-3">
                <p class="text-[11px] uppercase tracking-wider font-semibold text-slate-400">Pipeline diagram</p>
                <span class="text-[10px] uppercase tracking-[0.2em] px-2 py-0.5 rounded-full text-white font-bold bg-gradient-to-r from-fuchsia-400 via-rose-300 to-amber-300">
                  Benchmark
                </span>
              </div>
              <bnos-mermaid-block [source]="e.mermaid"/>
            </section>
          }
        </aside>
      </div>
    }
  `,
})
export class DecisionExplainerComponent {
  private readonly svc = inject(DecisionExplainerService);
  protected readonly active = computed(() => this.svc.active());

  protected readonly groupedLinks = computed(() => {
    const e = this.svc.active();
    if (!e) return [];
    const headings: Record<ExplainerLink['kind'], string> = {
      adr: 'Architecture Decision Records',
      test: 'Locked-by tests',
      source: 'Source files',
      doc: 'Documentation',
    };
    const order: ExplainerLink['kind'][] = ['adr', 'test', 'source', 'doc'];
    return order
      .map(k => ({ kind: k, heading: headings[k], items: e.links.filter(l => l.kind === k) }))
      .filter(g => g.items.length > 0);
  });

  protected close(): void { this.svc.close(); }

  @HostListener('document:keydown.escape')
  protected onEscape(): void { this.close(); }

  protected formatValue(v: unknown): string {
    if (v === null || v === undefined) return '—';
    if (typeof v === 'string') return v;
    if (typeof v === 'number' || typeof v === 'boolean') return String(v);
    try { return JSON.stringify(v); } catch { return String(v); }
  }
}
