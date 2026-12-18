"""Block commits that change the project without leaving a record (agent-collaboration.md §6).

A commit that touches anything outside docs/ must, in the same commit, add a row to the
matching execution record, and that row must name the harness and the model:

  subject S<NN>: ...   -> docs/slices/S<NN>-*/tasks.md      ("执行记录" table)
  subject SP<NN>: ...  -> docs/spikes/results/SP<NN>-*.md or docs/handover/worklog.md
  anything else        -> docs/handover/worklog.md

Row format (8 columns, harness = column 4, model = column 5):
  | 2026-12-17 | <任务或ID> | <内容或角色> | <角色> | <harness> | <模型> | <结果或提交> | <备注> |

Docs-only commits and merge commits are exempt.
Usage: python3 scripts/check_records.py --staged <commit-msg-file>
       python3 scripts/check_records.py --range <base>..<head>
"""
from __future__ import annotations

import re
import subprocess
import sys

if hasattr(sys.stdout, "reconfigure"):  # Windows consoles default to a legacy code page
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")

ROW = re.compile(r"^\+\|\s*\d{4}-\d{2}-\d{2}")


def git(*args: str) -> str:
    return subprocess.run(["git", *args], capture_output=True, text=True, encoding="utf-8", check=True).stdout


def record_targets(subject: str) -> list[re.Pattern]:
    m = re.match(r"^S(\d{2,3})\b", subject)
    if m:
        return [re.compile(rf"^docs/slices/S{m.group(1)}-[^/]+/tasks\.md$")]
    m = re.match(r"^SP(\d{2})\b", subject)
    if m:
        return [re.compile(rf"^docs/spikes/results/SP{m.group(1)}-[^/]+\.md$"), re.compile(r"^docs/handover/worklog\.md$")]
    return [re.compile(r"^docs/handover/worklog\.md$")]


def added_rows(diff: str) -> dict[str, list[str]]:
    """Map file -> added table rows that start with a date."""
    out: dict[str, list[str]] = {}
    current = None
    for line in diff.splitlines():
        if line.startswith("+++ "):
            current = line[6:] if line.startswith("+++ b/") else None
        elif current and ROW.match(line):
            out.setdefault(current, []).append(line[1:])
    return out


def check(subject: str, files: list[str], diff: str, label: str) -> list[str]:
    if subject.startswith("Merge"):
        return []
    substantive = [f for f in files if not f.startswith("docs/")]
    if not substantive:
        return []
    targets = record_targets(subject)
    rows = [r for f, rs in added_rows(diff).items() if any(t.match(f) for t in targets) for r in rs]
    if not rows:
        want = " 或 ".join(t.pattern.strip("^$").replace("[^/]+", "*").replace("\\", "") for t in targets)
        return [f"{label}: 改动了 {substantive[0]} 等 {len(substantive)} 个文件，但没有在 {want} 新增执行记录行"]
    errors = []
    for r in rows:
        cells = [c.strip() for c in r.strip().strip("|").split("|")]
        if len(cells) < 8:
            errors.append(f"{label}: 执行记录行应有 8 列：{r.strip()}")
        elif cells[4] in ("", "-") or cells[5] in ("", "-"):
            errors.append(f"{label}: 执行记录行必须写明 harness 和模型（第 5、6 列）：{r.strip()}")
    return errors


def main() -> int:
    errors: list[str] = []
    if len(sys.argv) == 3 and sys.argv[1] == "--staged":
        msg = open(sys.argv[2], encoding="utf-8").read()
        subject = next((l for l in msg.splitlines() if l.strip() and not l.startswith("#")), "")
        files = git("diff", "--cached", "--name-only").split()
        errors = check(subject, files, git("diff", "--cached", "--unified=0"), "commit")
    elif len(sys.argv) == 3 and sys.argv[1] == "--range":
        for sha in git("rev-list", "--no-merges", sys.argv[2]).split():
            subject = git("log", "-1", "--format=%s", sha).strip()
            files = git("show", "--format=", "--name-only", sha).split()
            errors += check(subject, files, git("show", "--format=", "--unified=0", sha), sha[:8])
    else:
        print(__doc__)
        return 2
    for e in errors:
        print(f"ERROR {e}", file=sys.stderr)
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
