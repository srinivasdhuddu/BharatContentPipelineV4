// RCOS-L5 (KAN-348) — /world living dashboard surface.
//
// Reason-trace namespace: cinema.rcos.ux.world
//
// Four CinemaOS-backed panels, fed by GET /api/world:
//   1. Compiler performance  (cinema.compiler.performance.v1)
//   2. Stage outcomes        (cinema.rcos.receipts.stage.v1)
//   3. CinemaOS subdomains   (cinema.rcos.receipts.subdomain.v1)
//   4. Asset provider faults (cinema.asset.provider.unavailable.v1)
//
// Read-only. Polls every 5s while mounted. Every row is a thin honest
// projection of the on-disk content-addressed receipt store — no mocks,
// no synthesis.

import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  inject,
  signal,
} from "@angular/core";
import { takeUntilDestroyed } from "@angular/core/rxjs-interop";
import { HttpClient } from "@angular/common/http";
import { RouterLink } from "@angular/router";
import { interval, startWith, switchMap } from "rxjs";

interface CompilerRow {
  readonly jobId: string;
  readonly sceneId: string;
  readonly styleProfileName: string;
  readonly beatCount: number;
  readonly shotCount: number;
  readonly totalDurationSeconds: number;
  readonly durationMs: number;
  readonly compiledAtUtcIso: string;
}
interface StageRow { readonly stage: string; readonly total: number; readonly success: number; readonly failure: number; }
interface SubdomainRow { readonly axis: string; readonly total: number; }
interface FaultRow { readonly category: string; readonly providerId: string; readonly total: number; }

interface WorldSnapshot {
  readonly ns: string;
  readonly snapshotAtUtcIso: string;
  readonly jobCount: number;
  readonly receiptCount: number;
  readonly compiler: { total: number; recent: readonly CompilerRow[] };
  readonly stages: { total: number; success: number; failure: number; byStage: readonly StageRow[] };
  readonly subdomains: { total: number; byAxis: readonly SubdomainRow[] };
  readonly assetFaults: { total: number; byProvider: readonly FaultRow[] };
}

