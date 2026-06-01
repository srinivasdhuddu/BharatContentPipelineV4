/**
 * Operator-Watch Test Plan (KAN-31 epic) — Playwright config.
 *
 * Sibling to the root `playwright.config.ts` so we can run the
 * end-to-end render certifications with much longer timeouts and a
 * dedicated screenshot output folder per story.
 *
 * Each spec under this directory drives the live Cinema OS UX at
 * http://localhost:4200/cinema-os against the live OrchestratorService
 * at http://localhost:5000 (via the gateway). No mocks.
 */
import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: '.',
  // 5-min Cinema OS render can take several minutes wall-clock.
  // Test-level timeout covers the whole spec including waitForResponse.
  timeout: 20 * 60_000,
  retries: 0,
  use: {
    baseURL: process.env['PLAYWRIGHT_BASE_URL'] ?? 'http://localhost:4200',
    headless: true,
    screenshot: 'on',
    video: 'retain-on-failure',
    trace: 'retain-on-failure',
    viewport: { width: 1600, height: 1000 },
    // Override the per-action default (5s) so dropdown clicks etc.
    // are tolerant of cold-start lag on the Angular dev SSR.
    actionTimeout: 30_000,
    navigationTimeout: 60_000,
  },
  reporter: [
    ['list'],
    ['html', { open: 'never', outputFolder: 'playwright-report-operator-watch' }],
  ],
  outputDir: 'screenshots',
});
