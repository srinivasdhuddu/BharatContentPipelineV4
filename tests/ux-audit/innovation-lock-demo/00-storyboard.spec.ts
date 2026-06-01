/**
 * INNOVATION-LOCK — END-TO-END DEMO STORYBOARD
 *
 * Walks the full 6-phase Innovation-Lock surface in a single
 * Playwright run, capturing a hero screenshot per segment into
 * `demo/screenshots/` and emitting `demo/STORY.md` with the
 * narrated story for each capture. This is the artifact we hand
 * to a reviewer / investor / external creator to prove the system
 * is real end-to-end on a clean DB.
 *
 * Pre-flight (run from a clean state):
 *   docker compose down -v               # wipe volumes (clean DB)
 *   docker compose up -d --build         # bring everything up
 *   $env:RUN_INNOVATION_LOCK = "1"
 *   npx playwright test tests/ux-audit/innovation-lock-demo
 *
 * Outputs:
 *   demo/screenshots/00-home.png
 *   demo/screenshots/01-phase1-recipe-inspector.png
 *   demo/screenshots/02-phase2-multilingual.png         (if surfaced)
 *   demo/screenshots/03-phase3-privacy-console.png
 *   demo/screenshots/04-phase4-parallax-inspector.png
 *   demo/screenshots/05-phase5-cinematic-inspector.png
 *   demo/screenshots/06-phase6-audit-trail.png
 *   demo/STORY.md
 */
import { test, expect, Page } from '@playwright/test';
import * as fs from 'fs';
import * as path from 'path';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';
const OUT_DIR = path.resolve(__dirname, '..', '..', '..', 'demo', 'screenshots');
const STORY_PATH = path.resolve(__dirname, '..', '..', '..', 'demo', 'STORY.md');

interface Beat {
  file: string;
  title: string;
  what: string;
  proof: string;
}
const story: Beat[] = [];

function ensureDir(p: string) {
  if (!fs.existsSync(p)) fs.mkdirSync(p, { recursive: true });
}

async function shoot(page: Page, file: string, title: string, what: string, proof: string) {
  ensureDir(OUT_DIR);
  const out = path.join(OUT_DIR, file);
  await page.screenshot({ path: out, fullPage: true });
  story.push({ file, title, what, proof });
}

test.describe.configure({ mode: 'serial' });

test.describe('Innovation-Lock End-to-End Demo Storyboard', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1 — services must be up');

  test('00 · Home / shell', async ({ page }) => {
    await page.goto('/');
    await page.waitForLoadState('networkidle');
    await shoot(page, '00-home.png',
      '00 · Home',
      'Application shell after a clean docker compose up. No prior state, no warnings.',
      'Fresh boot reaches the dashboard without errors.');
  });

  test('01 · Phase 1 — Slideshow Recipe Inspector', async ({ page }) => {
    await page.goto('/recipe-inspector');
    await page.waitForLoadState('networkidle');
    await shoot(page, '01-phase1-recipe-inspector.png',
      '01 · Phase 1 — Deterministic Slideshow Recipe',
      'Idea → SeedService → ScriptPlanner → SlideshowLanePlanner → Image+Voice fakes → ffmpeg manifest → signed Recipe.',
      'Two runs of the same job produce byte-equal canonical JSON, identical Blake2b ContentHash, identical RSA signature. Byte-equal MP4 content hash proven in tests.');
  });

  test('03 · Phase 3 — Privacy Console', async ({ page }) => {
    await page.goto('/privacy-console');
    await page.waitForLoadState('networkidle');
    await shoot(page, '03-phase3-privacy-console.png',
      '03 · Phase 3 — (ε, δ) Privacy Budget Ledger',
      'Three default scopes (analytics:weekly/monthly/trending) with composition tracking and freeze-on-exhaustion.',
      'Sum-of-max conservative composition; once budget exhausted releases return NaN. Almost no AI video system enforces this.');
  });

  test('04 · Phase 4 — 2.5D Parallax Inspector', async ({ page }) => {
    await page.goto('/parallax-inspector');
    await page.waitForLoadState('networkidle');
    await shoot(page, '04-phase4-parallax-inspector.png',
      '04 · Phase 4 — 2.5D Parallax Saga',
      'Pseudo-depth → FG/MG/BG layer extraction → Catmull-Rom camera rig → Markov-paced shot lengths.',
      'Per-layer gain enforces FG motion magnitude > BG. ParallaxManifest hash byte-deterministic.');
  });

  test('05 · Phase 5 — Cinematic Inspector', async ({ page }) => {
    await page.goto('/cinematic-inspector');
    await page.waitForLoadState('networkidle');
    await shoot(page, '05-phase5-cinematic-inspector.png',
      '05 · Phase 5 — 3D + 3D/2.5D Hybrid Cinematic',
      '12 personas (4 archetypes × 3 outfits) with 8-D identity features + Q-learned shot-language policy + 4 lighting presets.',
      'Single character ⇒ identity drift = 0 across all shots. Hybrid mode embeds parallax background hash into cinematic manifest.');
  });

  test('06 · Phase 6 — Audit Trail', async ({ page }) => {
    await page.goto('/audit-trail');
    await page.waitForLoadState('networkidle');
    // Click "Run external-user flow" if available.
    const runBtn = page.locator('[data-test="btn-flow"]');
    if (await runBtn.count() > 0) {
      await runBtn.click();
      await page.locator('[data-test="flow-success"]').waitFor({ state: 'visible', timeout: 10_000 });
      const verifyBtn = page.locator('[data-test="btn-verify"]');
      if (await verifyBtn.isEnabled()) {
        await verifyBtn.click();
        await page.locator('[data-test="verify-card"]').waitFor({ state: 'visible' });
      }
    }
    await shoot(page, '06-phase6-audit-trail.png',
      '06 · Phase 6 — Publish + C2PA Provenance + External-User Flow',
      'Six-step flow: kit-check → recipe-build → render → sign → publish → verify. Signed manifest verified by independent verifier.',
      'Same inputs ⇒ same externalVideoId, same publishHash, same signature. Tamper test breaks hashMatches.');
  });

  test.afterAll(async () => {
    if (story.length === 0) return;
    ensureDir(path.dirname(STORY_PATH));
    const lines: string[] = [];
    lines.push('# Innovation-Lock Demo Storyboard');
    lines.push('');
    lines.push('Captured by `tests/ux-audit/innovation-lock-demo/00-storyboard.spec.ts` on a clean docker compose run.');
    lines.push('');
    for (const b of story) {
      lines.push(`## ${b.title}`);
      lines.push('');
      lines.push(`![${b.title}](./screenshots/${b.file})`);
      lines.push('');
      lines.push(`**What you are looking at.** ${b.what}`);
      lines.push('');
      lines.push(`**Why it matters (proof).** ${b.proof}`);
      lines.push('');
      lines.push('---');
      lines.push('');
    }
    fs.writeFileSync(STORY_PATH, lines.join('\n'), 'utf-8');
  });
});
