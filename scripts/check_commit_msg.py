"""Reject commit messages that credit an AI agent (AGENTS.md rule 10).

Used by .githooks/commit-msg locally and by CI for every commit in a PR.
Usage: python3 scripts/check_commit_msg.py <message-file>
       python3 scripts/check_commit_msg.py --range <base>..<head>
"""
from __future__ import annotations

import re
import subprocess
import sys

if hasattr(sys.stdout, "reconfigure"):  # Windows consoles default to a legacy code page
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")

BANNED = re.compile(
    r"(co-authored-by:.*(claude|anthropic|copilot|codex|openai|cursor|gemini|\bai\b|bot)"
    r"|generated with \[?claude|🤖 generated|noreply@anthropic\.com)",
    re.IGNORECASE,
)
SUBJECT = re.compile(r"^(SP\d{2}|S\d{2,3}|ADR-\d{4}|DOC|PLT|CFG|FIX|Merge)\b")


def check(message: str, label: str) -> list[str]:
    errors = []
    lines = [l for l in message.splitlines() if not l.startswith("#")]
    subject = lines[0] if lines else ""
    if not SUBJECT.match(subject):
        errors.append(f"{label}: subject must start with an ID (S01, SP03, ADR-0002, DOC, PLT, CFG, FIX): {subject!r}")
    for line in lines:
        if BANNED.search(line):
            errors.append(f"{label}: agent attribution is not allowed: {line.strip()!r}")
    return errors


def main() -> int:
    if len(sys.argv) == 3 and sys.argv[1] == "--range":
        shas = subprocess.run(["git", "rev-list", sys.argv[2]], capture_output=True, text=True, encoding="utf-8", check=True).stdout.split()
        errors = []
        for sha in shas:
            msg = subprocess.run(["git", "log", "-1", "--format=%B", sha], capture_output=True, text=True, encoding="utf-8", check=True).stdout
            who = subprocess.run(["git", "log", "-1", "--format=%an <%ae>%n%cn <%ce>", sha], capture_output=True, text=True, encoding="utf-8", check=True).stdout
            errors += check(msg, sha[:8])
            if re.search(r"claude|anthropic|copilot|codex", who, re.IGNORECASE):
                errors.append(f"{sha[:8]}: author/committer must be a human identity: {who.strip()!r}")
    else:
        errors = check(open(sys.argv[1], encoding="utf-8").read(), "commit")
    for e in errors:
        print(f"ERROR {e}", file=sys.stderr)
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
