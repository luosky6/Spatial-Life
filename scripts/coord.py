"""Cross-harness coordination channel made of Markdown files.

All sessions on this machine (any harness, any worktree) share one directory:
<main checkout>/.coord/ (git-ignored, found through `git rev-parse --git-common-dir`).
Rules: docs/architecture/agent-collaboration.md §3.

Files (all Markdown, also readable and appendable by hand):
  sessions.md   registry of live sessions (name, harness, model, role, branch, scope)
  claims.md     exclusive resources (unity/, headset, shared files)
  inbox/<name>.md, inbox/all.md   messages addressed to a session / everyone
  log.md        append-only record of every action above
`archive` copies log.md into docs/handover/comms/YYYY-MM.md (committed) and empties it.

Usage (python3 scripts/coord.py <command> ...):
  register  --name N --harness H --model M --role R [--scope S] [--coordinator]
  leave     --name N
  status                                   # sessions, claims, open messages
  claim     --name N --resource R [--note T]
  release   --name N --resource R
  post      --from N --to N|all --type 通知|请求|回复|占用|释放|决定 [--ref S03] [--reply-to ID] TEXT
  inbox     --name N                       # open messages for N, plus broadcasts
  done      --name N --id ID [--note T]    # mark a message handled
  note      --name N TEXT                  # log a summary of a same-harness native message
  archive                                  # move log.md into docs/handover/comms/
"""
from __future__ import annotations

import argparse
import re
import subprocess
import sys
from contextlib import contextmanager
from datetime import datetime
from pathlib import Path

if hasattr(sys.stdout, "reconfigure"):  # Windows consoles default to a legacy code page
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")

TYPES = ["通知", "请求", "回复", "占用", "释放", "决定"]


def repo_root() -> Path:
    common = subprocess.run(["git", "rev-parse", "--path-format=absolute", "--git-common-dir"],
                            capture_output=True, text=True, encoding="utf-8", check=True).stdout.strip()
    return Path(common).parent


ROOT = repo_root()
COORD = ROOT / ".coord"


def now() -> str:
    return datetime.now().astimezone().strftime("%Y-%m-%d %H:%M")


@contextmanager
def locked():
    COORD.mkdir(exist_ok=True)
    (COORD / "inbox").mkdir(exist_ok=True)
    with open(COORD / ".lock", "a+b") as fh:
        if sys.platform == "win32":
            import msvcrt
            fh.seek(0)
            while True:
                try:
                    msvcrt.locking(fh.fileno(), msvcrt.LK_LOCK, 1)  # retries for ~10 s, then raises
                    break
                except OSError:
                    continue
            try:
                yield
            finally:
                fh.seek(0)
                msvcrt.locking(fh.fileno(), msvcrt.LK_UNLCK, 1)
        else:
            import fcntl
            fcntl.flock(fh, fcntl.LOCK_EX)
            try:
                yield
            finally:
                fcntl.flock(fh, fcntl.LOCK_UN)


def read(name: str) -> str:
    p = COORD / name
    return p.read_text(encoding="utf-8") if p.exists() else ""


def write(name: str, text: str) -> None:
    (COORD / name).write_text(text, encoding="utf-8")


def append(name: str, text: str) -> None:
    with open(COORD / name, "a", encoding="utf-8") as fh:
        fh.write(text)


def log(line: str) -> None:
    if not (COORD / "log.md").exists():
        append("log.md", "# 协调日志（未归档）\n\n")
    append("log.md", f"- {now()} · {line}\n")


# ---- tables ---------------------------------------------------------------
SESS_HEAD = "| 会话 | harness | 模型 | 角色 | 分支 | 范围 | 开始 |\n|---|---|---|---|---|---|---|\n"
CLAIM_HEAD = "| 资源 | 持有者 | 开始 | 说明 |\n|---|---|---|---|\n"


