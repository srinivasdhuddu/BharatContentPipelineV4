import { defineConfig } from "@playwright/test";

/**
 * KAN-343 (RCOS-INFRA-1) integration gate.
 *
 * Distinct from the L0 ux-rcos config (KAN-344) and the legacy ux-audit
 * config (POC). Gated on RUN_RCOS_INFRA1=1 (Charter §8).
 *
 * No webServer block — these tests inspect docker-compose declarations
 * (structural assertions) and, if RCOS_INFRA1_LIVE=1, additionally
 * probe an already-running stack. They never spawn one.
 */
export default defineConfig({
  testDir: ".",
  fullyParallel: false,
  retries: 0,
  reporter: [["list"]],
  timeout: 60_000,
  use: {
    trace: "retain-on-failure"
  },
  projects: [
    {
      name: "rcos-infra1",
      use: {}
    }
  ]
});
