/**
 * STACK-DISCIPLINE A41 · SQL Server contract Playwright fixture gate
 *
 * Acceptance:
 *   1. contract.json exists, contains 4 owner schemas + hangfire block.
 *   2. docker-compose connection strings reference Server={container},{port}.
 *   3. Hangfire contract honours retention=30d, dashboardAuth=true, daily backup.
 *
 * Skipped unless RUN_SQLSERVER_CONTRACT_LOCK=1.
 * Reason-trace Ns = cinema.stack.sqlserver.
 */
import { test, expect } from '@playwright/test';
import * as fs from 'node:fs';
import * as path from 'node:path';

const RUN = process.env['RUN_SQLSERVER_CONTRACT_LOCK'] === '1';
const REPO_ROOT = path.resolve(__dirname, '..', '..', '..');
const CONTRACT = path.join(REPO_ROOT, 'src', 'MyBrotherMemory', 'sqlserver-contract-v0', 'contract.json');
const COMPOSE  = path.join(REPO_ROOT, 'docker-compose.yml');

test.describe('A41 · SQL Server contract gate', () => {
  test.skip(!RUN, 'gated on RUN_SQLSERVER_CONTRACT_LOCK=1');

  test('contract shape: 4 ADR-0010 owner schemas + hangfire durability', async () => {
    expect(fs.existsSync(CONTRACT), 'cinema.stack.sqlserver.contract-missing').toBeTruthy();
    const c = JSON.parse(fs.readFileSync(CONTRACT, 'utf-8'));
    const schemas = (c.schemas as Array<{ schemaName: string; adrReference: string }>).map(s => s.schemaName);
    expect(schemas).toEqual(expect.arrayContaining(['intel', 'ai', 'style', 'timeline']));
    for (const s of c.schemas) expect(s.adrReference).toBe('ADR-0010');
    expect(c.hangfire.jobRetentionDays).toBe(30);
    expect(c.hangfire.dashboardAuthRequired).toBe(true);
    expect(c.hangfire.backupCadence).toBe('daily');
  });

  test('docker-compose connection strings honour contract container,port', async () => {
    const c = JSON.parse(fs.readFileSync(CONTRACT, 'utf-8'));
    const compose = fs.readFileSync(COMPOSE, 'utf-8');
    const want = `Server=${c.containerName},${c.port}`;
    const lines = compose.split('\n').filter(l => l.includes('ConnectionStrings__SqlServer='));
    expect(lines.length, 'cinema.stack.sqlserver.no-sqlserver-connection-string').toBeGreaterThan(0);
    for (const l of lines) {
      expect(l).toContain(want);
      expect(l).toContain('TrustServerCertificate=True');
    }
  });
});
