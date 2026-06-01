/**
 * KAN-349 — Byte-diff primitive for the /replay strip.
 *
 * Pure TypeScript, no deps. Given two Uint8Array payloads (typically the
 * canonical-JSON bytes of two receipt envelopes), it produces:
 *   - per-byte equal/differ flags (truncated/padded to a target width
 *     so the UI strip is constant-pixel),
 *   - aggregate stats (lenA, lenB, totalDiffBytes, firstDiffOffset).
 *
 * The strip is the *honest* proof of determinism: if two replays of the
 * same job-seed pair don't produce byte-equal canonical JSON, the strip
 * lights red at the first divergence. No "approximate equality".
 *
 * Reason-trace namespace: cinema.rcos.ux.replay.bytediff
 */

const NS = "cinema.rcos.ux.replay.bytediff";

export interface ByteDiffStrip {
  /** target render width in cells. */
  readonly width: number;
  /** length of canonical bytes in run A. */
  readonly lenA: number;
  /** length of canonical bytes in run B. */
  readonly lenB: number;
  /** total bytes that differ across the overlap, plus any length tail. */
  readonly totalDiffBytes: number;
  /** offset of the first differing byte, or -1 if equal up to min(lenA,lenB). */
  readonly firstDiffOffset: number;
  /** per-cell flag: true = at least one byte in this cell differed. */
  readonly cells: readonly boolean[];
  /** convenience: whether every byte matched and lenA===lenB. */
  readonly identical: boolean;
  /** reason string in the standard Ns format. */
  readonly reason: string;
}

export function computeByteDiff(
  a: Uint8Array,
  b: Uint8Array,
  width = 256,
): ByteDiffStrip {
  if (width < 1) throw new RangeError(`${NS}:width-oor`);

  const maxLen = Math.max(a.length, b.length);
  const minLen = Math.min(a.length, b.length);

  // First diff in the overlapping region.
  let firstDiff = -1;
  for (let i = 0; i < minLen; i++) {
    if (a[i] !== b[i]) { firstDiff = i; break; }
  }
  // If overlap matched but lengths differ, the divergence is at minLen.
  if (firstDiff === -1 && a.length !== b.length) firstDiff = minLen;

  // Count total differing bytes — overlap mismatch + any length tail.
  let totalDiff = 0;
  for (let i = 0; i < minLen; i++) if (a[i] !== b[i]) totalDiff++;
  totalDiff += (maxLen - minLen);

  // Bin into `width` cells over the union length [0, maxLen).
  const cells = new Array<boolean>(width).fill(false);
  if (maxLen > 0) {
    for (let i = 0; i < maxLen; i++) {
      const aByte = i < a.length ? a[i] : -1;
      const bByte = i < b.length ? b[i] : -2;
      if (aByte !== bByte) {
        const cell = Math.min(width - 1, Math.floor((i * width) / maxLen));
        cells[cell] = true;
      }
    }
  }

  const identical = a.length === b.length && totalDiff === 0;
  const reason = identical
    ? `${NS}:identical len=${a.length}`
    : `${NS}:diverged firstDiff=${firstDiff} totalDiffBytes=${totalDiff} lenA=${a.length} lenB=${b.length}`;

  return {
    width,
    lenA: a.length,
    lenB: b.length,
    totalDiffBytes: totalDiff,
    firstDiffOffset: firstDiff,
    cells,
    identical,
    reason,
  };
}

/**
 * UTF-8 encode a string for diff input. Trivial helper; kept here so the
 * surface module doesn't reach into TextEncoder directly and we can
 * swap encodings if a future receipt schema mandates one.
 */
export function utf8(s: string): Uint8Array {
  return new TextEncoder().encode(s);
}
