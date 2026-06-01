import { defineConfig, devices } from "@playwright/test";

/**
 * Playwright config for rcos-client L0 gate.
 * Runs only when RUN_RCOS_L0=1 — matches Charter §8 (env-gated phase tests).
 */
export default defineConfig({
  testDir: "../../tests/ux-rcos",
  fullyParallel: false,
  forbidOnly: !!process.env["CI"],
  retries: 0,
  reporter: [["list"], ["html", { open: "never" }]],
  use: {
    baseURL: process.env["RCOS_BASE_URL"] ?? "http://localhost:5180",
    trace: "retain-on-failure",
    headless: true
  },
  webServer: process.env["RCOS_SKIP_SERVER"]
    ? undefined
    : {
        command: "npm run start -- --port 5180",
        url: "http://localhost:5180",
        reuseExistingServer: !process.env["CI"],
        timeout: 60_000
      },
  projects: [
    {
      name: "chromium",
      use: { ...devices["Desktop Chrome"] }
    }
  ]
});
