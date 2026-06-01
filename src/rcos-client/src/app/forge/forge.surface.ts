// RCOS-L2 (KAN-350) — /forge surface.
//
// Reason-trace namespace: cinema.rcos.ux.forge
//
// What's real:
//   • Job-id input (deterministic — the surface is replay-safe by jobId).
//   • Snapshot fetch from GET /api/receipts/{jobId}: canonical-ordered list
//     of every signed receipt persisted by the L1 ReceiptBus on disk.
//   • Live tail from GET /hubs/receipts/{jobId} via the browser-native
//     EventSource (SSE). The hub replays history on connect, then streams.
//   • Receipt cards show schema, content hash (Blake2b-256), and signature
//     prefix. /why deep link reserved for KAN-346.
//
// What's deferred:
//   • Prompt-bar job submission UI — cinematic job kickoff lands in KAN-352
//     (pull-to-regenerate). Forge today is a "watch a real job" surface,
//     grounded on byte-equal receipt bytes.
//   • Browser-side signature verification — KAN-346 owns that surface.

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

interface ReceiptEnvelope {
  readonly schema: string;
  readonly jobId: string;
  readonly hash: string;
  readonly signatureHex: string;
  readonly signedAtUtcIso: string;
  readonly canonicalJson: string;
}

@Component({
  selector: "rcos-forge",
  standalone: true,
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main
      class="min-h-screen px-6 py-10 max-w-5xl mx-auto"
      data-rcos-surface="forge"
      data-rcos-trace="cinema.rcos.ux.forge"
    >
      <header class="flex flex-col gap-2 mb-8">
        <h1
          class="text-3xl md:text-5xl font-semibold tracking-tight"
          data-testid="rcos-hero"
        >
          Real Cinema OS &mdash; the Forge.
        </h1>
        <p class="text-rcos-skin/70 max-w-2xl">
          Every receipt below is signed (Blake2b + RSA), persisted to
          disk by the Receipt Bus, and streamed live from
          <code>/hubs/receipts/&lt;jobId&gt;</code>. No mocks.
        </p>
      </header>

      <section class="flex gap-3 items-center mb-6">
        <label class="text-sm text-rcos-skin/70" for="rcos-forge-jobid">jobId</label>
        <input
          id="rcos-forge-jobid"
          class="flex-1 bg-black/30 border border-rcos-skin/20 rounded px-3 py-2 font-mono text-sm"
          [(ngModel)]="jobIdInput"
          (keyup.enter)="connect()"
          placeholder="job_kan_362_scene_001"
          data-testid="rcos-forge-jobid-input"
        />
        <button
          class="px-4 py-2 bg-rcos-pulse text-black rounded font-medium text-sm"
          (click)="connect()"
          data-testid="rcos-forge-connect"
        >
          watch
        </button>
      </section>

      @if (status() === 'idle') {
        <p class="text-rcos-skin/50 text-sm">
          enter a jobId and press watch to subscribe.
        </p>
      }
      @if (status() === 'connecting') {
        <p class="text-rcos-skin/70 text-sm" data-testid="rcos-forge-status">
          connecting to /hubs/receipts/{{ activeJobId() }}&hellip;
        </p>
      }
      @if (status() === 'connected') {
        <p class="text-rcos-skin/70 text-sm" data-testid="rcos-forge-status">
          live &mdash; {{ receipts().length }} receipt(s) for
          <code>{{ activeJobId() }}</code>
          <span class="ml-2 inline-block h-2 w-2 rounded-full bg-rcos-pulse align-middle"></span>
        </p>
      }
      @if (status() === 'error') {
        <p class="text-red-400 text-sm" data-testid="rcos-forge-status">
          stream error: {{ errorMessage() }}
        </p>
      }

      <ol class="mt-6 grid gap-3" data-testid="rcos-forge-receipts">
        @for (r of receipts(); track r.hash) {
          <li
            class="border border-rcos-skin/15 rounded p-4 bg-black/20"
            data-rcos-trace="cinema.rcos.ux.forge.card"
          >
            <div class="flex justify-between items-baseline gap-3">
              <code class="text-rcos-pulse text-xs">{{ r.schema }}</code>
              <time class="text-rcos-skin/40 text-xs">{{ r.signedAtUtcIso }}</time>
            </div>
            <div class="mt-2 text-xs font-mono text-rcos-skin/70 break-all">
              hash: {{ r.hash }}
            </div>
            <div class="mt-1 text-xs font-mono text-rcos-skin/40 break-all">
              sig:  {{ shortSig(r.signatureHex) }}
            </div>
          </li>
        }
      </ol>
    </main>
  `,
})
export class ForgeSurface {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly cdr = inject(ChangeDetectorRef);
  private eventSource: EventSource | null = null;

  protected jobIdInput = "job_kan_362_scene_001";
  protected readonly activeJobId = signal<string>("");
  protected readonly status = signal<"idle" | "connecting" | "connected" | "error">("idle");
  protected readonly errorMessage = signal<string>("");
  protected readonly receipts = signal<readonly ReceiptEnvelope[]>([]);

  constructor() {
    this.destroyRef.onDestroy(() => this.disconnect());
  }

  protected connect(): void {
    const jobId = (this.jobIdInput ?? "").trim();
    if (!jobId) return;

    this.disconnect();
    this.activeJobId.set(jobId);
    this.status.set("connecting");
    this.errorMessage.set("");
    this.receipts.set([]);

    // Snapshot first — guarantees we render real data even if SSE is blocked.
    this.http
      .get<ReceiptEnvelope[]>(`/api/receipts/${encodeURIComponent(jobId)}`)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (envs) => {
          this.receipts.set(envs ?? []);
          this.openStream(jobId);
        },
        error: (err) => {
          this.errorMessage.set(`snapshot failed: ${err?.message ?? err}`);
          this.status.set("error");
          this.cdr.markForCheck();
        },
      });
  }

  private openStream(jobId: string): void {
    const url = `/hubs/receipts/${encodeURIComponent(jobId)}`;
    const src = new EventSource(url);
    this.eventSource = src;

    src.addEventListener("receipt", (e) => {
      try {
        const env = JSON.parse((e as MessageEvent).data) as ReceiptEnvelope;
        // De-dupe on (schema + hash) — bus is idempotent on these.
        const existing = this.receipts();
        if (existing.some((r) => r.schema === env.schema && r.hash === env.hash)) return;
        this.receipts.set([...existing, env]);
        this.cdr.markForCheck();
      } catch {
        // Skip malformed payloads — Ns cinema.rcos.ux.forge:bad-event.
      }
    });

    src.onopen = () => {
      this.status.set("connected");
      this.cdr.markForCheck();
    };
    src.onerror = () => {
      this.status.set("error");
      this.errorMessage.set("stream interrupted");
      this.cdr.markForCheck();
    };
  }

  private disconnect(): void {
    this.eventSource?.close();
    this.eventSource = null;
  }

  protected shortSig(sig: string): string {
    if (!sig) return "";
    return sig.length > 24 ? `${sig.slice(0, 12)}\u2026${sig.slice(-8)}` : sig;
  }
}