@Component({
  selector: "rcos-world",
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main
      class="min-h-screen px-6 py-10 max-w-6xl mx-auto"
      data-rcos-surface="world"
      data-rcos-trace="cinema.rcos.ux.world"
    >
      <header class="flex flex-col gap-2 mb-6">
        <h1
          class="text-3xl md:text-5xl font-semibold tracking-tight"
          data-testid="rcos-world-hero"
        >
          /world &mdash; living dashboard.
        </h1>
        <p class="text-rcos-skin/70 max-w-2xl">
          Four panels, one truth source: every signed receipt persisted by
          the L1 ReceiptBus, aggregated across every job. Polls every 5s.
          Each row links out to <a class="underline text-rcos-pulse" [routerLink]="['/forge']">/forge</a>,
          <a class="underline text-rcos-pulse" [routerLink]="['/why']">/why</a>, or
          a <code>/replay/:id</code> view for the contributing job.
        </p>
        @if (snapshot(); as s) {
          <p class="text-xs text-rcos-skin/50 font-mono" data-testid="rcos-world-summary">
            {{ s.jobCount }} jobs &middot; {{ s.receiptCount }} receipts &middot;
            snapshot {{ s.snapshotAtUtcIso }}
          </p>
        }
        @if (errorMessage()) {
          <p class="text-sm text-red-400" data-testid="rcos-world-error">{{ errorMessage() }}</p>
        }
      </header>

      <div class="grid grid-cols-1 lg:grid-cols-2 gap-4">
        <!-- Panel 1: Compiler performance -->
        <section class="border border-rcos-skin/15 rounded p-4" data-testid="rcos-world-panel-compiler">
          <h2 class="text-sm uppercase tracking-wider text-rcos-skin/50 mb-2">
            compiler performance
            <span class="text-rcos-pulse">({{ snapshot()?.compiler?.total ?? 0 }})</span>
          </h2>
          @if (snapshot()?.compiler?.recent?.length) {
            <ul class="flex flex-col gap-2 text-sm font-mono">
              @for (r of snapshot()!.compiler.recent; track r.jobId + r.compiledAtUtcIso) {
                <li class="flex justify-between gap-3 flex-wrap">
                  <a class="text-rcos-pulse underline" [routerLink]="['/replay', r.jobId]">{{ r.jobId }}</a>
                  <span class="text-rcos-skin/60">
                    {{ r.beatCount }}b / {{ r.shotCount }}sh / {{ r.totalDurationSeconds }}s &middot;
                    {{ r.durationMs }}ms
                  </span>
                </li>
              }
            </ul>
          } @else {
            <p class="text-rcos-skin/50 text-sm">no compiler receipts yet.</p>
          }
        </section>

        <!-- Panel 2: Stage outcomes -->
        <section class="border border-rcos-skin/15 rounded p-4" data-testid="rcos-world-panel-stages">
          <h2 class="text-sm uppercase tracking-wider text-rcos-skin/50 mb-2">
            stage outcomes
            <span class="text-rcos-pulse">({{ snapshot()?.stages?.total ?? 0 }})</span>
            <span class="text-rcos-skin/40 text-xs">
              {{ snapshot()?.stages?.success ?? 0 }}&check; / {{ snapshot()?.stages?.failure ?? 0 }}&cross;
            </span>
          </h2>
          @if (snapshot()?.stages?.byStage?.length) {
            <ul class="flex flex-col gap-1 text-sm font-mono">
              @for (r of snapshot()!.stages.byStage; track r.stage) {
                <li class="flex justify-between gap-3 flex-wrap">
                  <span>{{ r.stage }}</span>
                  <span class="text-rcos-skin/60">
                    {{ r.total }} &middot;
                    <span class="text-rcos-pulse">{{ r.success }}&check;</span> /
                    <span [class.text-red-400]="r.failure > 0">{{ r.failure }}&cross;</span>
                  </span>
                </li>
              }
            </ul>
          } @else {
            <p class="text-rcos-skin/50 text-sm">no stage receipts yet.</p>
          }
        </section>

        <!-- Panel 3: CinemaOS subdomains -->
        <section class="border border-rcos-skin/15 rounded p-4" data-testid="rcos-world-panel-subdomains">
          <h2 class="text-sm uppercase tracking-wider text-rcos-skin/50 mb-2">
            cinemaos subdomains
            <span class="text-rcos-pulse">({{ snapshot()?.subdomains?.total ?? 0 }})</span>
          </h2>
          @if (snapshot()?.subdomains?.byAxis?.length) {
            <ul class="flex flex-col gap-1 text-sm font-mono">
              @for (r of snapshot()!.subdomains.byAxis; track r.axis) {
                <li class="flex justify-between gap-3 flex-wrap">
                  <span>{{ r.axis }}</span>
                  <span class="text-rcos-skin/60">{{ r.total }}</span>
                </li>
              }
            </ul>
          } @else {
            <p class="text-rcos-skin/50 text-sm">no subdomain probes recorded yet.</p>
          }
        </section>

        <!-- Panel 4: Asset provider faults -->
        <section class="border border-rcos-skin/15 rounded p-4" data-testid="rcos-world-panel-faults">
          <h2 class="text-sm uppercase tracking-wider text-rcos-skin/50 mb-2">
            asset provider faults
            <span [class.text-rcos-pulse]="(snapshot()?.assetFaults?.total ?? 0) === 0"
                  [class.text-red-400]="(snapshot()?.assetFaults?.total ?? 0) > 0">
              ({{ snapshot()?.assetFaults?.total ?? 0 }})
            </span>
          </h2>
          @if (snapshot()?.assetFaults?.byProvider?.length) {
            <ul class="flex flex-col gap-1 text-sm font-mono">
              @for (r of snapshot()!.assetFaults.byProvider; track r.category + ':' + r.providerId) {
                <li class="flex justify-between gap-3 flex-wrap">
                  <span>{{ r.category }} <span class="text-rcos-skin/40">/</span> {{ r.providerId }}</span>
                  <span class="text-red-400">{{ r.total }}</span>
                </li>
              }
            </ul>
          } @else {
            <p class="text-rcos-skin/50 text-sm">no honest-failure receipts yet — clean board.</p>
          }
        </section>
      </div>

      <p class="text-xs text-rcos-skin/40 mt-6">
        backed by <code>GET /api/world</code> (Ns
        <code>cinema.rcos.world.api</code>). raw aggregator code at
        <code>src/OrchestratorService/Controllers/WorldController.cs</code>.
      </p>
    </main>
  `,
})
export class WorldSurface {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly cdr = inject(ChangeDetectorRef);

  protected readonly snapshot = signal<WorldSnapshot | null>(null);
  protected readonly errorMessage = signal<string>("");

  constructor() {
    interval(5000)
      .pipe(
        startWith(0),
        switchMap(() => this.http.get<WorldSnapshot>("/api/world")),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (s) => { this.snapshot.set(s); this.errorMessage.set(""); this.cdr.markForCheck(); },
        error: (err) => { this.errorMessage.set(`load failed: ${err?.message ?? err}`); this.cdr.markForCheck(); },
      });
  }
}
