"""Extract .docx → .extracted.txt using stdlib only.

Matches the format of existing src/ResearchForInnovation5.1.extracted.txt
(plain text, one paragraph per line, table cells separated by newlines).
"""
import sys
import zipfile
import xml.etree.ElementTree as ET
from pathlib import Path

NS = {"w": "http://schemas.openxmlformats.org/wordprocessingml/2006/main"}


def extract_text(docx_path: Path) -> str:
    with zipfile.ZipFile(docx_path) as z:
        with z.open("word/document.xml") as f:
            tree = ET.parse(f)
    root = tree.getroot()
    out: list[str] = []
    for para in root.iter(f"{{{NS['w']}}}p"):
        runs = [t.text or "" for t in para.iter(f"{{{NS['w']}}}t")]
        line = "".join(runs).strip()
        out.append(line)
    return "\n".join(out)


def main() -> int:
    targets = [Path(p) for p in sys.argv[1:]]
    for src in targets:
        if not src.exists():
            print(f"MISSING: {src}", file=sys.stderr)
            return 2
        dst = src.with_suffix(".extracted.txt")
        text = extract_text(src)
        dst.write_text(text, encoding="utf-8")
        print(f"OK {src.name} -> {dst.name} ({len(text)} chars)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
