/**
 * BNOS Commit 9c — Brain Event wire-shape (TypeScript projection).
 *
 * MUST stay byte-equivalent to `NarrativeService/Hubs/BrainEvent.cs`.
 * Any change here MUST be mirrored there (and vice-versa) — there is no
 * code-gen yet; the BrainHub contract test asserts the kinds roster is
 * locked, so divergence here will be caught the moment a Playwright spec
 * sends an unknown kind through the test hook.
 */

/** Locked roster — must match `BrainEventKinds.AllKinds` server-side. */
export const BRAIN_EVENT_KINDS = [
  'scoring-completed',
  'mutation-applied',
  'action-pending',
  'lens-snapshot',
  'whisper',
] as const;

export type BrainEventKind = typeof BRAIN_EVENT_KINDS[number];

export interface BrainEvent {
  readonly jobId: string;
  readonly kind: BrainEventKind;
  readonly sequence: number;
  readonly payload: unknown;
}
