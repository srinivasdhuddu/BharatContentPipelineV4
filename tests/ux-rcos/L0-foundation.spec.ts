import { test, expect } from "@playwright/test";
import { execSync } from "node:child_process";
import { readFileSync, readdirSync } from "node:fs";
import { createHash } from "node:crypto";
import { join } from "node:path";

/**
 * KAN-344 (RCOS-L0) Playwright gate.
 *
 * Gated on RUN_RCOS_L0=1 (Charter §8).
 *
 * Asserts:
 *   1. /forge cold-renders the brother-grade hero text.
 *   2. No console errors during initial render.
 *   3. Bundle-hash determinism: building twice produces byte-equal hashes
 *      across all emitted files in dist/rcos-client/browser.
 */

const RUN = process.env["RUN_RCOS_L0"] === "1";

test.describe("RCOS-L0 — foundation gate (KAN-344)", () => {
  test.skip(!RUN, "Set RUN_RCOS_L0=1 to enable.");

  test("forge renders hero and no console errors", async ({ page }) => {
    const errors: string[] = [];
    page.on("console", (msg) => {
      if (msg.type() === "error") {
        errors.push(msg.text());
      }
    });

    const t0 = Date.now();
    await page.goto("/forge", { waitUntil: "networkidle" });

    const hero = page.getByTestId("rcos-hero");
    await expect(hero).toBeVisible();
    await expect(hero).toContainText("Real Cinema OS");
    await expect(hero).toContainText("forge a frame");

    const surface = page.locator('[data-rcos-surface="forge"]');
    await expect(surface).toHaveAttribute(
      "data-rcos-trace",
      "cinema.rcos.ux.forge.hero"
    );

    const elapsed = Date.now() - t0;
    expect(
      elapsed,
      `cold /forge render must be under 5000ms, got ${elapsed}ms`
    ).toBeLessThan(5_000);

    expect(errors, "no console errors").toEqual([]);
  });

  test("bundle hash is deterministic across two builds", async () => {
    test.setTimeout(180_000);

    const clientRoot = join(__dirname, "..", "..", "src", "rcos-client");
    const distBrowser = join(clientRoot, "dist", "rcos-client", "browser");

    const build = (): Map<string, string> => {
      execSync("npm run build:prod", {
        cwd: clientRoot,
        stdio: "inherit",
        env: { ...process.env, CI: "1" }
      });
      const out = new Map<string, string>();
      for (const name of readdirSync(distBrowser)) {
        const bytes = readFileSync(join(distBrowser, name));
        const sha = createHash("sha256").update(bytes).digest("hex");
        out.set(name, sha);
      }
      return out;
    };

    const a = build();
    const b = build();

    expect(b.size, "same file count").toBe(a.size);
    for (const [name, hash] of a) {
      expect(
        b.get(name),
        `bundle file ${name} must be byte-equal across builds`
      ).toBe(hash);
    }
  });
});