def rows(name: str) -> list[list[str]]:
    out = []
    for line in read(name).splitlines():
        if line.startswith("|") and not line.startswith("|---") and not line.startswith("| 会话") and not line.startswith("| 资源"):
            out.append([c.strip() for c in line.strip("|").split("|")])
    return out


def save_rows(name: str, title: str, head: str, data: list[list[str]]) -> None:
    body = "".join("| " + " | ".join(r) + " |\n" for r in data)
    write(name, f"# {title}\n\n{head}{body}")


def session(name: str) -> list[str] | None:
    return next((r for r in rows("sessions.md") if r[0] == name), None)


def who(name: str) -> str:
    r = session(name)
    return f"{name} ({r[1]}/{r[2]})" if r else name


def current_branch() -> str:
    return subprocess.run(["git", "branch", "--show-current"], capture_output=True, text=True, encoding="utf-8").stdout.strip() or "-"


# ---- commands -------------------------------------------------------------
def cmd_register(a) -> None:
    data = [r for r in rows("sessions.md") if r[0] != a.name]
    role = "协调者" if a.coordinator else a.role
    if a.coordinator:
        holder = next((r[0] for r in data if r[3] == "协调者"), None)
        if holder:
            sys.exit(f"已有协调者：{holder}。先让其 leave，或由用户决定。")
    data.append([a.name, a.harness, a.model, role, current_branch(), a.scope or "-", now()])
    save_rows("sessions.md", "在线会话", SESS_HEAD, data)
    log(f"登记 {a.name}（{a.harness}/{a.model}，{role}，范围 {a.scope or '-'}）")


def cmd_leave(a) -> None:
    held = [r[0] for r in rows("claims.md") if r[1] == a.name]
    if held:
        sys.exit(f"{a.name} 仍持有资源：{', '.join(held)}；先 release。")
    save_rows("sessions.md", "在线会话", SESS_HEAD, [r for r in rows("sessions.md") if r[0] != a.name])
    log(f"{a.name} 离线")


def cmd_claim(a) -> None:
    data = rows("claims.md")
    holder = next((r for r in data if r[0] == a.resource), None)
    if holder and holder[1] != a.name:
        sys.exit(f"{a.resource} 已被 {holder[1]} 占用（自 {holder[2]}）。")
    if not holder:
        data.append([a.resource, a.name, now(), a.note or "-"])
    save_rows("claims.md", "资源占用", CLAIM_HEAD, data)
    log(f"{who(a.name)} 占用 {a.resource}" + (f"：{a.note}" if a.note else ""))


def cmd_release(a) -> None:
    save_rows("claims.md", "资源占用", CLAIM_HEAD,
              [r for r in rows("claims.md") if not (r[0] == a.resource and r[1] == a.name)])
    log(f"{who(a.name)} 释放 {a.resource}")


def next_id() -> str:
    day = datetime.now().strftime("%Y%m%d")
    seen = re.findall(rf"M-{day}-(\d{{3}})", "".join(read(f"inbox/{p.name}") for p in (COORD / "inbox").glob("*.md")) + read("log.md"))
    return f"M-{day}-{max(map(int, seen), default=0) + 1:03d}"


def cmd_post(a) -> None:
    if a.type not in TYPES:
        sys.exit(f"type 只能是 {TYPES}")
    mid = next_id()
    target = "all" if a.to == "all" else a.to
    ref = f" · 关联 {a.ref}" if a.ref else ""
    reply = f" · 回复 {a.reply_to}" if a.reply_to else ""
    append(f"inbox/{target}.md",
           f"\n### {mid} · {a.type} · {who(a.sender)} → {target}{ref}{reply}\n- 时间：{now()}\n- 状态：open\n\n{a.text}\n")
    log(f"{mid} {a.type} {who(a.sender)} → {target}{ref}{reply}：{a.text}")
    print(mid)


def open_messages(box: str) -> list[str]:
    blocks = re.split(r"(?=\n### M-)", read(f"inbox/{box}.md"))
    return [b.strip() for b in blocks if "- 状态：open" in b]


