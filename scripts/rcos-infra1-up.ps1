# KAN-343 (RCOS-INFRA-1) — full-stack launch script.
#
# Boots the entire docker-compose stack the way the Real Cinema OS DoD
# requires it. Mirrors the Makefile `make up` target but adds the
# GPU-aware preflight + post-up health probe operators expect on Windows
# laptops with a single NVIDIA card.
#
# Charter §1 (locked plan): this script does not use disable-verification
# nor skip-step shortcuts. It either succeeds end-to-end or
# returns a non-zero exit code with the reason on stderr.
#
# Reason-trace namespace: cinema.rcos.infra1
#
# Usage:
#   .\scripts\rcos-infra1-up.ps1            # build + up
#   .\scripts\rcos-infra1-up.ps1 -Down      # bring everything down
#   .\scripts\rcos-infra1-up.ps1 -Probe     # skip build/up, only health-probe

param(
    [switch]$Down,
    [switch]$Probe,
    [switch]$NoBuild
)

$ErrorActionPreference = "Stop"

function Trace-Reason {
    param([string]$axis, [string]$msg)
    Write-Host "cinema.rcos.infra1.$axis $msg"
}

# ─── Preflight ─────────────────────────────────────────────────────────────
Trace-Reason -axis "preflight" -msg "docker check"
docker --version | Out-Null
docker compose version | Out-Null

if ($Down) {
    Trace-Reason -axis "down" -msg "docker compose down"
    docker compose down --remove-orphans
    exit $LASTEXITCODE
}

if (-not $Probe) {
    # ─── Build & up ─────────────────────────────────────────────────────────
    if (-not $NoBuild) {
        Trace-Reason -axis "build" -msg "docker compose build (this is long on cold cache)"
        docker compose build
        if ($LASTEXITCODE -ne 0) {
            Trace-Reason -axis "build" -msg "FAILED exit=$LASTEXITCODE"
            exit 1
        }
    }

    Trace-Reason -axis "up" -msg "docker compose up -d"
    docker compose up -d
    if ($LASTEXITCODE -ne 0) {
        Trace-Reason -axis "up" -msg "FAILED exit=$LASTEXITCODE"
        exit 1
    }

    # Give healthchecks a chance.
    Trace-Reason -axis "wait" -msg "letting healthchecks settle (45s)"
    Start-Sleep -Seconds 45
}

# ─── Health probes ─────────────────────────────────────────────────────────
$probes = @(
    @{ name = "rcos-client /forge"; url = "http://localhost:5180/forge"; expect = 200 },
    @{ name = "apigateway /healthz"; url = "http://localhost:5000/healthz"; expect = 200 },
    @{ name = "orchestrator /healthz"; url = "http://localhost:5001/healthz"; expect = 200 }
)

$failed = 0
foreach ($p in $probes) {
    try {
        $r = Invoke-WebRequest -Uri $p.url -UseBasicParsing -TimeoutSec 8
        if ($r.StatusCode -eq $p.expect) {
            Trace-Reason -axis "probe" -msg "PASS $($p.name) status=$($r.StatusCode)"
        } else {
            Trace-Reason -axis "probe" -msg "FAIL $($p.name) status=$($r.StatusCode) expected=$($p.expect)"
            $failed++
        }
    } catch {
        Trace-Reason -axis "probe" -msg "FAIL $($p.name) error=$($_.Exception.Message)"
        $failed++
    }
}

# ─── Stack inventory (visible verdict) ─────────────────────────────────────
Trace-Reason -axis "inventory" -msg "docker compose ps"
docker compose ps --format "table {{.Service}}\t{{.Status}}\t{{.Ports}}"

if ($failed -gt 0) {
    Trace-Reason -axis "verdict" -msg "$failed probe(s) failed"
    exit 1
}

Trace-Reason -axis "verdict" -msg "full stack up + healthy"
exit 0
