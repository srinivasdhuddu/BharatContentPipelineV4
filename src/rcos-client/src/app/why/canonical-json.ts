/**
 * KAN-346 — Canonical JSON serializer that byte-matches
 * System.Text.Json + JavaScriptEncoder.Default for the
 * CompilerPerformanceReceipt shape used by signing.
 *
 * Rules (mirrors C# CompilerPerformanceReceiptSigner.CanonicalJson):
 *   - No whitespace (WriteIndented = false).
 *   - camelCase property names (caller supplies object with camelCase keys).
 *   - Property emission order = the order in which keys appear on the
 *     object the caller passes. The /why surface rebuilds the object
 *     explicitly in the C# record's declared order before calling this.
 *   - Strings: escape `"` and `\` standardly; escape control chars and
 *     ANY codepoint >= 0x7F as `\uXXXX` UPPERCASE hex (STJ default);
 *     also escape <, >, &, ', + (STJ JavaScriptEncoder.Default safelist).
 *   - Numbers: integers emitted without decimal point.
 *
 * Reason-trace namespace: cinema.rcos.ux.why.canonical
 */

const NS = "cinema.rcos.ux.why.canonical";

const EXTRA_ESCAPES = new Set<number>([
  0x3C, // <
  0x3E, // >
  0x26, // &
  0x27, // '
  0x2B, // +
  0x60, // ` (defensive — STJ escapes for HTML safety)
]);

function escapeChar(code: number): string {
  return "\\u" + code.toString(16).padStart(4, "0").toUpperCase();
}

function writeString(s: string, out: string[]): void {
  out.push('"');
  for (let i = 0; i < s.length; i++) {
    const c = s.charCodeAt(i);
    if (c === 0x22) { out.push('\\"'); continue; }
    if (c === 0x5C) { out.push("\\\\"); continue; }
    if (c < 0x20) {
      // Standard control-char escapes match STJ.
      if (c === 0x08) out.push("\\b");
      else if (c === 0x09) out.push("\\t");
      else if (c === 0x0A) out.push("\\n");
      else if (c === 0x0C) out.push("\\f");
      else if (c === 0x0D) out.push("\\r");
      else out.push(escapeChar(c));
      continue;
    }
    if (c > 0x7E || EXTRA_ESCAPES.has(c)) {
      out.push(escapeChar(c));
      continue;
    }
    out.push(s[i]);
  }
  out.push('"');
}

function writeValue(v: unknown, out: string[]): void {
  if (v === null) { out.push("null"); return; }
  if (typeof v === "string") { writeString(v, out); return; }
  if (typeof v === "number") {
    if (!Number.isFinite(v)) throw new RangeError(NS + ":non-finite-number");
    if (Number.isInteger(v)) { out.push(v.toString(10)); return; }
    out.push(v.toString());
    return;
  }
  if (typeof v === "bigint") { out.push(v.toString(10)); return; }
  if (typeof v === "boolean") { out.push(v ? "true" : "false"); return; }
  if (Array.isArray(v)) {
    out.push("[");
    for (let i = 0; i < v.length; i++) {
      if (i > 0) out.push(",");
      writeValue(v[i], out);
    }
    out.push("]");
    return;
  }
  if (typeof v === "object") {
    out.push("{");
    let first = true;
    for (const k of Object.keys(v as Record<string, unknown>)) {
      if (!first) out.push(",");
      first = false;
      writeString(k, out);
      out.push(":");
      writeValue((v as Record<string, unknown>)[k], out);
    }
    out.push("}");
    return;
  }
  throw new TypeError(NS + ":unsupported-type");
}

export function canonicalJsonBytes(value: unknown): Uint8Array {
  const parts: string[] = [];
  writeValue(value, parts);
  return new TextEncoder().encode(parts.join(""));
}
