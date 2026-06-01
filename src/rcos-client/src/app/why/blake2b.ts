/**
 * KAN-346 — Browser-side Blake2b-256 hash.
 *
 * Pure TypeScript, no deps. Mirrors RFC 7693 and the C# reference at
 * src/SharedLibrary/Intelligence/VideoLab/Blake2bHash.cs byte-for-byte
 * for digestBytes=32.
 *
 * Uses BigInt for the 64-bit lanes — 12 rounds × 8 G-calls per block is
 * cheap enough for receipt-sized payloads. The /why surface verifies one
 * receipt at a time; throughput is not a concern.
 *
 * Reason-trace namespace: cinema.rcos.ux.why.blake2b
 */

const MASK64 = (1n << 64n) - 1n;

const IV: readonly bigint[] = [
  0x6A09E667F3BCC908n, 0xBB67AE8584CAA73Bn, 0x3C6EF372FE94F82Bn, 0xA54FF53A5F1D36F1n,
  0x510E527FADE682D1n, 0x9B05688C2B3E6C1Fn, 0x1F83D9ABFB41BD6Bn, 0x5BE0CD19137E2179n,
];

const SIGMA: readonly (readonly number[])[] = [
  [ 0, 1, 2, 3, 4, 5, 6, 7, 8, 9,10,11,12,13,14,15],
  [14,10, 4, 8, 9,15,13, 6, 1,12, 0, 2,11, 7, 5, 3],
  [11, 8,12, 0, 5, 2,15,13,10,14, 3, 6, 7, 1, 9, 4],
  [ 7, 9, 3, 1,13,12,11,14, 2, 6, 5,10, 4, 0,15, 8],
  [ 9, 0, 5, 7, 2, 4,10,15,14, 1,11,12, 6, 8, 3,13],
  [ 2,12, 6,10, 0,11, 8, 3, 4,13, 7, 5,15,14, 1, 9],
  [12, 5, 1,15,14,13, 4,10, 0, 7, 6, 3, 9, 2, 8,11],
  [13,11, 7,14,12, 1, 3, 9, 5, 0,15, 4, 8, 6, 2,10],
  [ 6,15,14, 9,11, 3, 0, 8,12, 2,13, 7, 1, 4,10, 5],
  [10, 2, 8, 4, 7, 6, 1, 5,15,11, 9,14, 3,12,13, 0],
  [ 0, 1, 2, 3, 4, 5, 6, 7, 8, 9,10,11,12,13,14,15],
  [14,10, 4, 8, 9,15,13, 6, 1,12, 0, 2,11, 7, 5, 3],
];

function rotr64(x: bigint, n: bigint): bigint {
  return (((x >> n) | (x << (64n - n))) & MASK64);
}

function G(v: bigint[], a: number, b: number, c: number, d: number, x: bigint, y: bigint): void {
  v[a] = (v[a] + v[b] + x) & MASK64;
  v[d] = rotr64(v[d] ^ v[a], 32n);
  v[c] = (v[c] + v[d]) & MASK64;
  v[b] = rotr64(v[b] ^ v[c], 24n);
  v[a] = (v[a] + v[b] + y) & MASK64;
  v[d] = rotr64(v[d] ^ v[a], 16n);
  v[c] = (v[c] + v[d]) & MASK64;
  v[b] = rotr64(v[b] ^ v[c], 63n);
}

function compress(h: bigint[], block: Uint8Array, blockOffset: number, t: bigint, finalBlock: boolean): void {
  const v: bigint[] = new Array(16);
  for (let i = 0; i < 8; i++) { v[i] = h[i]; v[i + 8] = IV[i]; }
  v[12] ^= t;
  if (finalBlock) v[14] ^= 0xFFFFFFFFFFFFFFFFn;

  const m: bigint[] = new Array(16);
  for (let i = 0; i < 16; i++) {
    const o = blockOffset + i * 8;
    m[i] =
      BigInt(block[o]) |
      (BigInt(block[o + 1]) << 8n) |
      (BigInt(block[o + 2]) << 16n) |
      (BigInt(block[o + 3]) << 24n) |
      (BigInt(block[o + 4]) << 32n) |
      (BigInt(block[o + 5]) << 40n) |
      (BigInt(block[o + 6]) << 48n) |
      (BigInt(block[o + 7]) << 56n);
  }

  for (let r = 0; r < 12; r++) {
    const s = SIGMA[r];
    G(v, 0, 4,  8, 12, m[s[0]],  m[s[1]]);
    G(v, 1, 5,  9, 13, m[s[2]],  m[s[3]]);
    G(v, 2, 6, 10, 14, m[s[4]],  m[s[5]]);
    G(v, 3, 7, 11, 15, m[s[6]],  m[s[7]]);
    G(v, 0, 5, 10, 15, m[s[8]],  m[s[9]]);
    G(v, 1, 6, 11, 12, m[s[10]], m[s[11]]);
    G(v, 2, 7,  8, 13, m[s[12]], m[s[13]]);
    G(v, 3, 4,  9, 14, m[s[14]], m[s[15]]);
  }

  for (let i = 0; i < 8; i++) h[i] ^= v[i] ^ v[i + 8];
}

export function blake2b(data: Uint8Array, digestBytes = 32): Uint8Array {
  if (digestBytes < 1 || digestBytes > 64) {
    throw new RangeError("cinema.rcos.ux.why.blake2b:digest-bytes-oor");
  }
  const h: bigint[] = IV.slice();
  h[0] ^= 0x01010000n ^ BigInt(digestBytes);

  let tCounter = 0n;
  let offset = 0;
  while (data.length - offset > 128) {
    tCounter += 128n;
    compress(h, data, offset, tCounter, false);
    offset += 128;
  }
  const remaining = data.length - offset;
  const finalBlock = new Uint8Array(128);
  if (remaining > 0) finalBlock.set(data.subarray(offset, offset + remaining));
  tCounter += BigInt(remaining);
  compress(h, finalBlock, 0, tCounter, true);

  const out = new Uint8Array(digestBytes);
  for (let i = 0; i < digestBytes; i++) {
    out[i] = Number((h[(i / 8) | 0] >> BigInt(8 * (i % 8))) & 0xFFn);
  }
  return out;
}

export function toHexUpper(bytes: Uint8Array): string {
  let s = "";
  for (let i = 0; i < bytes.length; i++) {
    s += bytes[i].toString(16).padStart(2, "0").toUpperCase();
  }
  return s;
}
