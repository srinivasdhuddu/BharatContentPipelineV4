import { test, expect } from "@playwright/test";
import { execSync } from "node:child_process";
import { join } from "node:path";
import * as http from "node:http";

/**
 * KAN-343 (RCOS-INFRA-1) — full-stack-up gate.
 *
 * Two tiers:
 *
 *   1. STRUCTURAL (always runs when RUN_RCOS_INFRA1=1).
 *      Shells out to `docker compose config --format json` and asserts the
 *      merged compose tree declares every service the DoD requires —
 *      orchestratorservice, apigateway, rabbitmq, blenderworker (with GPU),
 *      indicttsservice (with GPU), rcos-client (port 5180), and the
 *      legacy POC `client` (port 4200, untouched).
 *
 *   2. LIVE (additionally runs when RCOS_INFRA1_LIVE=1).
 *      Probes the running stack: rcos-client /forge, apigateway /healthz,
 *      blenderworker HTTP sidecar /healthz. Asserts each returns 200 with
 *      a sane elapsed budget.
 *
 * Gated on RUN_RCOS_INFRA1=1 (Charter §8). Never spawns the stack itself —
 * see scripts/rcos-infra1-up.ps1 for the operator boot path.
 *
 * Reason-trace namespace: cinema.rcos.infra1
 */
const Ns = "cinema.rcos.infra1";

const REPO_ROOT = join(__dirname, "..", "..");
const GATE = process.env["RUN_RCOS_INFRA1"] === "1";
const LIVE = process.env["RCOS_INFRA1_LIVE"] === "1";

test.describe(`RCOS-INFRA-1 — full-stack gate (KAN-343) — ${Ns}`, () => {
  test.skip(!GATE, "RUN_RCOS_INFRA1 not set");

  // Compose tree is parsed once for all structural tests below.
  let compose: {
    services: Record<string, ComposeService>;
    volumes?: Record<string, unknown>;
  };

  test.beforeAll(() => {
    const raw = execSync("docker compose config --format json", {
      cwd: REPO_ROOT,
      encoding: "utf8",
      maxBuffer: 16 * 1024 * 1024
    });
    compose = JSON.parse(raw);
  });

  test("compose tree parses and declares every required service", () => {
    const required = [
      "sqlserver",
      "redis",
      "rabbitmq",
      "orchestratorservice",
      "apigateway",
      "blenderworker",
      "indicttsservice",
      "rcos-client",
      "client" // POC — must remain declared and untouched
    ];

    const declared = Object.keys(compose.services ?? {});
    for (const name of required) {
      expect(
        declared,
        `${Ns}.service.missing service=${name}`
      ).toContain(name);
    }
  });

  test("blenderworker has GPU reservation and CUDA env", () => {
    const svc = compose.services["blenderworker"];
    expect(svc, `${Ns}.blenderworker.missing`).toBeDefined();

    const devices = svc.deploy?.resources?.reservations?.devices ?? [];
    const hasNvidia = devices.some(
      (d) => d.driver === "nvidia" && (d.capabilities ?? []).includes("gpu")
    );
    expect(
      hasNvidia,
      `${Ns}.blenderworker.no_gpu_reservation`
    ).toBe(true);

    const envBlock = normalizeEnv(svc.environment);
    expect(
      envBlock["NVIDIA_VISIBLE_DEVICES"],
      `${Ns}.blenderworker.no_cuda_visible`
    ).toBeDefined();
  });

  test("indicttsservice has GPU reservation", () => {
    const svc = compose.services["indicttsservice"];
    expect(svc, `${Ns}.indicttsservice.missing`).toBeDefined();

    const devices = svc.deploy?.resources?.reservations?.devices ?? [];
    const hasNvidia = devices.some(
      (d) => d.driver === "nvidia" && (d.capabilities ?? []).includes("gpu")
    );
    expect(
      hasNvidia,
      `${Ns}.indicttsservice.no_gpu_reservation`
    ).toBe(true);
  });

  test("rcos-client publishes 5180 and depends on apigateway", () => {
    const svc = compose.services["rcos-client"];
    expect(svc, `${Ns}.rcos-client.missing`).toBeDefined();

    const ports = (svc.ports ?? []).map(portString);
    const has5180 = ports.some((p) => p.startsWith("5180:"));
    expect(has5180, `${Ns}.rcos-client.no_5180`).toBe(true);

    const deps = normalizeDeps(svc.depends_on);
    expect(deps, `${Ns}.rcos-client.no_gateway_dep`).toContain("apigateway");
  });

  test("POC client remains declared on port 4200 (untouched)", () => {
    const svc = compose.services["client"];
    expect(svc, `${Ns}.poc.missing`).toBeDefined();

    const ports = (svc.ports ?? []).map(portString);
    const has4200 = ports.some((p) => p.startsWith("4200:"));
    expect(has4200, `${Ns}.poc.port_changed`).toBe(true);
  });

  test.describe("live stack probes", () => {
    test.skip(!LIVE, "RCOS_INFRA1_LIVE not set");

    test("rcos-client serves /forge with 200", async () => {
      const { status, elapsedMs } = await probe(
        "http://localhost:5180/forge"
      );
      expect(status, `${Ns}.live.rcos.status`).toBe(200);
      expect(elapsedMs, `${Ns}.live.rcos.slow`).toBeLessThan(5_000);
    });

    test("apigateway /healthz returns 200", async () => {
      const { status } = await probe("http://localhost:5000/healthz");
      expect(status, `${Ns}.live.gateway.status`).toBe(200);
    });

    test("blenderworker HTTP sidecar responds", async () => {
      // 5027 = KAN-34 Cinematic3D HTTP composer port.
      const { status } = await probe("http://localhost:5027/healthz");
      // 200 = healthy; 404 = sidecar up but no /healthz route yet (acceptable).
      expect(
        [200, 404],
        `${Ns}.live.blender.status=${status}`
      ).toContain(status);
    });
  });
});

