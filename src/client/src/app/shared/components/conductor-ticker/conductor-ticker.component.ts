// BNOS Phase J-1 — Conductor Live Ticker.
//
// Top-of-screen chrome that renders the last 5 conductor events as compact
// glyph chips with relative timestamps. Subscribes to BrainHubService.recent
// (a single shared signal — one hub connection per session per ADR-0012).
//
// World-class polish notes:
//   • Pure passive surface — no writes, no clicks-that-act-now (a click
//     opens /conductor for the full event tape).
//   • Glyph palette is mnemonic per ConductorEventKind so an experienced
//     operator can read the strip at a glance without decoding labels.
//   • When the hub is offline the strip degrades to a quiet "telemetry
//     paused" pill — never panics, never blocks the rest of the chrome.

import { Component, computed, inject, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { BrainHubService, ConductorEvent, ConductorEventKind } from '../../../core/realtime/brain-hub.service';

interface GlyphInfo { readonly glyph: string; readonly hue: string; readonly title: string; }

const GLYPHS: Readonly<Record<ConductorEventKind, GlyphInfo>> = {
  'stage.start':           { glyph: '▶', hue: 'text-cyan-300',    title: 'Stage start' },
  'stage.end':             { glyph: '■', hue: 'text-emerald-300', title: 'Stage end' },
  'multiverse.frontier':   { glyph: '✦', hue: 'text-fuchsia-300', title: 'Multiverse frontier' },
  'multiverse.collapse':   { glyph: '◈', hue: 'text-violet-300',  title: 'Multiverse collapse' },
  'render.short-circuit':  { glyph: '⚡', hue: 'text-amber-300',   title: 'Render short-circuit' },
  'cache.prewarm':         { glyph: '◉', hue: 'text-teal-300',    title: 'Cache prewarm' },
  'audit.row':             { glyph: '▣', hue: 'text-slate-300',   title: 'Audit row' },
};

@Component({
  selector: 'bnos-conductor-ticker',
  standalone: true,
  template: `
    <button type="button"
      (click)="open()"
      class="group flex items-center gap-2 px-3 py-1 rounded-full border border-white/10 bg-white/5 hover:bg-white/10 hover:border-white/20 transition-colors"
      [attr.aria-label]="'Open conductor — ' + status()"
      [title]="status()"
    >
      <span class="relative flex h-2 w-2">
        @if (hub.connected()) {
          <span class="absolute inline-flex h-full w-full rounded-full bg-emerald-400 opacity-60 animate-ping"></span>
          <span class="relative inline-flex rounded-full h-2 w-2 bg-emerald-400"></span>
        } @else {
          <span class="relative inline-flex rounded-full h-2 w-2 bg-slate-500"></span>
        }
      </span>
      <span class="text-[11px] uppercase tracking-wider text-slate-400 group-hover:text-slate-200">Conductor</span>
      <span class="flex items-center gap-1 ml-1">
        @for (g of glyphStrip(); track g.atIso) {
          <span class="text-sm leading-none {{ g.hue }}" [title]="g.title + ' · ' + g.atIso">{{ g.glyph }}</span>
        }
        @if (glyphStrip().length === 0) {
          <span class="text-[11px] italic text-slate-500">{{ hub.connected() ? 'idle' : 'paused' }}</span>
        }
      </span>
    </button>
  `,
})
export class ConductorTickerComponent implements OnInit {
  protected readonly hub = inject(BrainHubService);
  private readonly router = inject(Router);

  protected readonly glyphStrip = computed(() => {
    const last5 = this.hub.recent().slice(0, 5);
    return last5.map(e => ({ ...GLYPHS[e.kind], atIso: e.atIso }));
  });

  protected readonly status = computed(() => {
    const c = this.hub.connected();
    const n = this.hub.recent().length;
    if (!c) return 'Conductor telemetry paused — click to open the full tape.';
    if (n === 0) return 'Conductor connected — no recent events.';
    return `${n} recent conductor events — click to open the tape.`;
  });

  ngOnInit(): void {
    // Fire-and-forget; brain hub gracefully degrades if /hubs/brain is absent.
    void this.hub.connect();
  }

  protected open(): void {
    void this.router.navigateByUrl('/conductor');
  }
}
