/**
 * STACK-DISCIPLINE A39 · Stack-SSOT Playwright fixture gate
 *
 * Acceptance:
 *   1. stack-manifest.json exists.
 *   2. SQL Server canonical RDBMS row aligns with docker-compose.yml.
 *   3. ciGateMatrix has 10 rules.
 *
 * Skipped unless RUN_STACK_SSOT_LOCK=1.
 * Reason-trace Ns = cinema.stack.ssot.
 */
import { test, expect } from '@playwright/test';
import * as fs from 'node:fs';
import * as path from 'node:path';

const RUN = process.env['RUN_STACK_SSOT_LOCK'] === '1';
const REPO_ROOT = path.resolve(__dirname, '..', '..', '..');
const MANIFEST = path.join(REPO_ROOT, 'src', 'MyBrotherMemory', 'stack-ssot-v0', 'stack-manifest.json');
const COMPOSE  = path.join(REPO_ROOT, 'docker-compose.yml');

test.describe('A39 · Stack-SSOT gate', () => {
  test.skip(!RUN, 'gated on RUN_STACK_SSOT_LOCK=1');

  test('canonical RDBMS matches docker-compose; 10 CI rules declared', async () => {
    expect(fs.existsSync(MANIFEST), 'cinema.stack.ssot.manifest-missing').toBeTruthy();
    const manifest = JSON.parse(fs.readFileSync(MANIFEST, 'utf-8'));
    const compose  = fs.readFileSync(COMPOSE, 'utf-8');

    const sql = manifest.stores.canonical_rdbms;
    expect(compose).toContain(`container_name: ${sql.container}`);
    expect(compose).toContain(`image: ${sql.image}`);
    expect(compose).toContain(`"${sql.port}:${sql.port}"`);

    expect(Array.isArray(manifest.ciGateMatrix)).toBeTruthy();
    expect(manifest.ciGateMatrix.length).toBe(10);
  });

  test('no postgres mention in BharatCinemaOSAIM markdown', async () => {
    const aimDir = path.join(REPO_ROOT, 'BharatCinemaOSAIM');
    const files = fs.readdirSync(aimDir).filter(f => f.endsWith('.md'));
    const hits: string[] = [];
    for (const f of files) {
      const text = fs.readFileSync(path.join(aimDir, f), 'utf-8').toLowerCase();
      // Drift terms only — allow doc-drift annotations and 'sql server' mentions.
      if (/\bpostgresql\b/.test(text) || /\bnpgsql\b/.test(text)) {
        hits.push(f);
      }
    }
    expect(hits, `cinema.stack.ssot.drift.postgres-mention|files=${hits.join(';')}`).toEqual([]);
  });
});
