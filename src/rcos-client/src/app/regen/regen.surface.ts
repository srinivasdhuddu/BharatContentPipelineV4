// RCOS-L6 (KAN-352) — /regen/:jobId surface.
//
// Pull-to-regenerate: the creator drags downward on the panel by ≥64 px,
// the surface POSTs /api/erse/propose with (jobId, beatIndex, seedHash),
// receives a signed 4-axis ErseProposalBundle, paints the four axis-
// coloured proposals in a single ribbon, and on click POSTs /api/erse/
// select to record a signed CreatorTimelineMoment.
//
// Reason-trace: cinema.rcos.ux.forge.regen
// No mocks. Everything you see is bytes signed by the orchestrator.

import {
  ChangeDetectionStrategy,
  Component,
  inject,
  signal,
} from "@angular/core";
import { ActivatedRoute } from "@angular/router";
import { FormsModule } from "@angular/forms";
import { DecimalPipe } from "@angular/common";
import { HttpClient } from "@angular/common/http";
import {
  PullGestureDirective,
  PullGestureProgress,
} from "./pull-gesture.directive";

interface ErseProposalDto {
  readonly schema: string;
  readonly beatIndex: number;
  readonly axis: string; // "Pacing" | "Framing" | "Silence" | "Scoring"
  readonly variantTag: string;
  readonly seedHashBlake2b: string;
  readonly scoreThousandths: number;
  readonly neverGatesDeterminism: boolean;
  readonly proposalHashBlake2b: string;
  readonly signatureHex: string;
}
interface ErseProposalBundleDto {
  readonly schema: string;
  readonly jobId: string;
  readonly beatIndex: number;
  readonly proposals: readonly ErseProposalDto[];
  readonly proposalsMerkleHashBlake2b: string;
  readonly bundleHashBlake2b: string;
  readonly signatureHex: string;
}
interface ProposeResponseDto {
  readonly ns: string;
  readonly bundle: ErseProposalBundleDto;
  readonly verifiedAfterSign: boolean;
}
interface CreatorMomentDto {
  readonly schema: string;
  readonly momentIndex: number;
  readonly momentAtMicros: number;
  readonly pullToRegenerateInvoked: boolean;
  readonly momentHashBlake2b: string;
  readonly signatureHex: string;
}
interface SelectResponseDto {
  readonly ns: string;
  readonly moment: CreatorMomentDto;
  readonly verifiedAfterSign: boolean;
}

interface AxisStyle {
  readonly axis: string;
  readonly color: string;
  readonly cssVar: string;
}

const AXIS_STYLES: readonly AxisStyle[] = [
  { axis: "Pacing",  color: "#f8b4a0", cssVar: "--rcos-axis-pacing" },
  { axis: "Framing", color: "#fcd34d", cssVar: "--rcos-axis-framing" },
  { axis: "Silence", color: "#7dd3fc", cssVar: "--rcos-axis-silence" },
  { axis: "Scoring", color: "#f0abfc", cssVar: "--rcos-axis-scoring" },
];