def cmd_inbox(a) -> None:
    msgs = open_messages(a.name) + open_messages("all")  # broadcasts always included
    print("\n\n".join(msgs) if msgs else "（没有未处理的消息）")


def cmd_done(a) -> None:
    for box in [a.name, "all"]:
        text = read(f"inbox/{box}.md")
        pat = re.compile(rf"(### {re.escape(a.id)} .*?\n- 时间：.*?\n)- 状态：open", re.S)
        if pat.search(text):
            write(f"inbox/{box}.md", pat.sub(rf"\1- 状态：done（{who(a.name)} {now()}）", text, count=1))
            log(f"{a.id} 已处理 by {who(a.name)}" + (f"：{a.note}" if a.note else ""))
            return
    sys.exit(f"没找到未处理的 {a.id}")


def cmd_note(a) -> None:
    log(f"[同 harness 消息摘要] {who(a.name)}：{a.text}")


def cmd_status(_) -> None:
    print(read("sessions.md") or "# 在线会话\n\n（无）")
    print(read("claims.md") or "# 资源占用\n\n（无）")
    for p in sorted((COORD / "inbox").glob("*.md")) if (COORD / "inbox").exists() else []:
        n = len(open_messages(p.stem))
        if n:
            print(f"- {p.stem}：{n} 条未处理")


def cmd_archive(_) -> None:
    text = read("log.md")
    entries = [l for l in text.splitlines() if l.startswith("- ")]
    if not entries:
        print("log.md 为空，无需归档")
        return
    dest_dir = ROOT / "docs/handover/comms"
    dest_dir.mkdir(parents=True, exist_ok=True)
    dest = dest_dir / f"{datetime.now():%Y-%m}.md"
    if not dest.exists():
        dest.write_text(f"# 协调记录 {datetime.now():%Y-%m}\n\n> 状态：滚动更新 · 更新：{datetime.now():%Y-%m-%d} · 关联：全部 · "
                        "由 `scripts/coord.py archive` 生成，规则见 agent-collaboration.md §3\n\n", encoding="utf-8")
    body = dest.read_text(encoding="utf-8")
    body = re.sub(r"更新：\d{4}-\d{2}-\d{2}", f"更新：{datetime.now():%Y-%m-%d}", body, count=1)
    dest.write_text(body + "\n".join(entries) + "\n", encoding="utf-8")
    write("log.md", "# 协调日志（未归档）\n\n")
    print(f"已归档 {len(entries)} 条到 {dest.relative_to(ROOT)}；请随本次交接一起提交")


def main() -> None:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    s = sub.add_parser("register"); s.add_argument("--name", required=True); s.add_argument("--harness", required=True)
    s.add_argument("--model", required=True); s.add_argument("--role", default="执行者"); s.add_argument("--scope")
    s.add_argument("--coordinator", action="store_true")
    s = sub.add_parser("leave"); s.add_argument("--name", required=True)
    sub.add_parser("status")
    s = sub.add_parser("claim"); s.add_argument("--name", required=True); s.add_argument("--resource", required=True); s.add_argument("--note")
    s = sub.add_parser("release"); s.add_argument("--name", required=True); s.add_argument("--resource", required=True)
    s = sub.add_parser("post"); s.add_argument("--from", dest="sender", required=True); s.add_argument("--to", required=True)
    s.add_argument("--type", required=True); s.add_argument("--ref"); s.add_argument("--reply-to"); s.add_argument("text")
    s = sub.add_parser("inbox"); s.add_argument("--name", required=True)
    s = sub.add_parser("done"); s.add_argument("--name", required=True); s.add_argument("--id", required=True); s.add_argument("--note")
    s = sub.add_parser("note"); s.add_argument("--name", required=True); s.add_argument("text")
    sub.add_parser("archive")
    a = p.parse_args()
    with locked():
        globals()[f"cmd_{a.cmd}"](a)


if __name__ == "__main__":
    main()
