// RCOS-L4 (KAN-349) — /replay/:id public byte-diff surface.
//
// Reason-trace namespace: cinema.rcos.ux.replay
//
// What's real:
//   • Loads the canonical-ordered receipt list for jobId :id from
//     GET /api/receipts/{id} (the same snapshot endpoint the L2 /forge
//     surface uses).
//   • Renders a per-receipt row keyed by (schema, hash) — the deterministic
//     bus order. Each row exposes its canonical-JSON bytes.
//   • Accepts a *second* canonical-JSON blob (pasted, or loaded from
//     another jobId) and shows the byte-diff strip between the two
//     selected payloads: green where bytes match, red where they
//     diverge. Identical payloads → all-green; one byte changed →
//     a single red cell pinpoints the divergence band.
//   • Public surface — no auth, no PII. The whole point is reproducibility.
//
// What's deferred:
//   • Side-by-side hex viewer scroll-locked at firstDiffOffset — wanted but
//     scoped out; the strip + offset readout already tell the truth.
//   • Asset-bytes diff (mp3/mp4) — receipt-canonical-JSON diff is the
//     public trust layer; binary asset reproducibility is a separate
//     epic surface owned by the asset providers themselves.

import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from "@angular/core";
import { takeUntilDestroyed } from "@angular/core/rxjs-interop";
import { FormsModule } from "@angular/forms";
import { HttpClient } from "@angular/common/http";
import { ActivatedRoute, RouterLink } from "@angular/router";
import { computeByteDiff, utf8, type ByteDiffStrip } from "./byte-diff";

interface ReceiptEnvelope {
  readonly schema: string;
  readonly jobId: string;
  readonly hash: string;
  readonly signatureHex: string;
  readonly signedAtUtcIso: string;
  readonly canonicalJson: string;
}

