#!/usr/bin/env node
/* PERF.6 — front-end bundle-size gate.
 *
 * Walks `src/client/dist/bharat-dashboard/browser/` and asserts the production
 * bundle stays under the budgets in `docs/perf-budgets.md §5`.  Designed for CI
 * (`.github/workflows/frontend-perf.yml`) — exits non-zero on breach with a
 * named offending artefact.
 *
 * Run:
 *   cd src/client && npm run build
 *   node ../../tools/PerfFrontend/check-bundle.mjs
 */
import { readdirSync, statSync } from 'node:fs';
import { join, extname } from 'node:path';
import process from 'node:process';

const DIST = process.env.BHARAT_DIST_DIR
  ?? join(process.cwd(), 'src', 'client', 'dist', 'bharat-dashboard', 'browser');

// Budgets in BYTES.  Mirror docs/perf-budgets.md §5.
const BUDGETS = {
  initialWarn:   350 * 1024,
  initialError:  500 * 1024,
  lazyWarn:      200 * 1024,
  lazyError:     400 * 1024,
};

function* walk(dir) {
  for (const e of readdirSync(dir, { withFileTypes: true })) {
    const p = join(dir, e.name);
    if (e.isDirectory()) yield* walk(p);
    else yield p;
  }
}

let initialBytes = 0;
const lazyChunks = [];

try {
  for (const f of walk(DIST)) {
    if (extname(f) !== '.js') continue;
    const size = statSync(f).size;
    const base = f.split(/[\\/]/).pop();
    // `main-*.js`, `polyfills-*.js`, `runtime-*.js` ship in the initial bundle.
    if (/^(main|polyfills|runtime)\b/i.test(base)) initialBytes += size;
    else if (/\.chunk\.js$|^chunk-|-[A-Z0-9]{8,}\.js$/.test(base)) lazyChunks.push({ base, size });
  }
} catch (err) {
  console.error(`Could not enumerate ${DIST}: ${err.message}`);
  console.error(`Did you run \`npm run build\` first?`);
  process.exit(2);
}

const errors = [];
const warnings = [];

if (initialBytes >= BUDGETS.initialError)
  errors.push(`initial bundle ${kb(initialBytes)} exceeds error budget ${kb(BUDGETS.initialError)}`);
else if (initialBytes >= BUDGETS.initialWarn)
  warnings.push(`initial bundle ${kb(initialBytes)} exceeds warning budget ${kb(BUDGETS.initialWarn)}`);

for (const c of lazyChunks) {
  if (c.size >= BUDGETS.lazyError)
    errors.push(`lazy chunk ${c.base} ${kb(c.size)} exceeds error budget ${kb(BUDGETS.lazyError)}`);
  else if (c.size >= BUDGETS.lazyWarn)
    warnings.push(`lazy chunk ${c.base} ${kb(c.size)} exceeds warning budget ${kb(BUDGETS.lazyWarn)}`);
}

console.log(`initial bundle: ${kb(initialBytes)}`);
console.log(`lazy chunks   : ${lazyChunks.length} (largest ${kb(Math.max(0, ...lazyChunks.map(c => c.size)))})`);

for (const w of warnings) console.warn(`WARN  ${w}`);
for (const e of errors)   console.error(`ERROR ${e}`);

process.exit(errors.length === 0 ? 0 : 1);

function kb(n) { return `${(n / 1024).toFixed(1)} kB`; }
