// RCOS-L3 (KAN-346) — /why surface with browser-side signature verifier.
//
// Reason-trace namespace: cinema.rcos.ux.why
//
// What's real:
//   • Loads a real signed CompilerPerformanceReceipt (via /api/receipts
//     snapshot or a pasted JSON blob).
//   • Re-canonicalises it locally in pure TypeScript using the same
//     System.Text.Json byte-equivalent serializer the C# signer used.
//   • Recomputes the Blake2b-256 digest in the browser.
//   • Verifies the textbook RSA signature with the charter triple
//     (E=17, N=3233) in pure BigInt.
//   • Shows the recomputed hash, the on-record hash, the recovered
//     message, the expected message, and a green / red verdict.
//
// What's deferred:
//   • Real PKI key handling — KAN-360 owns the charter-triple → real
//     key swap and the external validator handshake.
//   • Per-pass independent verification — current receipt schema only
//     signs the rolled-up receipt; per-pass signatures would land
//     here once the bus carries them.

import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  inject,
  signal,
} from "@angular/core";
import { takeUntilDestroyed } from "@angular/core/rxjs-interop";
import { FormsModule } from "@angular/forms";
import { HttpClient } from "@angular/common/http";
import {
  CHARTER_FIXTURE,
  verifyCompilerPerformanceReceipt,
  type CompilerPerformanceReceipt,
  type VerifyResult,
} from "./rsa-verify";

interface ReceiptEnvelope {
  readonly schema: string;
  readonly jobId: string;
  readonly hash: string;
  readonly signatureHex: string;
  readonly signedAtUtcIso: string;
  readonly canonicalJson: string;
}

