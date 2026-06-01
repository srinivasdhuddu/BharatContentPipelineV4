// RCOS-L5.5 (KAN-366) — /reflect/:jobId pre-render reflection surface.
//
// Reason-trace namespace: cinema.rcos.ux.reflect
//
// Loads every signed cinema.rcos.reflection.v1 receipt persisted for the
// given jobId via GET /api/reflection/{jobId}. Renders the latest report
// as a verdict header + per-axis bar chart so the human can see WHY the
// pre-render gate passed/warned/failed.
//
// Read-only. Reflection production is triggered by the orchestrator (or
// POST /api/reflection/run); this surface is the audit lens.

import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
} from "@angular/core";
import { ActivatedRoute, RouterLink } from "@angular/router";
import { HttpClient } from "@angular/common/http";
import { takeUntilDestroyed } from "@angular/core/rxjs-interop";

interface AxisFinding {
  readonly axis: string;
  readonly score: number;
  readonly maxScore: number;
  readonly severity: string;
  readonly reason: string;
}

interface ReflectionReceipt {
  readonly schema: string;
  readonly jobId: string;
  readonly planId: string;
  readonly sceneId: string;
  readonly seed: number;
  readonly totalScore: number;
  readonly threshold: number;
  readonly verdict: string;
  readonly renderAllowed: boolean;
  readonly reflectedAtUtcIso: string;
  readonly durationMs: number;
  readonly findings: readonly AxisFinding[];
  readonly contentHashBlake2b: string;
  readonly signatureHex: string;
}

interface ListResponse {
  readonly ns: string;
  readonly jobId: string;
  readonly count: number;
  readonly receipts: readonly ReflectionReceipt[];
}

