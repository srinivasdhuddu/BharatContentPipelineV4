// RCOS-L6 (KAN-352) — PullGestureDirective.
//
// Deterministic vertical-pull gesture, pointer-events only:
//   • pointerdown captures startY and the active pointer-id.
//   • pointermove on the SAME pointer accumulates deltaY (positive = pull
//     downward). Surface emits the live progress in [0..1] so callers
//     can paint a tension indicator.
//   • pointerup fires `pullCommitted` if deltaY >= 64 px, otherwise
//     `pullCancelled`. The threshold is a fixed const — no env config.
//   • pointercancel + lost-pointer-capture always emit `pullCancelled`.
//
// Reason-trace: cinema.rcos.ux.forge.regen.gesture
// No timers, no requestAnimationFrame, no DOM measurement — pure
// pointer deltas. Replayable from event log alone.

import {
  Directive,
  EventEmitter,
  HostListener,
  Output,
} from "@angular/core";

export interface PullGestureProgress {
  readonly deltaY: number;
  readonly fraction: number; // 0..1, deltaY / THRESHOLD_PX clamped.
}

@Directive({
  selector: "[rcosPullGesture]",
  standalone: true,
  exportAs: "rcosPullGesture",
})
export class PullGestureDirective {
  /** Vertical pull distance (px) above which the gesture commits. */
  public static readonly THRESHOLD_PX = 64;

  @Output() public readonly pullProgress = new EventEmitter<PullGestureProgress>();
  @Output() public readonly pullCommitted = new EventEmitter<number>();
  @Output() public readonly pullCancelled = new EventEmitter<void>();

  private activePointerId: number | null = null;
  private startY = 0;

  @HostListener("pointerdown", ["$event"])
  public onPointerDown(ev: PointerEvent): void {
    if (this.activePointerId !== null) return;
    this.activePointerId = ev.pointerId;
    this.startY = ev.clientY;
    const target = ev.target as Element | null;
    if (target && "setPointerCapture" in target) {
      try {
        (target as Element & {
          setPointerCapture(id: number): void;
        }).setPointerCapture(ev.pointerId);
      } catch {
        /* capture optional — gesture works without it. */
      }
    }
    this.emitProgress(0);
  }

  @HostListener("pointermove", ["$event"])
  public onPointerMove(ev: PointerEvent): void {
    if (this.activePointerId !== ev.pointerId) return;
    const deltaY = ev.clientY - this.startY;
    this.emitProgress(deltaY);
  }

  @HostListener("pointerup", ["$event"])
  public onPointerUp(ev: PointerEvent): void {
    if (this.activePointerId !== ev.pointerId) return;
    const deltaY = ev.clientY - this.startY;
    this.activePointerId = null;
    if (deltaY >= PullGestureDirective.THRESHOLD_PX) {
      this.pullCommitted.emit(deltaY);
    } else {
      this.pullCancelled.emit();
    }
  }

  @HostListener("pointercancel", ["$event"])
  public onPointerCancel(ev: PointerEvent): void {
    if (this.activePointerId !== ev.pointerId) return;
    this.activePointerId = null;
    this.pullCancelled.emit();
  }

  @HostListener("lostpointercapture", ["$event"])
  public onLostCapture(ev: PointerEvent): void {
    if (this.activePointerId !== ev.pointerId) return;
    this.activePointerId = null;
    this.pullCancelled.emit();
  }

  private emitProgress(deltaY: number): void {
    const clampedDelta = Math.max(0, deltaY);
    const fraction = Math.min(
      1,
      clampedDelta / PullGestureDirective.THRESHOLD_PX,
    );
    this.pullProgress.emit({ deltaY: clampedDelta, fraction });
  }
}