@Component({
  selector: "rcos-why",
  standalone: true,
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main
      class="min-h-screen px-6 py-10 max-w-5xl mx-auto"
      data-rcos-surface="why"
      data-rcos-trace="cinema.rcos.ux.why"
    >
      <header class="flex flex-col gap-2 mb-8">
        <h1
          class="text-3xl md:text-5xl font-semibold tracking-tight"
          data-testid="rcos-why-hero"
        >
          /why &mdash; prove it yourself.
        </h1>
        <p class="text-rcos-skin/70 max-w-2xl">
          Paste a signed <code>cinema.compiler.performance.v1</code> receipt
          (or load one from <code>/api/receipts/&lt;jobId&gt;</code>). This
          surface re-canonicalises the payload in your browser, recomputes
          Blake2b-256, then verifies the textbook RSA signature against the
          charter triple <code>E=17, N=3233</code>. Nothing leaves your tab.
        </p>
      </header>

      <section class="flex gap-3 items-center mb-4">
        <label class="text-sm text-rcos-skin/70" for="rcos-why-jobid">jobId</label>
        <input
          id="rcos-why-jobid"
          class="flex-1 bg-black/30 border border-rcos-skin/20 rounded px-3 py-2 font-mono text-sm"
          [(ngModel)]="jobIdInput"
          (keyup.enter)="loadFromBus()"
          placeholder="job_kan_362_scene_001"
          data-testid="rcos-why-jobid-input"
        />
        <button
          class="px-4 py-2 bg-rcos-pulse text-black rounded font-medium text-sm"
          (click)="loadFromBus()"
          data-testid="rcos-why-load"
        >
          load from /api/receipts
        </button>
      </section>

      <details class="mb-6 text-sm text-rcos-skin/60">
        <summary class="cursor-pointer">paste a receipt JSON directly</summary>
        <textarea
          class="mt-2 w-full h-40 bg-black/40 border border-rcos-skin/20 rounded p-3 font-mono text-xs"
          [(ngModel)]="rawPaste"
          placeholder='{ "schema": "cinema.compiler.performance.v1", ... }'
          data-testid="rcos-why-paste"
        ></textarea>
        <button
          class="mt-2 px-3 py-1 bg-rcos-skin/10 border border-rcos-skin/20 rounded text-xs"
          (click)="verifyPaste()"
          data-testid="rcos-why-verify-paste"
        >
          verify pasted
        </button>
      </details>

      @if (statusMessage()) {
        <p class="text-sm text-rcos-skin/60 mb-4" data-testid="rcos-why-status">
          {{ statusMessage() }}
        </p>
      }

      @if (result(); as r) {
        <section
          class="border rounded p-5"
          [class.border-rcos-pulse]="r.verified"
          [class.border-red-500]="!r.verified"
          [class.bg-black]="true"
          data-testid="rcos-why-verdict"
        >
          <h2 class="text-2xl font-semibold flex items-center gap-3 mb-3">
            @if (r.verified) {
              <span class="text-rcos-pulse">&check; verified</span>
            } @else {
              <span class="text-red-400">&cross; not verified</span>
            }
            <code class="text-xs text-rcos-skin/40">{{ r.reason }}</code>
          </h2>
          <dl class="grid grid-cols-1 md:grid-cols-[10rem_1fr] gap-y-1 text-sm font-mono">
            <dt class="text-rcos-skin/50">receipt hash</dt>
            <dd class="break-all">{{ r.receiptHashHex }}</dd>
            <dt class="text-rcos-skin/50">recomputed</dt>
            <dd class="break-all">{{ r.recomputedHashHex }}</dd>
            <dt class="text-rcos-skin/50">expected msg</dt>
            <dd>{{ r.expectedMsg.toString() }}</dd>
            <dt class="text-rcos-skin/50">recovered msg</dt>
            <dd>{{ r.recoveredMsg.toString() }}</dd>
            <dt class="text-rcos-skin/50">e, n</dt>
            <dd>17, 3233 (charter fixture)</dd>
          </dl>
        </section>
      }
    </main>
  `,
})
export class WhySurface {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly cdr = inject(ChangeDetectorRef);

  protected jobIdInput = "job_kan_362_scene_001";
  protected rawPaste = "";
  protected readonly statusMessage = signal<string>("");
  protected readonly result = signal<VerifyResult | null>(null);

  protected loadFromBus(): void {
    const jobId = (this.jobIdInput ?? "").trim();
    if (!jobId) return;
    this.statusMessage.set(`loading /api/receipts/${jobId}…`);
    this.result.set(null);

    this.http
      .get<ReceiptEnvelope[]>(`/api/receipts/${encodeURIComponent(jobId)}`)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (envs) => {
          const perf = (envs ?? []).find(
            (e) => e.schema === "cinema.compiler.performance.v1",
          );
          if (!perf) {
            this.statusMessage.set(
              `no cinema.compiler.performance.v1 receipt for ${jobId}.`,
            );
            this.cdr.markForCheck();
            return;
          }
          try {
            const inner = JSON.parse(perf.canonicalJson) as CompilerPerformanceReceipt;
            this.verifyAndShow(inner);
            this.statusMessage.set(`verified locally — no key material left this tab.`);
          } catch (err) {
            this.statusMessage.set(`parse failed: ${(err as Error).message}`);
          }
          this.cdr.markForCheck();
        },
        error: (err) => {
          this.statusMessage.set(`load failed: ${err?.message ?? err}`);
          this.cdr.markForCheck();
        },
      });
  }

  protected verifyPaste(): void {
    const raw = (this.rawPaste ?? "").trim();
    if (!raw) return;
    try {
      const receipt = JSON.parse(raw) as CompilerPerformanceReceipt;
      this.verifyAndShow(receipt);
      this.statusMessage.set(`verified locally — no key material left this tab.`);
    } catch (err) {
      this.statusMessage.set(`parse failed: ${(err as Error).message}`);
      this.result.set(null);
    }
    this.cdr.markForCheck();
  }

  private verifyAndShow(receipt: CompilerPerformanceReceipt): void {
    const r = verifyCompilerPerformanceReceipt(
      receipt,
      CHARTER_FIXTURE.E,
      CHARTER_FIXTURE.N,
    );
    this.result.set(r);
  }
}
