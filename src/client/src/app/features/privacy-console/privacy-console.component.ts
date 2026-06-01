import { Component, inject, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  PrivacyLedgerService, PrivacyScopeSnapshot, PrivateInsightResult
} from '../../core/services/privacy-ledger.service';

/**
 * INNOVATION-LOCK Phase 3 — Privacy Console.
 *
 * Renders a live (eps, delta) ledger meter for every analytics scope and
 * lets the user issue a Gaussian-mechanism release. Frozen scopes show a
 * lock badge; the meter bar fills proportional to EpsilonSpent /
 * EpsilonMax. Reason traces are visible per release. This is the visible
 * proof of DoD #5 ("(eps, delta) bound + budget meter live + budget-
 * exhausted state freezes queries").
 */
@Component({
  selector: 'app-privacy-console',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
  <div class="max-w-5xl mx-auto px-4 py-6 space-y-6" data-test="privacy-console-root">
    <header class="flex items-center justify-between">
      <div>
        <div class="inline-flex items-center gap-2 px-2.5 py-0.5 rounded-full bg-white/5 border border-white/10 mb-1.5">
          <span class="w-1.5 h-1.5 rounded-full bg-fuchsia-400 animate-pulse"></span>
          <span class="text-[10px] font-medium uppercase tracking-widest text-slate-300">Phase 3 · Privacy Ledger</span>
        </div>
        <h1 class="text-2xl sm:text-3xl font-bold bg-gradient-to-r from-white via-fuchsia-100 to-rose-200 bg-clip-text text-transparent">
          (ε, δ)-Differential Privacy Console
        </h1>
        <p class="text-slate-400 text-sm mt-1">
          Every insight pays a budget. Frozen scopes refuse new queries.
        </p>
      </div>
      <a routerLink="/" class="text-slate-400 hover:text-white text-sm">← Home</a>
    </header>

    <section class="space-y-3" data-test="scope-list">
      @for (s of scopes(); track s.scopeId) {
        <div class="p-4 rounded-xl border border-white/10 bg-slate-900/40"
             [attr.data-test]="'scope-' + s.scopeId">
          <div class="flex items-center justify-between mb-2">
            <div class="flex items-center gap-2">
              <span class="font-mono text-sm text-slate-100">{{ s.scopeId }}</span>
              @if (s.frozen) {
                <span class="px-2 py-0.5 rounded-full bg-rose-500/15 border border-rose-400/30 text-rose-200 text-[10px] font-semibold uppercase"
                      [attr.data-test]="'frozen-badge-' + s.scopeId">🔒 Frozen</span>
              } @else {
                <span class="px-2 py-0.5 rounded-full bg-emerald-500/15 border border-emerald-400/30 text-emerald-200 text-[10px] font-semibold uppercase">OPEN</span>
              }
              <span class="px-2 py-0.5 rounded-full bg-white/5 border border-white/10 text-slate-400 text-[10px] font-mono">
                regime: {{ s.regime }}
              </span>
            </div>
            <div class="text-xs text-slate-400">
              k = {{ s.chargeCount }}
            </div>
          </div>

          <!-- ε meter -->
          <div class="space-y-1">
            <div class="flex justify-between text-[11px] font-mono text-slate-400">
              <span>ε spent {{ s.epsilonSpent.toFixed(4) }} / {{ s.epsilonMax }}</span>
              <span>{{ ((s.epsilonSpent / s.epsilonMax) * 100).toFixed(1) }}%</span>
            </div>
            <div class="h-2 rounded-full bg-slate-800/60 overflow-hidden"
                 [attr.data-test]="'eps-meter-' + s.scopeId">
              <div class="h-full transition-all"
                   [style.width.%]="Math.min(100, (s.epsilonSpent / s.epsilonMax) * 100)"
                   [class]="s.frozen ? 'bg-gradient-to-r from-rose-500 to-rose-400' : 'bg-gradient-to-r from-fuchsia-500 to-amber-400'"></div>
            </div>
            <div class="flex justify-between text-[11px] font-mono text-slate-500">
              <span>δ spent {{ s.deltaSpent.toExponential(2) }} / {{ s.deltaMax.toExponential(2) }}</span>
            </div>
          </div>
        </div>
      }
    </section>

    <!-- Release form -->
    <section class="p-4 rounded-xl border border-white/10 bg-slate-900/40 space-y-3" data-test="release-form">
      <h2 class="text-sm font-semibold text-slate-200">Release a private insight</h2>
      <div class="grid grid-cols-1 sm:grid-cols-5 gap-2">
        <label class="flex flex-col gap-1 sm:col-span-2">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Scope</span>
          <select class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                  [(ngModel)]="form.scopeId" data-test="form-scope">
            @for (s of scopes(); track s.scopeId) {
              <option [value]="s.scopeId">{{ s.scopeId }}</option>
            }
          </select>
        </label>
        <label class="flex flex-col gap-1">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Label</span>
          <input class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                 [(ngModel)]="form.label" data-test="form-label" />
        </label>
        <label class="flex flex-col gap-1">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">true value</span>
          <input type="number" class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                 [(ngModel)]="form.trueValue" data-test="form-true" />
        </label>
        <label class="flex flex-col gap-1">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">ε per call</span>
          <input type="number" step="0.1" class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                 [(ngModel)]="form.epsilon" data-test="form-epsilon" />
        </label>
      </div>
      <div class="flex gap-2">
        <button (click)="release()" data-test="btn-release"
                class="bg-fuchsia-500/15 border border-fuchsia-400/30 text-fuchsia-200 hover:bg-fuchsia-500/25 rounded px-3 py-1.5 text-sm font-medium">
          Release
        </button>
        <button (click)="reset()" data-test="btn-reset"
                class="bg-white/5 border border-white/10 text-slate-300 hover:bg-white/10 rounded px-3 py-1.5 text-sm">
          Reset ledger
        </button>
      </div>
    </section>

    @if (lastResult(); as r) {
      <section class="p-4 rounded-xl border border-white/10 bg-slate-900/40 text-sm space-y-1" data-test="last-result">
        <div class="text-slate-400 text-xs uppercase tracking-wider">Last release</div>
        <div class="font-mono text-xs">
          @if (r.released) {
            <span class="text-emerald-300" data-test="result-status">RELEASED</span>
            <span class="text-slate-300 ml-2">noisy = {{ r.noisyValue.toFixed(2) }}</span>
            <span class="text-slate-500 ml-2">σ = {{ r.sigma.toFixed(4) }}</span>
          } @else {
            <span class="text-rose-300" data-test="result-status">DENIED · FROZEN</span>
            <span class="text-slate-500 ml-2">value withheld</span>
          }
        </div>
        <div class="font-mono text-[11px] text-cyan-300">{{ r.reason }}</div>
      </section>
    }
  </div>
  `,
})
export class PrivacyConsoleComponent {
  private readonly api = inject(PrivacyLedgerService);
  protected readonly Math = Math;

  readonly scopes = signal<PrivacyScopeSnapshot[]>([]);
  readonly lastResult = signal<PrivateInsightResult | null>(null);

  form = {
    scopeId: 'analytics:trending',
    label: 'trending-topic-1',
    trueValue: 1234,
    epsilon: 0.5,
  };

  constructor() {
    this.refresh();
  }

  refresh(): void {
    this.api.scopes().subscribe(s => this.scopes.set(s.scopes));
  }

  release(): void {
    this.api.release({
      scopeId: this.form.scopeId,
      label: this.form.label,
      trueValue: Number(this.form.trueValue),
      epsilon: Number(this.form.epsilon),
      delta: 1e-6,
      l2Sensitivity: 1.0,
    }).subscribe({
      next: r => { this.lastResult.set(r); this.refresh(); },
      error: () => this.refresh(),
    });
  }

  reset(): void {
    this.api.reset().subscribe(() => { this.lastResult.set(null); this.refresh(); });
  }
}
