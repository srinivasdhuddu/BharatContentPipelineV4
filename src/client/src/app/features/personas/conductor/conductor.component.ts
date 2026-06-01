// BNOS Phase J-1 — Conductor (full event tape).
import { Component, computed, inject, OnInit } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { BrainHubService } from '../../../core/realtime/brain-hub.service';

@Component({
  standalone: true,
  imports: [SlicePipe],
  template: `
    <div class="space-y-6">
      <header class="flex items-start justify-between gap-4">
        <div>
          <div class="flex items-center gap-2 mb-2">
            <span class="text-[11px] uppercase tracking-wider px-2 py-0.5 rounded-full text-white font-semibold bg-gradient-to-r from-cyan-400 via-sky-500 to-indigo-500">Conductor</span>
            <span class="flex items-center gap-1.5 text-[11px] uppercase tracking-wider text-slate-400">
              <span class="relative flex h-2 w-2">
                @if (hub.connected()) {
                  <span class="absolute inline-flex h-full w-full rounded-full bg-emerald-400 opacity-60 animate-ping"></span>
                  <span class="relative inline-flex rounded-full h-2 w-2 bg-emerald-400"></span>
                } @else {
                  <span class="relative inline-flex rounded-full h-2 w-2 bg-slate-500"></span>
                }
              </span>
              {{ hub.connected() ? 'live' : 'paused' }}
            </span>
          </div>
          <h1 class="text-3xl font-semibold text-white">Live Event Tape</h1>
          <p class="text-slate-300 max-w-3xl mt-1">Every conductor decision streams here in real time — ADR-0012 chokepoint discipline made visible.</p>
        </div>
        <button type="button" (click)="injectDemo()"
          class="text-[11px] uppercase tracking-wider px-3 py-1.5 rounded-lg border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
          Inject demo event
        </button>
      </header>

      <section class="rounded-xl border border-white/5 bg-white/[0.03] divide-y divide-white/5 max-h-[70vh] overflow-y-auto">
        @for (e of events(); track e.atIso + e.kind) {
          <div class="px-4 py-3 flex items-start gap-3 hover:bg-white/[0.02]">
            <span class="font-mono text-[11px] text-slate-500 shrink-0 w-20">{{ e.atIso | slice:11:19 }}</span>
            <span class="text-[11px] uppercase tracking-wider px-1.5 py-0.5 rounded shrink-0 bg-cyan-500/10 border border-cyan-400/30 text-cyan-200">{{ e.kind }}</span>
            <div class="flex-1 min-w-0 text-xs text-slate-300">
              @if (e.stage)         { <span class="text-slate-200 mr-2">stage={{ e.stage }}</span> }
              @if (e.jobId)         { <span class="font-mono text-slate-400 mr-2">job={{ e.jobId | slice:0:8 }}</span> }
              @if (e.correlationId) { <span class="font-mono text-slate-500">cid={{ e.correlationId | slice:0:8 }}</span> }
            </div>
          </div>
        }
        @if (events().length === 0) {
          <div class="px-4 py-12 text-center text-sm text-slate-500 italic">
            {{ hub.connected() ? 'No events yet — the orchestrator is connected and idle.' : '/hubs/brain unreachable — telemetry paused. Dev tip: click "Inject demo event" to see the strip light up.' }}
          </div>
        }
      </section>
    </div>
  `,
})
export class ConductorComponent implements OnInit {
  protected readonly hub = inject(BrainHubService);
  protected readonly events = computed(() => this.hub.recent());

  ngOnInit(): void { void this.hub.connect(); }

  protected injectDemo(): void {
    const kinds = ['stage.start', 'stage.end', 'multiverse.frontier', 'render.short-circuit', 'cache.prewarm', 'audit.row'] as const;
    this.hub.inject({
      kind: kinds[Math.floor(Math.random() * kinds.length)],
      stage: 'cinematic.render',
      jobId: crypto.randomUUID(),
      correlationId: crypto.randomUUID(),
      atIso: new Date().toISOString(),
    });
  }
}
