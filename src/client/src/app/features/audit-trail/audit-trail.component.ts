import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  PublishService, PublishAuditTrail, ExternalUserResponse, ProvenanceVerification
} from '../../core/services/publish.service';

/**
 * INNOVATION-LOCK Phase 6 — Audit Trail UI.
 *
 * Visible proof of DoD #10 (signed manifest verifies on independent
 * verifier + audit trail surfaces recipe, signatures, primitive calls).
 * Renders a 6-step External-User Flow + verifier panel.
 */
@Component({
  selector: 'app-audit-trail',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
  <div class="max-w-5xl mx-auto px-4 py-6 space-y-6" data-test="audit-trail-root">
    <header class="flex items-center justify-between">
      <div>
        <div class="inline-flex items-center gap-2 px-2.5 py-0.5 rounded-full bg-white/5 border border-white/10 mb-1.5">
          <span class="w-1.5 h-1.5 rounded-full bg-emerald-400 animate-pulse"></span>
          <span class="text-[10px] font-medium uppercase tracking-widest text-slate-300">Phase 6 · Audit Trail</span>
        </div>
        <h1 class="text-2xl sm:text-3xl font-bold bg-gradient-to-r from-white via-emerald-100 to-cyan-200 bg-clip-text text-transparent">
          Provenance · Publish · External-User Flow
        </h1>
        <p class="text-slate-400 text-sm mt-1">
          C2PA-flavoured signed manifest · independent verifier · 6-step external-user state machine.
        </p>
      </div>
      <a routerLink="/" class="text-slate-400 hover:text-white text-sm">← Home</a>
    </header>

    <section class="p-4 rounded-xl border border-white/10 bg-slate-900/40 space-y-3">
      <div class="grid grid-cols-1 sm:grid-cols-3 gap-2">
        <label class="flex flex-col gap-1">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Job ID</span>
          <input class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                 [(ngModel)]="form.jobId" data-test="form-job" />
        </label>
        <label class="flex flex-col gap-1 sm:col-span-2">
          <span class="text-[10px] uppercase tracking-wider text-slate-400">Title</span>
          <input class="bg-slate-950/60 border border-white/10 rounded px-2 py-1.5 text-sm text-white"
                 [(ngModel)]="form.title" data-test="form-title" />
        </label>
      </div>
      <div class="flex gap-2">
        <button (click)="runFlow()" data-test="btn-flow"
          class="bg-emerald-500/15 border border-emerald-400/30 text-emerald-200 hover:bg-emerald-500/25 rounded px-3 py-1.5 text-sm font-medium">
          Run external-user flow
        </button>
        <button (click)="independentVerify()" [disabled]="!flow()?.audit" data-test="btn-verify"
          class="bg-cyan-500/15 border border-cyan-400/30 text-cyan-200 hover:bg-cyan-500/25 disabled:opacity-50 rounded px-3 py-1.5 text-sm">
          Independent verify
        </button>
        <button (click)="tamperVerify()" [disabled]="!flow()?.audit" data-test="btn-tamper"
          class="bg-rose-500/15 border border-rose-400/30 text-rose-200 hover:bg-rose-500/25 disabled:opacity-50 rounded px-3 py-1.5 text-sm">
          Tamper test
        </button>
      </div>
    </section>

    @if (flow(); as f) {
      <section class="space-y-3" data-test="flow-result">
        <div class="p-4 rounded-xl border border-white/10 bg-slate-900/40 text-sm">
          <div class="flex items-center justify-between">
            <span class="font-mono text-slate-200">user={{ f.userId }}</span>
            @if (f.success) {
              <span class="px-2 py-0.5 rounded-full bg-emerald-500/15 border border-emerald-400/30 text-emerald-200 text-[10px] font-semibold uppercase"
                    data-test="flow-success">SHIPPED ✓</span>
            } @else {
              <span class="px-2 py-0.5 rounded-full bg-rose-500/15 border border-rose-400/30 text-rose-200 text-[10px] font-semibold uppercase"
                    data-test="flow-success">FAILED</span>
            }
          </div>
          <div class="font-mono text-[11px] text-slate-400">{{ f.reason }}</div>
        </div>

        <div class="grid grid-cols-2 sm:grid-cols-6 gap-2" data-test="flow-steps">
          @for (s of f.steps; track s.step) {
            <div class="p-2 rounded-lg border text-center font-mono text-[10px]"
                 [class]="s.ok ? 'border-emerald-400/30 bg-emerald-500/10 text-emerald-200' : 'border-rose-400/30 bg-rose-500/10 text-rose-200'">
              <div class="font-semibold uppercase tracking-wider">{{ s.step }}</div>
              <div class="text-[9px] opacity-75">{{ s.ok ? 'OK' : 'FAIL' }}</div>
            </div>
          }
        </div>

        @if (f.audit; as a) {
          <div class="p-4 rounded-xl border border-white/10 bg-slate-900/40 text-xs space-y-1" data-test="audit-card">
            <div class="text-slate-400 uppercase tracking-wider text-[10px]">Provenance</div>
            <div class="font-mono text-emerald-300">contentHash: {{ a.provenance.contentHashBlake2b }}</div>
            <div class="font-mono text-cyan-300">signature: {{ a.provenance.signatureHex.slice(0, 32) }}…</div>
            <div class="font-mono text-slate-400">recipe: {{ a.provenance.recipeHashBlake2b.slice(0, 16) }}…
              video: {{ a.provenance.videoContentHash.slice(0, 16) }}…</div>
            <div class="font-mono text-slate-400">primitives: {{ primitivesString(a.provenance.primitiveCallCounts) }}</div>

            <div class="text-slate-400 uppercase tracking-wider text-[10px] mt-2">Receipt</div>
            <div class="font-mono text-amber-300">externalVideoId: {{ a.receipt.externalVideoId }}</div>
            <div class="font-mono text-slate-400">channel={{ a.receipt.channelId }} · publishedAt={{ a.receipt.publishedAtUtc }}</div>
            <div class="font-mono text-slate-400">chosenThumbnail: {{ a.receipt.chosenThumbnailId }}</div>
          </div>
        }
      </section>
    }

    @if (verification(); as v) {
      <section class="p-4 rounded-xl border border-white/10 bg-slate-900/40 text-sm space-y-1" data-test="verify-card">
        <div class="text-slate-400 uppercase tracking-wider text-[10px]">Independent verifier</div>
        <div class="font-mono text-[11px]"
             [class]="v.signatureValid && v.hashMatches ? 'text-emerald-300' : 'text-rose-300'">
          hashMatches={{ v.hashMatches }} · signatureValid={{ v.signatureValid }}
        </div>
        <div class="font-mono text-[10px] text-slate-500">{{ v.reason }}</div>
      </section>
    }
  </div>
  `,
})
export class AuditTrailComponent {
  private readonly api = inject(PublishService);
  readonly flow = signal<ExternalUserResponse | null>(null);
  readonly verification = signal<ProvenanceVerification | null>(null);

  form = { jobId: 'audit-trail-1', title: 'Innovation-Lock demo' };

  private buildBody(): import('../../core/services/publish.service').PublishBody {
    return {
      jobId: this.form.jobId,
      producer: 'bharat-content-pipeline',
      recipeHash: 'rrrr'.padEnd(64, 'r'),
      videoContentHash: 'vvvv'.padEnd(64, 'v'),
      title: this.form.title,
      description: 'external user shipping',
      tags: ['demo'],
      language: 'en',
      primitiveCallCounts: { seed: 1, sign: 1, render: 4 },
      thumbnails: [
        { id: 'a', width: 1280, height: 720, laplacianVariance: 100, saliencyMean: 0.4 },
        { id: 'b', width: 1280, height: 720, laplacianVariance: 200, saliencyMean: 0.7 },
      ],
    };
  }

  runFlow(): void {
    this.api.external(this.buildBody()).subscribe(r => {
      this.flow.set(r);
      this.verification.set(null);
    });
  }

  independentVerify(): void {
    const a = this.flow()?.audit; if (!a) return;
    this.api.verify(a.provenance).subscribe(v => this.verification.set(v));
  }

  tamperVerify(): void {
    const a = this.flow()?.audit; if (!a) return;
    const tampered = { ...a.provenance, videoContentHash: '0'.repeat(64) };
    this.api.verify(tampered).subscribe(v => this.verification.set(v));
  }

  protected primitivesString(p: Record<string, number>): string {
    return Object.entries(p).map(([k, v]) => `${k}=${v}`).join(', ');
  }
}
