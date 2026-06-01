/**
 * KAN-346 — Textbook RSA verify for CompilerPerformanceReceipt.
 *
 * Matches the C# CompilerPerformanceReceiptSigner.Verify path:
 *   1. Canonical-JSON the receipt with ContentHashBlake2b / SignatureHex blanked.
 *   2. Blake2b-256 the bytes → digest.
 *   3. Expected msg = BigInt(digest, big-endian, unsigned) mod N.
 *   4. Recovered msg = sig ^ E mod N.
 *   5. Verified iff recovered === expected.
 *
 * Receipts use the fixture charter triple D=2753, E=17, N=3233.
 * That keeps every signature in the receipt under 4 hex chars; the
 * scheme is provably non-secret and exists to prove the verification
 * surface, not to be a production PKI. KAN-360 owns the real PKI swap.
 *
 * Reason-trace namespace: cinema.rcos.ux.why.verify
 */

import { blake2b, toHexUpper } from "./blake2b";
import { canonicalJsonBytes } from "./canonical-json";

const NS = "cinema.rcos.ux.why.verify";

export interface CompilerPassFingerprint {
  passName: string;
  order: number;
  inputCount: number;
  outputCount: number;
  outputDigestBlake2bHex: string;
  reason: string;
}

export interface CompilerPerformanceReceipt {
  schema: string;
  jobId: string;
  planId: string;
  sceneId: string;
  styleProfileName: string;
  seed: number;
  beatCount: number;
  shotCount: number;
  totalDurationSeconds: number;
  compiledAtUtcIso: string;
  durationMs: number;
  passes: readonly CompilerPassFingerprint[];
  contentHashBlake2b: string;
  signatureHex: string;
}

export interface VerifyResult {
  readonly verified: boolean;
  readonly recomputedHashHex: string;
  readonly receiptHashHex: string;
  readonly recoveredMsg: bigint;
  readonly expectedMsg: bigint;
  readonly reason: string;
}

/**
 * Rebuild the canonical-JSON-able shape in the exact declared order of
 * the C# record so JSON.stringify (via canonicalJsonBytes) emits the
 * same byte sequence the signer used.
 */
function rebuildCanonicalShape(r: CompilerPerformanceReceipt): unknown {
  return {
    schema: r.schema,
    jobId: r.jobId,
    planId: r.planId,
    sceneId: r.sceneId,
    styleProfileName: r.styleProfileName,
    seed: r.seed,
    beatCount: r.beatCount,
    shotCount: r.shotCount,
    totalDurationSeconds: r.totalDurationSeconds,
    compiledAtUtcIso: r.compiledAtUtcIso,
    durationMs: r.durationMs,
    passes: r.passes.map((p) => ({
      passName: p.passName,
      order: p.order,
      inputCount: p.inputCount,
      outputCount: p.outputCount,
      outputDigestBlake2bHex: p.outputDigestBlake2bHex,
      reason: p.reason,
    })),
    contentHashBlake2b: "",
    signatureHex: "",
  };
}

function bytesToBigIntBE(bytes: Uint8Array): bigint {
  let n = 0n;
  for (let i = 0; i < bytes.length; i++) n = (n << 8n) | BigInt(bytes[i]);
  return n;
}

function modPow(base: bigint, exp: bigint, mod: bigint): bigint {
  if (mod === 1n) return 0n;
  let result = 1n;
  let b = base % mod;
  let e = exp;
  while (e > 0n) {
    if (e & 1n) result = (result * b) % mod;
    e >>= 1n;
    b = (b * b) % mod;
  }
  return result;
}

export function verifyCompilerPerformanceReceipt(
  receipt: CompilerPerformanceReceipt,
  e: bigint,
  n: bigint,
): VerifyResult {
  if (!receipt) throw new Error(NS + ":receipt-null");
  if (!receipt.contentHashBlake2b) {
    return failure(NS + ":content-hash-missing");
  }
  if (!receipt.signatureHex) {
    return failure(NS + ":signature-missing");
  }

  const stripped = rebuildCanonicalShape(receipt);
  const bytes = canonicalJsonBytes(stripped);
  const digest = blake2b(bytes, 32);
  const recomputedHashHex = toHexUpper(digest);

  if (recomputedHashHex.toUpperCase() !== receipt.contentHashBlake2b.toUpperCase()) {
    return {
      verified: false,
      recomputedHashHex,
      receiptHashHex: receipt.contentHashBlake2b,
      recoveredMsg: 0n,
      expectedMsg: 0n,
      reason: `${NS}:hash-mismatch`,
    };
  }

  const expectedMsg = bytesToBigIntBE(digest) % n;
  const sig = BigInt("0x" + receipt.signatureHex);
  const recoveredMsg = modPow(sig, e, n);

  return {
    verified: recoveredMsg === expectedMsg,
    recomputedHashHex,
    receiptHashHex: receipt.contentHashBlake2b,
    recoveredMsg,
    expectedMsg,
    reason: recoveredMsg === expectedMsg
      ? `${NS}:ok`
      : `${NS}:signature-mismatch`,
  };
}

function failure(reason: string): VerifyResult {
  return {
    verified: false,
    recomputedHashHex: "",
    receiptHashHex: "",
    recoveredMsg: 0n,
    expectedMsg: 0n,
    reason,
  };
}

/** Charter fixture triple — matches C# ReceiptKeys.{D,E,N}. */
export const CHARTER_FIXTURE = {
  D: 2753n,
  E: 17n,
  N: 3233n,
} as const;
