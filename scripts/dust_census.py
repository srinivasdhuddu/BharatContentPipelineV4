#!/usr/bin/env python3
"""One-shot calibrator mirroring UniversalDustAuditCensus C# logic."""
import os, sys

TOKENS = ["krishna","arjuna","kurukshetra","mahabharata","bhagavad","rama","sita"]
ALLOWED_TAGS = ["AIM-REF:","FORBIDDEN-LITERAL-ALLOWED:","QUARANTINE-PILOT:"]
STORY_NS_PREFIXES = [
    "src/sharedlibrary/intelligence/asset/v1/stories/mahabharata/",
    "src/sharedlibrary/intelligence/movie/v1/live/composition/stories/mahabharata/",
    "src/sharedlibrary/intelligence/pcdu/v1/stories/mahabharata/",
    "src/sharedlibrary/intelligence/penv/v1/stories/mahabharata/",
    "src/sharedlibrary/intelligence/pilotstory/v1/stories/mahabharata/",
    "src/sharedlibrary/intelligence/seed/stories/mahabharata/",
    "src/sharedlibrary/intelligence/worldsynthesis/v1/stories/mahabharata/",
]

def is_letter(c):
    return ('a' <= c <= 'z') or ('A' <= c <= 'Z')

def count_whole_word(line, token):
    n, t = len(line), len(token)
    out, i = 0, 0
    low = line.lower()
    while True:
        idx = low.find(token, i)
        if idx < 0: return out
        end = idx + t
        left_ok = idx == 0 or not is_letter(line[idx-1])
        right_ok = end == n or not is_letter(line[end])
        if left_ok and right_ok: out += 1
        i = idx + 1

per = {}
src = os.path.join(os.path.dirname(__file__), "..", "src")
src = os.path.abspath(src)
for root, dirs, files in os.walk(src):
    dirs[:] = [d for d in dirs if d.lower() not in ("bin","obj")]
    for f in files:
        if not f.endswith(".cs"): continue
        path = os.path.join(root, f)
        try:
            with open(path, "r", encoding="utf-8", errors="replace") as fh:
                lines = fh.read().splitlines()
        except Exception: continue
        cnt = 0
        for line in lines:
            if any(tag in line for tag in ALLOWED_TAGS): continue
            for tok in TOKENS:
                cnt += count_whole_word(line, tok)
        if cnt > 0:
            rel = os.path.relpath(path, os.path.abspath(os.path.join(src, ".."))).replace("\\","/")
            if any(rel.lower().startswith(p) for p in STORY_NS_PREFIXES):
                continue
            per[rel] = cnt

total = sum(per.values())
print(f"TOTAL: {total}  FILES: {len(per)}")
for k in sorted(per.keys(), key=str.lower):
    print(f'            KV("{k}", {per[k]:>3}),')
