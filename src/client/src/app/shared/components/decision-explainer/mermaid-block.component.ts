// BNOS Phase J-7 — Mermaid block (BENCHMARK).
//
// Renders a Mermaid diagram with the same graceful-degrade discipline as
// BrainHubService: dynamic import the mermaid package and fall back to a
// readable code block if the package is absent at runtime. This keeps
// production bundles slim — only the personas that actually open an
// explainer with mermaid pull the lib in.
//
// Why benchmark: most explainer surfaces in this category either bake
// mermaid as a hard runtime dep (bloating every bundle) or punt and ship
// only source. This block ships BOTH: the rendered SVG when possible, and
// the source as a copy-able fallback when not — same component, same API,
// zero per-call configuration. The auditor never sees a broken view.
//
// Failure modes are explicit:
//   • lib absent          → show "library unavailable" + source as <pre>
//   • parse error         → show the parse error + source
//   • render success      → show SVG + a "view source" toggle
//
// State is local; the component is pure with respect to its `source` input.

import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  input,
  signal,
} from '@angular/core';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';

type RenderState =
  | { readonly kind: 'idle' }
  | { readonly kind: 'rendering' }
  | { readonly kind: 'ok';   readonly svg: string }
  | { readonly kind: 'fail'; readonly message: string };

let mermaidLibPromise: Promise<unknown> | null = null;
let mermaidInitialized = false;

async function loadMermaid(): Promise<any | null> {
  if (mermaidLibPromise === null) {
    mermaidLibPromise = import(/* webpackChunkName: "mermaid" */ 'mermaid' as string).catch(() => null);
  }
  const mod: any = await mermaidLibPromise;
  if (!mod) return null;
  const lib = mod.default ?? mod;
  if (!mermaidInitialized && lib && typeof lib.initialize === 'function') {
    try {
      lib.initialize({
        startOnLoad: false,
        securityLevel: 'strict',
        theme: 'dark',
        themeVariables: {
          background:        '#0f172a',
          primaryColor:      '#1e293b',
          primaryTextColor:  '#e2e8f0',
          primaryBorderColor:'#334155',
          lineColor:         '#64748b',
          fontFamily:        'ui-sans-serif, system-ui',
        },
      });
      mermaidInitialized = true;
    } catch { /* ignore */ }
  }
  return lib;
}

let nextId = 0;

@Component({
  standalone: true,
  selector: 'bnos-mermaid-block',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="rounded-lg border border-white/5 bg-slate-950/60 overflow-hidden">
      @switch (state().kind) {
        @case ('rendering') {
          <p class="text-[11px] text-slate-500 italic px-3 py-6 text-center">Rendering diagram…</p>
        }
        @case ('ok') {
          <div class="flex items-center justify-end px-2 py-1 border-b border-white/5">
            <button type="button" (click)="toggleSource()"
              class="text-[10px] uppercase tracking-wider px-2 py-0.5 rounded text-slate-400 hover:text-slate-200 hover:bg-white/5">
              {{ showSource() ? 'hide source' : 'view source' }}
            </button>
          </div>
          <div class="px-3 py-3 overflow-x-auto" [innerHTML]="safeSvg()"></div>
          @if (showSource()) {
            <pre class="text-[11px] font-mono text-slate-400 px-3 py-2 border-t border-white/5 overflow-x-auto">{{ source() }}</pre>
          }
        }
        @case ('fail') {
          <div class="px-3 py-3 space-y-2">
            <p class="text-[11px] text-amber-300/80">
              {{ failMessage() }} — falling back to source.
            </p>
            <pre class="text-[11px] font-mono text-slate-400 overflow-x-auto">{{ source() }}</pre>
          </div>
        }
        @default {
          <pre class="text-[11px] font-mono text-slate-400 px-3 py-2 overflow-x-auto">{{ source() }}</pre>
        }
      }
    </div>
  `,
})
export class MermaidBlockComponent {
  readonly source = input<string>('');

  protected readonly state = signal<RenderState>({ kind: 'idle' });
  protected readonly showSource = signal(false);

  private readonly host = inject(DomSanitizer);
  private readonly diagramId = `bnos-mermaid-${++nextId}`;
  private renderToken = 0;

  constructor() {
    effect(() => {
      const src = this.source();
      const token = ++this.renderToken;
      if (!src.trim()) {
        this.state.set({ kind: 'idle' });
        return;
      }
      this.state.set({ kind: 'rendering' });
      void this.render(src, token);
    });
  }

  protected toggleSource(): void {
    this.showSource.update(v => !v);
  }

  protected safeSvg(): SafeHtml {
    const s = this.state();
    return s.kind === 'ok' ? this.host.bypassSecurityTrustHtml(s.svg) : '';
  }

  protected failMessage(): string {
    const s = this.state();
    return s.kind === 'fail' ? s.message : '';
  }

  private async render(source: string, token: number): Promise<void> {
    const lib = await loadMermaid();
    if (token !== this.renderToken) return;
    if (!lib) {
      this.state.set({ kind: 'fail', message: 'mermaid library unavailable' });
      return;
    }
    try {
      const result = await lib.render(this.diagramId, source);
      if (token !== this.renderToken) return;
      const svg: string = typeof result === 'string' ? result : result?.svg ?? '';
      if (!svg) {
        this.state.set({ kind: 'fail', message: 'render returned empty SVG' });
        return;
      }
      this.state.set({ kind: 'ok', svg });
    } catch (err) {
      if (token !== this.renderToken) return;
      const msg = err instanceof Error ? err.message : 'parse error';
      this.state.set({ kind: 'fail', message: msg });
    }
  }
}
