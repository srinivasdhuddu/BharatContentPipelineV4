/**
 * STACK-DISCIPLINE A40 · Hard-Exclusions (Law 6 grep) Playwright fixture gate
 *
 * Acceptance:
 *   1. exclusion-list.json exists with 8 categories.
 *   2. No banned token from any category appears in scoped files (with
 *      fallback / obsolete markers honoured).
 *
 * Skipped unless RUN_HARD_EXCLUSIONS_LOCK=1.
 * Reason-trace Ns = cinema.stack.law6.
 */
import { test, expect } from '@playwright/test';
import * as fs from 'node:fs';
import * as path from 'node:path';

const RUN = process.env['RUN_HARD_EXCLUSIONS_LOCK'] === '1';
const REPO_ROOT = path.resolve(__dirname, '..', '..', '..');
const LIST = path.join(REPO_ROOT, 'src', 'MyBrotherMemory', 'hard-exclusions-v0', 'exclusion-list.json');
const FALLBACK_MARKER = 'LAW-6-FALLBACK-OK';
const OBSOLETE_MARKER = 'retired by BE-4 BU';

test.describe('A40 · Hard-Exclusions gate', () => {
  test.skip(!RUN, 'gated on RUN_HARD_EXCLUSIONS_LOCK=1');

  test('exclusion list shape: 8 categories declared', async () => {
    expect(fs.existsSync(LIST), 'cinema.stack.law6.list-missing').toBeTruthy();
    const doc = JSON.parse(fs.readFileSync(LIST, 'utf-8'));
    expect(Array.isArray(doc.categories)).toBeTruthy();
    expect(doc.categories.length).toBe(8);
  });

  test('zero violations across all categories on current main', async () => {
    const doc = JSON.parse(fs.readFileSync(LIST, 'utf-8'));
    const violations: string[] = [];
    for (const cat of doc.categories) {
      for (const file of walkRoot(REPO_ROOT, cat.scope as string[], (cat.allowList ?? []) as string[])) {
        const text = fs.readFileSync(file, 'utf-8');
        const lines = text.split('\n');
        for (let i = 0; i < lines.length; i++) {
          const line = lines[i];
          if (cat.namedFallbackOk && line.includes(FALLBACK_MARKER)) continue;
          for (const p of cat.patterns as string[]) {
            const rx = new RegExp(p);
            if (!rx.test(line)) continue;
            if (cat.obsoleteMarker) {
              const above = i > 0 ? lines[i - 1] : '';
              if (line.includes(OBSOLETE_MARKER) || above.includes(OBSOLETE_MARKER)) break;
            }
            violations.push(`${cat.id}|${path.relative(REPO_ROOT, file).replace(/\\/g, '/')}|${i + 1}|${line.trim().slice(0, 120)}`);
            break;
          }
        }
      }
    }
    expect(violations, `cinema.stack.law6.violations:\n${violations.slice(0, 10).join('\n')}`).toEqual([]);
  });
});

// ---------- helpers ----------

function globToRegex(glob: string): RegExp {
  let out = '^';
  for (let i = 0; i < glob.length; i++) {
    const c = glob[i];
    if (c === '*' && glob[i + 1] === '*') {
      out += '.*'; i++;
      if (glob[i + 1] === '/') { out += '/'; i++; }
    } else if (c === '*') out += '[^/]*';
    else if (c === '?') out += '.';
    else if ('.()+|^${}[]'.includes(c)) out += `\\${c}`;
    else out += c;
  }
  out += '$';
  return new RegExp(out, 'i');
}

function* walkRoot(root: string, include: string[], exclude: string[]): IterableIterator<string> {
  const incRx = include.map(globToRegex);
  const excRx = exclude.map(globToRegex);
  function* walk(dir: string): IterableIterator<string> {
    for (const ent of fs.readdirSync(dir, { withFileTypes: true })) {
      if (ent.name === 'node_modules' || ent.name === '.git' || ent.name === '.venv' ||
          ent.name === 'bin' || ent.name === 'obj' || ent.name === 'playwright-report' ||
          ent.name === 'test-results') continue;
      const full = path.join(dir, ent.name);
      if (ent.isDirectory()) { yield* walk(full); continue; }
      const rel = path.relative(root, full).replace(/\\/g, '/');
      if (!incRx.some(r => r.test(rel))) continue;
      if (excRx.some(r => r.test(rel))) continue;
      yield full;
    }
  }
  yield* walk(root);
}
