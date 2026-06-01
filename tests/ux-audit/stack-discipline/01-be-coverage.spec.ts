/**
 * STACK-DISCIPLINE A42 · BeCoverage Playwright fixture gate
 *
 * Acceptance:
 *   1. Coverage matrix file exists and has 22 BE rows.
 *   2. summary.newExternalToolsRequired === 0 (the 2026-05-23 promise).
 *   3. summary.rowsWithoutOwningTask === 0.
 *
 * Skipped unless RUN_BE_COVERAGE_LOCK=1.
 * Reason-trace Ns = cinema.stack.be-coverage.
 */
import { test, expect } from '@playwright/test';
import * as fs from 'node:fs';
import * as path from 'node:path';

const RUN = process.env['RUN_BE_COVERAGE_LOCK'] === '1';
const REPO_ROOT = path.resolve(__dirname, '..', '..', '..');
const MATRIX = path.join(REPO_ROOT, 'src', 'MyBrotherMemory', 'be-coverage-v0', 'be-coverage-matrix.json');

test.describe('A42 · BeCoverage gate', () => {
  test.skip(!RUN, 'gated on RUN_BE_COVERAGE_LOCK=1');

  test('22 BE rows, zero new external tools, zero rows without owningTask', async () => {
    expect(fs.existsSync(MATRIX), 'cinema.stack.be-coverage.matrix-missing').toBeTruthy();
    const doc = JSON.parse(fs.readFileSync(MATRIX, 'utf-8'));
    expect(Array.isArray(doc.rows)).toBeTruthy();
    expect(doc.rows.length).toBe(22);
    expect(doc.summary.totalRows).toBe(22);
    expect(doc.summary.newExternalToolsRequired).toBe(0);
    expect(doc.summary.rowsWithoutOwningTask).toBe(0);

    const ids = (doc.rows as Array<{ beId: string }>).map(r => r.beId).sort();
    const expected = Array.from({ length: 22 }, (_, i) => `BE-${i + 1}`).sort();
    expect(ids).toEqual(expected);
  });
});
