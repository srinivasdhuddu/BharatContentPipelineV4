"""Quick summary view of fetched visual references."""
import json, sys, io
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8")

d = json.load(open("docs/visual-identity-reference-board/_raw/index.json", encoding="utf-8"))
print(f"{'id':<12} | {'dur':>5} | {'uploader':<32} | title")
print("-" * 120)
for r in d:
    if not r.get("ok"):
        print(f"{r['id']:<12} | FAIL  |                                  | {r.get('error','')[:80]}")
        continue
    dur = f"{r.get('duration') or 0}s"
    up = (r.get("uploader") or "?")[:32]
    title = (r.get("title") or "")[:80]
    print(f"{r['id']:<12} | {dur:>5} | {up:<32} | {title}")

print("\nTags & categories (first 6 per video):")
for r in d:
    if not r.get("ok"):
        continue
    tags = (r.get("tags") or [])[:6]
    cats = r.get("categories") or []
    print(f"  {r['id']}: cats={cats}  tags={tags}")