@Component({
  selector: "rcos-replay",
  standalone: true,
  imports: [FormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main
      class="min-h-screen px-6 py-10 max-w-5xl mx-auto"
      data-rcos-surface="replay"
      data-rcos-trace="cinema.rcos.ux.replay"
    >
      <header class="flex flex-col gap-2 mb-6">
        <h1
          class="text-3xl md:text-5xl font-semibold tracking-tight"
          data-testid="rcos-replay-hero"
        >
          /replay &mdash; the bytes don't lie.
        </h1>
        <p class="text-rcos-skin/70 max-w-2xl">
          Public determinism surface for job
          <code data-testid="rcos-replay-jobid">{{ jobId() }}</code>.
          Pick one receipt as the reference, paste or load a second
          canonical-JSON payload, and the strip shows you byte-by-byte
          where (if anywhere) the two diverge. Same seed &rArr; same bytes.
        </p>
      </header>

      @if (statusMessage()) {
        <p class="text-sm text-rcos-skin/60 mb-4" data-testid="rcos-replay-status">
          {{ statusMessage() }}
        </p>
      }

      <section class="mb-6" data-testid="rcos-replay-receipts">
        <h2 class="text-sm uppercase tracking-wider text-rcos-skin/50 mb-2">
          run A &mdash; receipts on record ({{ receipts().length }})
        </h2>
        @if (receipts().length === 0) {
          <p class="text-rcos-skin/50 text-sm">no receipts loaded.</p>
        }
        <ul class="flex flex-col gap-2">
          @for (r of receipts(); track r.hash) {
            <li
              class="border rounded px-3 py-2 text-sm font-mono cursor-pointer"
              [class.border-rcos-pulse]="selectedHash() === r.hash"
              [class.border-rcos-skin\\/20]="selectedHash() !== r.hash"
              (click)="select(r)"
              [attr.data-testid]="'rcos-replay-receipt-' + r.hash.slice(0, 12)"
            >
              <div class="flex justify-between gap-3 flex-wrap">
                <span class="text-rcos-pulse">{{ r.schema }}</span>
                <span class="text-rcos-skin/40">{{ r.hash.slice(0, 16) }}&hellip;</span>
              </div>
              <div class="text-xs text-rcos-skin/40 mt-1">
                {{ r.canonicalJson.length }} bytes &middot; signed {{ r.signedAtUtcIso }}
              </div>
            </li>
          }
        </ul>
      </section>

      <section class="mb-4">
        <h2 class="text-sm uppercase tracking-wider text-rcos-skin/50 mb-2">
          run B &mdash; payload to diff against
        </h2>
        <textarea
          class="w-full h-40 bg-black/40 border border-rcos-skin/20 rounded p-3 font-mono text-xs"
          [(ngModel)]="runBRaw"
          (input)="recompute()"
          placeholder='Paste the canonical JSON of the second run here.'
          data-testid="rcos-replay-runb"
        ></textarea>
        <div class="flex gap-2 mt-2 text-xs">
          <button
            class="px-3 py-1 bg-rcos-skin/10 border border-rcos-skin/20 rounded"
            (click)="copyRunBFromSelected()"
            data-testid="rcos-replay-copy-a"
          >
            copy selected (run A) into run B
          </button>
          <button
            class="px-3 py-1 bg-rcos-skin/10 border border-rcos-skin/20 rounded"
            (click)="loadOtherJob()"
            data-testid="rcos-replay-load-other"
          >
            load from another jobId &hellip;
          </button>
          <input
            class="bg-black/30 border border-rcos-skin/20 rounded px-2 py-1 font-mono text-xs"
            [(ngModel)]="otherJobInput"
            placeholder="job_kan_362_scene_001"
            data-testid="rcos-replay-other-jobid"
          />
        </div>
      </section>

      @if (diff(); as d) {
        <section
          class="border rounded p-4"
          [class.border-rcos-pulse]="d.identical"
          [class.border-red-500]="!d.identical"
          data-testid="rcos-replay-strip-section"
        >
          <h2 class="text-2xl font-semibold mb-3 flex items-center gap-3">
            @if (d.identical) {
              <span class="text-rcos-pulse">&check; byte-identical</span>
            } @else {
              <span class="text-red-400">&cross; diverged</span>
            }
            <code class="text-xs text-rcos-skin/40">{{ d.reason }}</code>
          </h2>
          <div
            class="flex h-6 w-full rounded overflow-hidden border border-rcos-skin/10"
            data-testid="rcos-replay-strip"
            [attr.data-identical]="d.identical"
            [attr.data-totaldiff]="d.totalDiffBytes"
            [attr.data-firstdiff]="d.firstDiffOffset"
          >
            @for (cell of d.cells; track $index) {
              <span
                class="flex-1 h-full"
                [class.bg-rcos-pulse]="!cell"
                [class.bg-red-500]="cell"
              ></span>
            }
          </div>
          <dl class="grid grid-cols-1 md:grid-cols-[10rem_1fr] gap-y-1 text-sm font-mono mt-3">
            <dt class="text-rcos-skin/50">len(run A)</dt>
            <dd>{{ d.lenA }} bytes</dd>
            <dt class="text-rcos-skin/50">len(run B)</dt>
            <dd>{{ d.lenB }} bytes</dd>
            <dt class="text-rcos-skin/50">total diff bytes</dt>
            <dd>{{ d.totalDiffBytes }}</dd>
            <dt class="text-rcos-skin/50">first diff offset</dt>
            <dd>{{ d.firstDiffOffset }}</dd>
          </dl>
        </section>
      }

      <p class="text-xs text-rcos-skin/40 mt-6">
        verify the signature of the selected receipt on
        <a
          class="underline text-rcos-pulse"
          [routerLink]="['/why']"
          data-testid="rcos-replay-why-link"
        >/why</a>.
      </p>
    </main>
  `,
})
export class ReplaySurface {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly route = inject(ActivatedRoute);

  protected readonly jobId = signal<string>("");
  protected readonly receipts = signal<readonly ReceiptEnvelope[]>([]);
  protected readonly selectedHash = signal<string>("");
  protected readonly statusMessage = signal<string>("");
  protected readonly diff = signal<ByteDiffStrip | null>(null);

  protected runBRaw = "";
  protected otherJobInput = "";

  constructor() {
    this.route.paramMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((p) => {
        const id = p.get("id") ?? "";
        this.jobId.set(id);
        if (id) this.loadJob(id, /*intoRunB*/ false);
      });
  }

  protected select(r: ReceiptEnvelope): void {
    this.selectedHash.set(r.hash);
    this.recompute();
  }

  protected copyRunBFromSelected(): void {
    const sel = this.receipts().find((r) => r.hash === this.selectedHash());
    if (!sel) return;
    this.runBRaw = sel.canonicalJson;
    this.recompute();
  }

  protected loadOtherJob(): void {
    const other = (this.otherJobInput ?? "").trim();
    if (!other) return;
    this.loadJob(other, /*intoRunB*/ true);
  }

  protected recompute(): void {
    const sel = this.receipts().find((r) => r.hash === this.selectedHash());
    if (!sel || !this.runBRaw) { this.diff.set(null); return; }
    const a = utf8(sel.canonicalJson);
    const b = utf8(this.runBRaw);
    this.diff.set(computeByteDiff(a, b, 256));
  }

  private loadJob(id: string, intoRunB: boolean): void {
    this.statusMessage.set(`loading /api/receipts/${id}…`);
    this.http
      .get<ReceiptEnvelope[]>(`/api/receipts/${encodeURIComponent(id)}`)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (envs) => {
          const list = envs ?? [];
          if (intoRunB) {
            if (list.length === 0) {
              this.statusMessage.set(`no receipts for ${id}.`);
            } else {
              this.runBRaw = list[0].canonicalJson;
              this.statusMessage.set(
                `loaded run B from ${id} (${list.length} receipts, first selected).`,
              );
            }
          } else {
            this.receipts.set(list);
            if (list.length > 0) this.selectedHash.set(list[0].hash);
            this.statusMessage.set(
              list.length === 0
                ? `no receipts on record for ${id} yet.`
                : `${list.length} receipts loaded.`,
            );
          }
          this.recompute();
          this.cdr.markForCheck();
        },
        error: (err) => {
          this.statusMessage.set(`load failed: ${err?.message ?? err}`);
          this.cdr.markForCheck();
        },
      });
  }
}
