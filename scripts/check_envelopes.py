# /// script
# requires-python = ">=3.11"
# dependencies = ["jsonschema>=4.23"]
# ///
"""Validate event-envelope samples against schema/events/event-envelope.schema.json (S01-AC-06, AC-07).

Default: every file under schema/events/fixtures/envelope/valid/ must pass and every file under
invalid/ must fail. The C# tests read the same fixtures and must reach the same verdicts.
--generated DIR: every *.json in DIR (written by the C# AC-07 test) must pass; DIR must not be empty.
Usage: uv run scripts/check_envelopes.py [--generated core/artifacts/envelope-samples]
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

from jsonschema import Draft202012Validator

if hasattr(sys.stdout, "reconfigure"):  # Windows consoles default to a legacy code page
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")

ROOT = Path(__file__).resolve().parent.parent
SCHEMA = ROOT / "schema/events/event-envelope.schema.json"
FIXTURES = ROOT / "schema/events/fixtures/envelope"


def errors_of(validator: Draft202012Validator, path: Path) -> list[str]:
    try:
        instance = json.loads(path.read_text(encoding="utf-8"))
    except json.JSONDecodeError as e:
        return [f"not JSON: {e}"]
    return [f"{'/'.join(map(str, e.path)) or '<root>'}: {e.message}" for e in validator.iter_errors(instance)]


def main() -> int:
    validator = Draft202012Validator(json.loads(SCHEMA.read_text(encoding="utf-8")))
    problems: list[str] = []
    if len(sys.argv) == 3 and sys.argv[1] == "--generated":
        folder = (ROOT / sys.argv[2]).resolve()
        files = sorted(folder.glob("*.json")) if folder.is_dir() else []
        if not files:
            problems.append(f"{sys.argv[2]}: no generated samples (run the core tests first)")
        for f in files:
            problems += [f"{f.name}: {e}" for e in errors_of(validator, f)]
        label = f"{len(files)} generated"
    elif len(sys.argv) == 1:
        valid = sorted((FIXTURES / "valid").glob("*.json"))
        invalid = sorted((FIXTURES / "invalid").glob("*.json"))
        if not valid or not invalid:
            problems.append(f"{FIXTURES.relative_to(ROOT)}: needs both valid/ and invalid/ samples")
        for f in valid:
            problems += [f"valid/{f.name} should pass: {e}" for e in errors_of(validator, f)]
        for f in invalid:
            if not errors_of(validator, f):
                problems.append(f"invalid/{f.name} should fail but passes")
        label = f"{len(valid)} valid + {len(invalid)} invalid fixtures"
    else:
        print(__doc__)
        return 2
    for p in problems:
        print(f"ERROR {p}")
    print(f"check_envelopes: {label}, {len(problems)} error(s)")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