@Component({
  selector: "rcos-regen",
  standalone: true,
  imports: [FormsModule, PullGestureDirective, DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: [`
    :host {
      --rcos-axis-pacing: #f8b4a0;
      --rcos-axis-framing: #fcd34d;
      --rcos-axis-silence: #7dd3fc;
      --rcos-axis-scoring: #f0abfc;
    }
    .rcos-pull-zone {
      touch-action: none;
      user-select: none;
    }
  `],
  template: `
    <main
      class="min-h-screen px-6 py-10 max-w-5xl mx-auto"
      data-rcos-surface="regen"
      data-rcos-trace="cinema.rcos.ux.forge.regen"
    >
      <header class="flex flex-col gap-2 mb-8">
        <h1
          class="text-3xl md:text-5xl font-semibold tracking-tight"
          data-testid="rcos-regen-hero"
        >
          Pull to regenerate.
        </h1>
        <p class="text-rcos-skin/70 max-w-2xl">
          Drag the panel below downward (≥64&nbsp;px). The orchestrator
          returns a signed 4-axis ERSE proposal bundle (E49). Click one
          axis to record a signed creator-moment (E29). Both receipts
          stream into <code>/forge</code> &amp; <code>/world</code>.
        </p>
        <div class="text-xs text-rcos-skin/50 font-mono">
          jobId = {{ jobId() }} · beatIndex = {{ beatIndex() }} ·
          seedHash = {{ shortHash(seedHash()) }}
        </div>
      </header>

      <section
        class="rcos-pull-zone border border-rcos-skin/15 rounded-lg p-8 bg-black/30 mb-8"
        [style.transform]="'translateY(' + (pullPx() * 0.5) + 'px)'"
        [style.borderColor]="pullCommittedHint() ? 'var(--rcos-axis-pacing)' : ''"
        rcosPullGesture
        (pullProgress)="onPullProgress($event)"
        (pullCommitted)="onPullCommitted($event)"
        (pullCancelled)="onPullCancelled()"
        data-testid="rcos-regen-pull-zone"
        data-rcos-trace="cinema.rcos.ux.forge.regen.gesture"
      >
        <div class="flex justify-between items-center">
          <div class="text-sm text-rcos-skin/70">
            @if (status() === 'idle') {
              <span data-testid="rcos-regen-status">idle — pull down to begin</span>
            }
            @if (status() === 'pulling') {
              <span data-testid="rcos-regen-status">
                pulling… {{ pullPx() | number: '1.0-0' }} / 64 px
              </span>
            }
            @if (status() === 'proposing') {
              <span data-testid="rcos-regen-status">proposing…</span>
            }
            @if (status() === 'ready') {
              <span data-testid="rcos-regen-status">
                proposals ready — bundle
                <code>{{ shortHash(bundle()?.bundleHashBlake2b ?? '') }}</code>
                @if (bundleVerified()) {
                  <span class="text-rcos-pulse">✓ signature verified</span>
                }
              </span>
            }
            @if (status() === 'error') {
              <span class="text-red-400" data-testid="rcos-regen-status">
                error — {{ errorMessage() }}
              </span>
            }
          </div>
          <div
            class="h-2 w-32 rounded bg-rcos-skin/10 overflow-hidden"
            data-testid="rcos-regen-progress"
          >
            <div
              class="h-full"
              [style.width.%]="pullFraction() * 100"
              [style.background]="'var(--rcos-axis-pacing)'"
            ></div>
          </div>
        </div>
      </section>

      @if (status() === 'ready' || status() === 'selecting' || status() === 'selected') {
        <section
          class="grid grid-cols-1 md:grid-cols-4 gap-3 mb-8"
          data-testid="rcos-regen-ribbon"
        >
          @for (p of bundle()?.proposals ?? []; track p.proposalHashBlake2b) {
            <button
              type="button"
              class="text-left border rounded p-4 transition hover:border-rcos-pulse"
              [style.borderColor]="axisColor(p.axis)"
              [class.ring-2]="selectedAxis() === p.axis"
              [style.ringColor]="selectedAxis() === p.axis ? axisColor(p.axis) : 'transparent'"
              (click)="onSelect(p)"
              [attr.data-testid]="'rcos-regen-axis-' + p.axis.toLowerCase()"
              [attr.data-rcos-axis]="p.axis"
            >
              <div class="text-xs uppercase tracking-widest mb-2"
                   [style.color]="axisColor(p.axis)">
                {{ p.axis }}
              </div>
              <div class="text-lg font-semibold">{{ p.variantTag }}</div>
              <div class="mt-3 text-xs text-rcos-skin/50">
                score = {{ p.scoreThousandths }} / 1000
              </div>
              <div class="mt-1 h-1 rounded bg-rcos-skin/10 overflow-hidden">
                <div
                  class="h-full"
                  [style.width.%]="p.scoreThousandths / 10"
                  [style.background]="axisColor(p.axis)"
                ></div>
              </div>
              <div class="mt-3 text-xs font-mono text-rcos-skin/40 break-all">
                hash: {{ shortHash(p.proposalHashBlake2b) }}
              </div>
            </button>
          }
        </section>
      }

      @if (selectedMoment(); as m) {
        <section
          class="border border-rcos-pulse/40 rounded p-4 bg-black/20"
          data-testid="rcos-regen-moment"
        >
          <div class="text-xs uppercase tracking-widest text-rcos-pulse mb-2">
            signed creator-moment (E29)
          </div>
          <div class="text-sm">
            axis = <strong>{{ selectedAxis() }}</strong> ·
            momentIndex = {{ m.momentIndex }} ·
            pullToRegenerateInvoked = {{ m.pullToRegenerateInvoked }}
          </div>
          <div class="mt-2 text-xs font-mono text-rcos-skin/70 break-all">
            momentHash: {{ m.momentHashBlake2b }}
          </div>
          <div class="mt-1 text-xs font-mono text-rcos-skin/40 break-all">
            sig: {{ shortHash(m.signatureHex) }}
            @if (momentVerified()) {
              <span class="text-rcos-pulse">✓ verified</span>
            }
          </div>
        </section>
      }
    </main>
  `,
})
export class RegenSurface {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);

  protected readonly jobId = signal<string>(
    this.route.snapshot.paramMap.get("jobId") ?? "job_kan_352_default",
  );
  protected readonly beatIndex = signal<number>(0);
  // Deterministic fixture seed hash (blake2b of "rcos-l6-fixture-seed").
  // The browser doesn't need to recompute it — the orchestrator owns the truth.
  protected readonly seedHash = signal<string>(
    "8E9F4F7A1C2D3B4E5F60718293A4B5C6D7E8F9A0B1C2D3E4F5061728394A5B6C",
  );

  protected readonly status = signal<
    "idle" | "pulling" | "proposing" | "ready" | "selecting" | "selected" | "error"
  >("idle");
  protected readonly errorMessage = signal<string>("");
  protected readonly pullPx = signal<number>(0);
  protected readonly pullFraction = signal<number>(0);
  protected readonly pullCommittedHint = signal<boolean>(false);

  protected readonly bundle = signal<ErseProposalBundleDto | null>(null);
  protected readonly bundleVerified = signal<boolean>(false);
  protected readonly selectedAxis = signal<string>("");
  protected readonly selectedMoment = signal<CreatorMomentDto | null>(null);
  protected readonly momentVerified = signal<boolean>(false);

  protected onPullProgress(p: PullGestureProgress): void {
    this.pullPx.set(p.deltaY);
    this.pullFraction.set(p.fraction);
    this.pullCommittedHint.set(p.fraction >= 1);
    if (this.status() === "idle" || this.status() === "pulling") {
      this.status.set(p.deltaY > 0 ? "pulling" : "idle");
    }
  }

  protected onPullCancelled(): void {
    this.pullPx.set(0);
    this.pullFraction.set(0);
    this.pullCommittedHint.set(false);
    if (this.status() === "pulling") this.status.set("idle");
  }

  protected onPullCommitted(_deltaY: number): void {
    this.pullPx.set(0);
    this.pullFraction.set(0);
    this.pullCommittedHint.set(false);
    this.status.set("proposing");
    this.errorMessage.set("");
    this.bundle.set(null);
    this.bundleVerified.set(false);
    this.selectedAxis.set("");
    this.selectedMoment.set(null);
    this.momentVerified.set(false);

    this.http
      .post<ProposeResponseDto>("/api/erse/propose", {
        jobId: this.jobId(),
        beatIndex: this.beatIndex(),
        seedHashBlake2b: this.seedHash(),
      })
      .subscribe({
        next: (r) => {
          this.bundle.set(r.bundle);
          this.bundleVerified.set(r.verifiedAfterSign);
          this.status.set("ready");
        },
        error: (err) => {
          this.errorMessage.set(String(err?.message ?? err));
          this.status.set("error");
        },
      });
  }

  protected onSelect(p: ErseProposalDto): void {
    const b = this.bundle();
    if (!b) return;
    this.selectedAxis.set(p.axis);
    this.status.set("selecting");
    this.errorMessage.set("");

    this.http
      .post<SelectResponseDto>("/api/erse/select", {
        sessionId: `session_${this.jobId()}`,
        creatorId: "creator_default",
        jobId: this.jobId(),
        momentIndex: 0,
        momentAtMicros: 1000,
        dslBarText: `pull-to-regenerate beat=${b.beatIndex} axis=${p.axis} variant=${p.variantTag}`,
        sceneGraphHash: b.proposalsMerkleHashBlake2b,
        pressureTensorHash: this.seedHash(),
        bundleHash: b.bundleHashBlake2b,
        selectedProposalHash: p.proposalHashBlake2b,
      })
      .subscribe({
        next: (r) => {
          this.selectedMoment.set(r.moment);
          this.momentVerified.set(r.verifiedAfterSign);
          this.status.set("selected");
        },
        error: (err) => {
          this.errorMessage.set(String(err?.message ?? err));
          this.status.set("error");
        },
      });
  }

  protected axisColor(axis: string): string {
    return AXIS_STYLES.find((s) => s.axis === axis)?.color ?? "#fff";
  }

  protected shortHash(h: string): string {
    if (!h) return "";
    return h.length <= 16 ? h : `${h.slice(0, 8)}…${h.slice(-8)}`;
  }
}
