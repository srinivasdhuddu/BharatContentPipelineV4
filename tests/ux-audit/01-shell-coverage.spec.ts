/**
 * UX Audit — UX.AUDIT.1
 * ======================
 * Crawl the live Angular shell, capture screenshots of every reachable view,
 * and dump a JSON report listing what's on each page (links, buttons, headings).
 *
 * Goal: produce a brutally honest record of WHAT the UI exposes today vs the
 * 18+ cognitive innovations sitting unused in SharedLibrary.
 *
 * Output:
 *   - tests/ux-audit/screenshots/<route>.png
 *   - tests/ux-audit/audit-report.json
 */
import { test, expect, Page } from '@playwright/test';
import * as fs from 'fs';
import * as path from 'path';

const ROUTES = [
  '/',
  '/dashboard',
  '/jobs',
  '/jobs/new',
  '/review',
  '/lab',
  '/lab/asset-library',
  '/characters',
  '/cinematic',
  '/music-library',
  '/analytics',
];

const SCREENSHOT_DIR = path.join(process.cwd(), 'tests', 'ux-audit', 'screenshots');
const REPORT_PATH = path.join(process.cwd(), 'tests', 'ux-audit', 'audit-report.json');

interface RouteSnapshot {
  route: string;
  status: 'reachable' | 'blank' | 'error' | '404';
  title: string;
  headings: string[];
  visibleButtons: string[];
  visibleLinks: string[];
  consoleErrors: string[];
  screenshotPath: string;
}

async function snapshotRoute(page: Page, route: string): Promise<RouteSnapshot> {
  const consoleErrors: string[] = [];
  page.on('pageerror', (e) => consoleErrors.push(`pageerror: ${e.message}`));
  page.on('console', (m) => {
    if (m.type() === 'error') consoleErrors.push(`console.error: ${m.text()}`);
  });

  let status: RouteSnapshot['status'] = 'reachable';
  try {
    const resp = await page.goto(route, { waitUntil: 'networkidle', timeout: 15_000 });
    if (resp && resp.status() === 404) status = '404';
  } catch {
    status = 'error';
  }

  await page.waitForTimeout(800); // let Angular settle

  const safeName = route.replace(/[^a-z0-9]/gi, '_').replace(/^_+|_+$/g, '') || 'root';
  const screenshotPath = path.join(SCREENSHOT_DIR, `${safeName}.png`);
  fs.mkdirSync(SCREENSHOT_DIR, { recursive: true });
  await page.screenshot({ path: screenshotPath, fullPage: true });

  const title = await page.title();
  const headings = await page.$$eval('h1, h2, h3', (els) =>
    els.map((el) => (el.textContent || '').trim()).filter(Boolean),
  );
  const visibleButtons = await page.$$eval('button:visible, [role="button"]:visible', (els) =>
    els.map((el) => (el.textContent || '').trim()).filter(Boolean).slice(0, 30),
  ).catch(() => []);
  const visibleLinks = await page.$$eval('a[href]', (els) =>
    els.map((el) => `${(el.textContent || '').trim()} -> ${el.getAttribute('href')}`)
       .filter((s) => s.length > 5).slice(0, 30),
  );

  if (headings.length === 0 && visibleButtons.length === 0) status = 'blank';

  return { route, status, title, headings, visibleButtons, visibleLinks, consoleErrors, screenshotPath };
}

test.describe('UX Audit — what does the current UI actually surface?', () => {
  const snapshots: RouteSnapshot[] = [];

  for (const route of ROUTES) {
    test(`audit ${route}`, async ({ page }) => {
      const snap = await snapshotRoute(page, route);
      snapshots.push(snap);
      // Assertion is informational — we WANT this audit to succeed even on blank pages
      expect(['reachable', 'blank', '404', 'error']).toContain(snap.status);
    });
  }

  test.afterAll(async () => {
    fs.writeFileSync(REPORT_PATH, JSON.stringify({
      generatedAt: new Date().toISOString(),
      totalRoutes: snapshots.length,
      reachable: snapshots.filter((s) => s.status === 'reachable').length,
      blank: snapshots.filter((s) => s.status === 'blank').length,
      missing: snapshots.filter((s) => s.status === '404' || s.status === 'error').length,
      snapshots,
    }, null, 2));
    console.log(`\n[ux-audit] wrote ${REPORT_PATH}`);
  });
});
