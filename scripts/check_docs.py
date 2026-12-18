"""Check documentation conventions (docs/conventions/documentation.md).

- Every doc under docs/ (except templates/ and archive/) starts with a title and a
  header line containing 状态 and 更新 YYYY-MM-DD.
- File names are kebab-case (README.md, CHANGELOG.md, PROJECT_SPEC.md excepted).
- Relative links in all tracked Markdown files resolve.
Usage: python3 scripts/check_docs.py
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

if hasattr(sys.stdout, "reconfigure"):  # Windows consoles default to a legacy code page
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")

ROOT = Path(__file__).resolve().parent.parent
SKIP_DIRS = {".git", "node_modules", "artifacts", "Library", "Temp", ".venv", "assets-local", "recordings"}
UPPER_OK = {"README.md", "README.en.md", "CHANGELOG.md", "PROJECT_SPEC.md", "AGENTS.md", "CLAUDE.md",
            "CONTRIBUTING.md", "THIRD_PARTY.md", "LICENSE", "NOTICE"}
KEBAB = re.compile(r"^[a-z0-9]+(-[a-z0-9]+)*(\.[a-z0-9]+)*\.md$")
HEADER = re.compile(r"^>\s*状态：.+更新：\d{4}-\d{2}-\d{2}")
LINK = re.compile(r"\[[^\]]*\]\(([^)\s]+)\)")


def md_files() -> list[Path]:
    def skipped(p: Path) -> bool:
        parts = p.relative_to(ROOT).parts
        return bool(SKIP_DIRS & set(parts)) or parts[:2] == (".claude", "worktrees")  # session worktrees
    return [p for p in ROOT.rglob("*.md") if not skipped(p)]


def main() -> int:
    errors: list[str] = []
    for p in md_files():
        rel = p.relative_to(ROOT)
        text = p.read_text(encoding="utf-8")
        in_docs = rel.parts[0] == "docs" and not {"templates", "archive"} & set(rel.parts)
        if in_docs and p.name not in UPPER_OK and not KEBAB.match(p.name):
            errors.append(f"{rel}: file name must be kebab-case")
        if in_docs and p.name != "README.md":
            head = [l for l in text.splitlines()[:6] if l.strip()]
            if len(head) < 2 or not head[0].startswith("# ") or not any(HEADER.match(l) for l in head[1:]):
                errors.append(f"{rel}: missing title + '> 状态：… · 更新：YYYY-MM-DD' header")
        stripped = re.sub(r"```.*?```", "", text, flags=re.S)
        for target in LINK.findall(stripped):
            if re.match(r"^(https?:|mailto:|#)", target):
                continue
            path = target.split("#", 1)[0]
            if path and not (p.parent / path).exists():
                errors.append(f"{rel}: broken link -> {target}")
    for e in errors:
        print(f"ERROR {e}")
    print(f"check_docs: {len(md_files())} file(s), {len(errors)} error(s)")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
