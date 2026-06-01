# 04 — Cloud GPU Guardrails (4-Layer Defense)

> **Status:** LOCKED 2026-05-21.
> **Why:** every minute a rented A100 box runs costs ~₹2.40. Every forgotten weekend ≈ ₹10,000.
> The guardrails below are **mandatory**, not optional, before any Lane 2 or Lane 3 work.

---

## Layer 1 — Vendor-side idle stop

**RunPod (preferred):** built-in *"Stop pod after X minutes idle"* — set to **10 min @ <5% GPU util**. Configure at pod creation. Never edit after.

**Lambda Labs:** no native idle-stop → script-only (Layer 2 mandatory).

**Vast.ai:** scheduled stop / max-duration only → script-only.

---

## Layer 2 — On-pod systemd watchdog (always installed)

Runs on every rented box regardless of vendor:

```bash
#!/bin/bash
# /usr/local/bin/idle-watchdog.sh
IDLE_THRESHOLD_MIN=10
idle_count=0
while true; do
  util=$(nvidia-smi --query-gpu=utilization.gpu --format=csv,noheader,nounits | head -1)
  if [ "$util" -lt 5 ]; then
    idle_count=$((idle_count + 1))
    if [ $idle_count -ge $IDLE_THRESHOLD_MIN ]; then
      logger "idle-watchdog: ${IDLE_THRESHOLD_MIN}min idle, shutting down"
      sudo shutdown -h now
    fi
  else
    idle_count=0
  fi
  sleep 60
done
```

Started via systemd unit on boot. Logs to `/var/log/idle-watchdog.log`.

---

## Layer 3 — Local-PC hourly kill switch

A Windows Task Scheduler task on brother's PC that hits the vendor API every hour and force-stops any pod older than **12 hours** without an explicit `KEEP_ALIVE=true` tag.

RunPod example:
```bash
curl -X POST https://api.runpod.io/graphql \
  -H "Authorization: Bearer $RUNPOD_API_KEY" \
  -d '{"query":"mutation { podStop(input: {podId: \"...\"}) { id } }"}'
```

Catches the case where Layer 1 + Layer 2 both fail (rare but real — driver hung, watchdog crashed, etc.).

---

## Layer 4 — Spend alert (warning only, not a stop)

- RunPod: spend alert at $5/day (POC), $15/day (production sprints).
- Lambda / Vast: equivalent billing alerts.
- Azure cost management: alert at ₹3K/month.

**Treat as warning, not safeguard.** It emails. It does not stop spend.

---

## Per-job cap (Charter Rule + Law 18 alignment)

Every paid job declares a `max_cost_inr` budget up front. The orchestration script:
- estimates job cost before submit
- refuses to submit if estimate > cap
- writes a `cost_ceiling.json` next to outputs
- if actual exceeds cap at runtime → kill job, log incident

---

## Pre-flight checklist (before ANY Lane 2/3 session)

```
☐ MinIO bucket structure exists
☐ rclone tested LOCAL ↔ MinIO AND POD ↔ MinIO
☐ RunPod persistent volume created (avoids re-upload waste)
☐ RunPod template baked (Blender 5.1 + Python 3.12 + CUDA 12.4 + watchdog pre-installed)
☐ Vendor idle-stop set to 10 min
☐ Spend alert configured
☐ Local kill-switch cron / Task Scheduler active
☐ Per-job cost cap declared in run config
☐ 3-minute smoke render test (~₹15) before full session
```

No checkbox skipped. Charter Rule 1.

---

## Forbidden actions (Charter Rule 3 alignment)

- ❌ `--force`, `--no-verify`, any shortcut flag
- ❌ disabling watchdog "just for this session"
- ❌ raising idle-stop beyond 10 min
- ❌ keeping pods running "to save startup time"
- ❌ leaving 24/7 reserved instances on without revenue justification

---

## Locked. Amendments only via `04a_*.md`.