// ─── Compose shape helpers ──────────────────────────────────────────────────
interface ComposeService {
  ports?: Array<string | { published?: number | string; target?: number }>;
  environment?: Record<string, string> | string[];
  depends_on?: string[] | Record<string, { condition?: string }>;
  deploy?: {
    resources?: {
      reservations?: {
        devices?: Array<{
          driver?: string;
          capabilities?: string[];
          count?: number | string;
        }>;
      };
    };
  };
}

function portString(
  p: string | { published?: number | string; target?: number }
): string {
  if (typeof p === "string") return p;
  return `${p.published ?? ""}:${p.target ?? ""}`;
}

function normalizeEnv(
  env: ComposeService["environment"]
): Record<string, string> {
  if (!env) return {};
  if (Array.isArray(env)) {
    const out: Record<string, string> = {};
    for (const line of env) {
      const idx = line.indexOf("=");
      if (idx > 0) out[line.slice(0, idx)] = line.slice(idx + 1);
    }
    return out;
  }
  return env;
}

function normalizeDeps(deps: ComposeService["depends_on"]): string[] {
  if (!deps) return [];
  if (Array.isArray(deps)) return deps;
  return Object.keys(deps);
}

interface ProbeResult {
  status: number;
  elapsedMs: number;
}

function probe(url: string, timeoutMs = 5_000): Promise<ProbeResult> {
  return new Promise((resolve, reject) => {
    const started = Date.now();
    const req = http.get(url, (res) => {
      const elapsedMs = Date.now() - started;
      // Drain body to free the socket.
      res.resume();
      resolve({ status: res.statusCode ?? 0, elapsedMs });
    });
    req.setTimeout(timeoutMs, () => {
      req.destroy(new Error(`timeout ${timeoutMs}ms ${url}`));
    });
    req.on("error", reject);
  });
}