@Component({
  selector: "rcos-reflect",
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="min-h-screen px-6 py-10 max-w-4xl mx-auto"
          data-rcos-surface="reflect"
          data-rcos-trace="cinema.rcos.ux.reflect">
      <header class="mb-8">
        <h1 class="text-4xl font-semibold tracking-tight">
          /reflect <span class="text-base text-rcos-skin/60">— pre-render quality reflection</span>
        </h1>
        <p class="mt-2 text-rcos-skin/70 max-w-2xl">
          Reflective Cinema Intelligence (RCI) scores a sealed multi-pass
          compile result along four axes <em>before</em> render. The render
          gate consults the latest receipt's <code>renderAllowed</code> flag.
        </p>
        <p class="mt-2 text-sm text-rcos-skin/50 font-mono">
          jobId: <span data-testid="rcos-reflect-jobid">{{ jobId() }}</span>
        </p>
        <nav class="mt-3 text-sm text-rcos-skin/60">
          <a routerLink="/world" class="underline">/world</a>
          &middot;
          <a [routerLink]="['/replay', jobId()]" class="underline">/replay/{{ jobId() }}</a>
          &middot;
          <a routerLink="/why" class="underline">/why</a>
        </nav>
      </header>

      @if (loading()) {
        <p class="text-rcos-skin/60" data-testid="rcos-reflect-loading">loading reflection receipts&hellip;</p>
      } @else if (error()) {
        <p class="text-red-400" data-testid="rcos-reflect-error">load failed: {{ error() }}</p>
      } @else if (latest(); as r) {
        <section class="border border-rcos-skin/15 rounded-lg p-6 bg-black"
                 data-testid="rcos-reflect-verdict">
          <div class="flex items-baseline justify-between gap-4 flex-wrap">
            <div>
              <p class="text-xs uppercase tracking-wider text-rcos-skin/50">verdict</p>
              <p class="text-3xl font-semibold" [class]="verdictClass(r.verdict)">
                {{ r.verdict }}
                <span class="text-base ml-2 text-rcos-skin/60">
                  {{ r.renderAllowed ? "render allowed" : "render BLOCKED" }}
                </span>
              </p>
            </div>
            <div class="text-right">
              <p class="text-xs uppercase tracking-wider text-rcos-skin/50">score</p>
              <p class="text-3xl font-mono"
                 [class]="r.renderAllowed ? 'text-rcos-pulse' : 'text-red-400'"
                 data-testid="rcos-reflect-score">
                {{ r.totalScore }}<span class="text-rcos-skin/40">/100</span>
              </p>
              <p class="text-xs text-rcos-skin/50 font-mono">threshold {{ r.threshold }}</p>
            </div>
          </div>
          <p class="mt-3 text-xs text-rcos-skin/40 font-mono break-all">
            scene: {{ r.sceneId }} · plan: {{ r.planId }} · seed: {{ r.seed }}<br>
            reflected: {{ r.reflectedAtUtcIso }} · hash: {{ r.contentHashBlake2b }}
          </p>
        </section>

        <section class="mt-6 grid gap-3" data-testid="rcos-reflect-axes">
          @for (f of r.findings; track f.axis) {
            <article class="border border-rcos-skin/15 rounded p-4 bg-black/60"
                     [attr.data-testid]="'rcos-reflect-axis-' + f.axis">
              <div class="flex items-baseline justify-between">
                <h2 class="text-sm uppercase tracking-wider"
                    [class]="severityClass(f.severity)">{{ f.axis }}</h2>
                <p class="font-mono text-sm">
                  <span [class]="severityClass(f.severity)">{{ f.score }}</span>
                  <span class="text-rcos-skin/40">/{{ f.maxScore }}</span>
                </p>
              </div>
              <div class="mt-2 h-2 bg-rcos-skin/10 rounded overflow-hidden">
                <div class="h-full"
                     [class]="severityBarClass(f.severity)"
                     [style.width.%]="(f.score / f.maxScore) * 100"></div>
              </div>
              <p class="mt-2 text-xs text-rcos-skin/60 font-mono break-words">{{ f.reason }}</p>
            </article>
          }
        </section>

        <p class="mt-4 text-xs text-rcos-skin/40">
          {{ count() }} signed reflection receipt(s) on file for this job.
        </p>
      } @else {
        <p class="text-rcos-skin/60" data-testid="rcos-reflect-empty">
          No reflection receipts yet for <span class="font-mono">{{ jobId() }}</span>.
          Run a pre-render reflection via
          <code>POST /api/reflection/run</code> to populate this surface.
        </p>
      }
    </main>
  `,
})
export class ReflectSurface {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);

  readonly jobId = signal<string>("");
  readonly receipts = signal<readonly ReflectionReceipt[]>([]);
  readonly count = computed(() => this.receipts().length);
  readonly latest = computed<ReflectionReceipt | null>(() => {
    const all = this.receipts();
    if (all.length === 0) return null;
    return [...all].sort((a, b) =>
      a.reflectedAtUtcIso < b.reflectedAtUtcIso ? 1 : -1)[0];
  });
  readonly loading = signal<boolean>(true);
  readonly error = signal<string | null>(null);

  constructor() {
    this.route.paramMap
      .pipe(takeUntilDestroyed())
      .subscribe((p) => {
        const id = p.get("jobId") ?? "";
        this.jobId.set(id);
        if (id.length > 0) this.fetch(id);
      });
  }

  private fetch(jobId: string): void {
    this.loading.set(true);
    this.error.set(null);
    this.http.get<ListResponse>(`/api/reflection/${encodeURIComponent(jobId)}`)
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (resp) => {
          this.receipts.set(resp.receipts ?? []);
          this.loading.set(false);
        },
        error: (e) => {
          this.error.set(String(e?.message ?? e ?? "unknown"));
          this.loading.set(false);
        },
      });
  }

  verdictClass(v: string): string {
    if (v === "pass") return "text-rcos-pulse";
    if (v === "warn") return "text-amber-300";
    return "text-red-400";
  }
  severityClass(s: string): string {
    if (s === "ok") return "text-rcos-pulse";
    if (s === "warn") return "text-amber-300";
    return "text-red-400";
  }
  severityBarClass(s: string): string {
    if (s === "ok") return "bg-rcos-pulse";
    if (s === "warn") return "bg-amber-300";
    return "bg-red-400";
  }
}
