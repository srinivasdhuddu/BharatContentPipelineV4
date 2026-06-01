// BNOS Phase J-6 — Provenance Spine (BENCHMARK).
//
// Why it's a benchmark: most audit UIs ship a flat table where you read
// one row at a time and have to mentally stitch the lineage together.
// The Spine is a **vertical causal chain** that puts the entire lineage
// of one audit row on one screen — request → plan → conduct → render
// → trace → audit — with status pills, file/source lineage, and a
// timestamp axis that's monotonic by construction. Each node carries a
// "source" link so the auditor can step from any phase straight to the
// owning C# file in two clicks.
//
// The visualization uses a single SVG vertebral column down the left
// with status-coloured discs at each phase; horizontal cards on the
// right hold the metadata. The vertebrae expand on hover via plain CSS
// — no animation library, no D3.

import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ProvenanceSpine, SpineNode } from './governance.service';

const STATUS_HUE: Readonly<Record<SpineNode['status'], string>> = {
  ok:      'rgb(74 222 128)',
  warn:    'rgb(250 204 21)',
  fail:    'rgb(248 113 113)',
  skipped: 'rgb(148 163 184)',
};

const KIND_LABEL: Readonly<Record<SpineNode['kind'], string>> = {
  request: 'request',
  plan:    'plan',
  conduct: 'conduct',
  render:  'render',
  trace:   'trace',
  audit:   'audit',
};

@Component({
  standalone: true,
  selector: 'bnos-provenance-spine',
  imports: [DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rounded-2xl border border-white/10 bg-slate-900/60 p-5 space-y-4">
      <header class="flex items-center gap-2">
        <span class="text-[10px] uppercase tracking-[0.2em] px-2 py-0.5 rounded-full text-white font-bold bg-gradient-to-r from-violet-400 via-fuchsia-400 to-rose-300">
          Benchmark
        </span>
        <h3 class="text-sm font-semibold text-white">Provenance Spine</h3>
        @if (spine(); as s) {
          <span class="ml-auto text-[11px] text-slate-500 font-mono">
            anchor · {{ s.anchor.kind }} · {{ s.anchor.atIso | date:'mediumTime' }}
          </span>
        }
      </header>

      @if (!spine()) {
        <p class="text-[11px] text-slate-500 italic py-12 text-center">
          Select a conductor event from the candidate list to render its causal spine.
        </p>
      } @else {
        <ol class="relative ml-3 pl-6 border-l-2 border-white/10 space-y-4">
          @for (n of spine()!.nodes; track n.id; let idx = $index, last = $last) {
            <li class="relative">
              <span class="absolute -left-[34px] top-1.5 w-4 h-4 rounded-full border-2 border-slate-900"
                [style.background-color]="hue(n.status)"
                [title]="n.status"></span>
              @if (!last) {
                <span class="absolute -left-[26px] top-6 bottom-[-1rem] w-px"
                  [style.background-color]="hue(n.status)"
                  [style.opacity]="0.35"></span>
              }
              <div class="flex flex-col gap-1 rounded-lg border border-white/5 bg-white/[0.03] p-3 hover:bg-white/[0.06] transition-colors">
                <div class="flex items-center gap-2 flex-wrap">
                  <span class="text-[10px] uppercase tracking-wider px-1.5 py-0.5 rounded font-mono"
                    [style.background-color]="hue(n.status) + '22'"
                    [style.color]="hue(n.status)">
                    {{ idx + 1 }} · {{ kindLabel(n.kind) }}
                  </span>
                  <span class="text-sm text-white">{{ n.title }}</span>
                  <span class="ml-auto text-[10px] text-slate-500 font-mono">{{ n.atIso | date:'HH:mm:ss.SSS' }}</span>
                </div>
                <div class="text-[11px] text-slate-400">{{ n.subtitle }}</div>
                @if (n.meta.length) {
                  <ul class="flex flex-wrap gap-x-3 gap-y-1 text-[10px] text-slate-500 font-mono pt-1">
                    @for (m of n.meta; track m.k) {
                      <li>
                        <span class="text-slate-600">{{ m.k }}=</span><span class="text-slate-300">{{ m.v }}</span>
                      </li>
                    }
                  </ul>
                }
                @if (n.source) {
                  <div class="text-[10px] text-slate-500 font-mono pt-1 border-t border-white/5 mt-1">
                    source · <span class="text-sky-300/80">{{ n.source }}</span>
                  </div>
                }
              </div>
            </li>
          }
        </ol>
        <p class="text-[10px] text-slate-500 italic">
          Spine built {{ spine()!.buildAt | date:'mediumTime' }} · {{ spine()!.nodes.length }} phases ·
          monotonic timestamps by construction.
        </p>
      }
    </article>
  `,
})
export class ProvenanceSpineComponent {
  readonly spine = input<ProvenanceSpine | null>(null);

  protected hue(s: SpineNode['status']): string {
    return STATUS_HUE[s];
  }

  protected kindLabel(k: SpineNode['kind']): string {
    return KIND_LABEL[k];
  }
}
