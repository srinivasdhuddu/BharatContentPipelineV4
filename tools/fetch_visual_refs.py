#!/usr/bin/env python
"""
Pull metadata + auto-captions + thumbnails for the brother-supplied visual
reference set so we can do real cinema-meaning analysis instead of guessing
from URLs alone.

No video download (network-friendly, fast). Writes one folder per video into
docs/visual-identity-reference-board/_raw/<id>/ containing:
  - info.json         (yt-dlp metadata: title, channel, duration, tags, description)
  - thumbnail.jpg     (cover image)
  - subs.<lang>.vtt   (auto-captions if available)
Then writes a single docs/visual-identity-reference-board/_raw/index.json that
the summarizer can read.
"""
from __future__ import annotations

import io
import json
import os
import sys
import traceback
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor, as_completed

# Force UTF-8 stdout so YouTube titles with emojis / non-Latin script don't
# blow up the Windows cp1252 console (titles can carry 🪱, devanagari, etc).
try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")  # type: ignore[attr-defined]
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")  # type: ignore[attr-defined]
except Exception:
    pass

import yt_dlp  # type: ignore

URLS = [
    "https://youtu.be/jD7T3bAtvxw",  # primary
    "https://youtu.be/qB2v7eGMdL0",  # refer-1
    "https://youtu.be/9ocv5n54Spk",
    "https://youtu.be/fGpNONggKoA",
    "https://youtu.be/b1IoOAHVKd4",
    "https://youtu.be/NsFZK531wNg",
    "https://youtu.be/eCy_BxWtCNc",
    "https://youtu.be/6ydn-_RTs3g",
    "https://youtu.be/mIUFgSsY_v0",
    "https://youtu.be/nx9SwgZa9PQ",
    "https://youtu.be/4NkNrGwqsiE",
    "https://youtu.be/QOUZbqTizhU",
    "https://youtu.be/dDuEtCC7A5I",
    "https://youtu.be/wgPWLQ3Wzdc",
]

OUT_ROOT = Path("docs/visual-identity-reference-board/_raw")
OUT_ROOT.mkdir(parents=True, exist_ok=True)


def fetch_one(url: str) -> dict:
    vid = url.rsplit("/", 1)[-1]
    out = OUT_ROOT / vid
    out.mkdir(parents=True, exist_ok=True)

    opts = {
        "skip_download": True,
        "writeinfojson": True,
        "writethumbnail": True,
        "writeautomaticsub": True,
        "writesubtitles": True,
        "subtitleslangs": ["en", "en-US", "en-IN", "en.*"],
        "subtitlesformat": "vtt",
        "convertsubtitles": "vtt",
        "outtmpl": str(out / "%(id)s.%(ext)s"),
        "quiet": True,
        "no_warnings": True,
        "ignoreerrors": True,
    }
    try:
        with yt_dlp.YoutubeDL(opts) as ydl:
            info = ydl.extract_info(url, download=True)
        if info is None:
            return {"id": vid, "url": url, "ok": False, "error": "extract returned None"}

        # collect transcript text if present
        transcript = ""
        for sub_file in sorted(out.glob(f"{info.get('id', vid)}*.vtt")):
            try:
                raw = sub_file.read_text(encoding="utf-8", errors="ignore")
                # strip VTT cue numbers + timestamps
                lines = []
                for line in raw.splitlines():
                    s = line.strip()
                    if not s or s == "WEBVTT" or "-->" in s or s.startswith("Kind:") or s.startswith("Language:"):
                        continue
                    if s.isdigit():
                        continue
                    lines.append(s)
                transcript = "\n".join(lines)
                break
            except Exception:
                pass

        summary = {
            "id": info.get("id", vid),
            "url": url,
            "title": info.get("title"),
            "uploader": info.get("uploader") or info.get("channel"),
            "channel": info.get("channel"),
            "duration": info.get("duration"),
            "view_count": info.get("view_count"),
            "upload_date": info.get("upload_date"),
            "tags": info.get("tags") or [],
            "categories": info.get("categories") or [],
            "description": (info.get("description") or "")[:4000],
            "transcript_chars": len(transcript),
            "transcript_excerpt": transcript[:4000],
            "ok": True,
        }
        (out / "summary.json").write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")
        return summary
    except Exception as ex:
        return {
            "id": vid,
            "url": url,
            "ok": False,
            "error": f"{type(ex).__name__}: {ex}",
            "traceback": traceback.format_exc(limit=2),
        }


def main() -> int:
    results: list[dict] = []
    with ThreadPoolExecutor(max_workers=6) as pool:
        futures = {pool.submit(fetch_one, u): u for u in URLS}
        for fut in as_completed(futures):
            r = fut.result()
            results.append(r)
            tag = "OK " if r.get("ok") else "FAIL"
            print(f"[{tag}] {r.get('id'):<11}  {r.get('title') or r.get('error', '')[:80]}")

    results.sort(key=lambda r: URLS.index(r["url"]))
    (OUT_ROOT / "index.json").write_text(
        json.dumps(results, indent=2, ensure_ascii=False), encoding="utf-8"
    )
    ok = sum(1 for r in results if r.get("ok"))
    print(f"\nDone: {ok}/{len(results)} ok. Wrote {OUT_ROOT / 'index.json'}")
    return 0 if ok == len(results) else 1


if __name__ == "__main__":
    sys.exit(main())
