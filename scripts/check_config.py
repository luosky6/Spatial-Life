# /// script
# requires-python = ">=3.11"
# dependencies = ["pyyaml>=6", "jsonschema>=4.23"]
# ///
"""Validate layered config and content packs against schema/.

For every profile: merge config/defaults/*.yaml <- config/profiles/<profile>.yaml
(<- config/local/local.yaml if present) and validate each section against
schema/config/<section>.schema.json. Also validates content/packs/*/.
Unquoted YAML 1.1 boolean words (on/off/yes/no, any case) are errors: PyYAML reads them
as booleans, the C# loader as strings (S02-Q4). Quote them or use another word.

Usage: uv run scripts/check_config.py
       uv run scripts/check_config.py --fixtures [DIR]
Fixture mode (S02): every <case>.yaml in DIR (default core/tests/fixtures/config-invalid) is
applied as the local layer over defaults + profile `dev`; the sorted key paths of all errors
must equal <case>.expect.json {"errors": [...]}. The C# tests read the same files.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

import yaml
from jsonschema import Draft202012Validator

if hasattr(sys.stdout, "reconfigure"):  # Windows consoles default to a legacy code page
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")

ROOT = Path(__file__).resolve().parent.parent
SECRET_LIKE = re.compile(r"\b(sk-[A-Za-z0-9]{16,}|AKIA[0-9A-Z]{16})\b")


def load(path: Path) -> dict:
    data = yaml.safe_load(path.read_text(encoding="utf-8")) or {}
    if not isinstance(data, dict):
        raise SystemExit(f"{path}: top level must be a mapping")
    return data


def merge(base: dict, over: dict, where: str, errors: list | None = None, path: str = "") -> dict:
    """Object keys merge deeply, scalars and arrays replace. Unknown keys raise, or are
    collected as (key path, message) in `errors` when given (fixture mode)."""
    out = dict(base)
    for key, value in over.items():
        key_path = f"{path}.{key}" if path else str(key)
        if key not in base:
            message = f"unknown key '{key}' (add it to config/defaults first)"
            if errors is None:
                raise SystemExit(f"{where}: {message}")
            errors.append((key_path, message))
            continue
        if isinstance(value, dict) and isinstance(base[key], dict):
            out[key] = merge(base[key], value, f"{where}.{key}", errors, key_path)
        else:
            out[key] = value
    return out


YAML11_BOOL_WORDS = {"on", "off", "yes", "no"}


def scan_scalars(node, path: str = ""):
    """Yield (key path, scalar node) for every scalar of a composed YAML tree; a mapping key
    is reported at the path it would have as a key."""
    if isinstance(node, yaml.ScalarNode):
        yield path, node
    elif isinstance(node, yaml.MappingNode):
        for k, v in node.value:
            key = str(k.value) if isinstance(k, yaml.ScalarNode) else "?"
            sub = f"{path}.{key}" if path else key
            if isinstance(k, yaml.ScalarNode):
                yield sub, k
            yield from scan_scalars(v, sub)
    elif isinstance(node, yaml.SequenceNode):
        for i, item in enumerate(node.value):
            yield from scan_scalars(item, f"{path}[{i}]")


def duplicate_keys(node, path: str = ""):
    """Yield the key path of every repeated mapping key (PyYAML would silently keep the last one)."""
    if isinstance(node, yaml.MappingNode):
        seen: set[str] = set()
        for k, v in node.value:
            key = str(k.value) if isinstance(k, yaml.ScalarNode) else "?"
            sub = f"{path}.{key}" if path else key
            if key in seen:
                yield sub
            seen.add(key)
            yield from duplicate_keys(v, sub)
    elif isinstance(node, yaml.SequenceNode):
        for i, item in enumerate(node.value):
            yield from duplicate_keys(item, f"{path}[{i}]")


def text_problems(text: str) -> list[tuple[str, str]]:
    """Key-path / message problems found by scanning scalars: YAML 1.1 bool words and
    secret-looking values. A YAML syntax error is reported with an empty key path."""
    try:
        root = yaml.compose(text)
    except yaml.YAMLError as e:
        mark = getattr(e, "problem_mark", None)
        return [("", f"YAML syntax error at line {mark.line + 1}" if mark else "YAML syntax error")]
    out: list[tuple[str, str]] = [(p, "duplicate key") for p in (duplicate_keys(root) if root is not None else [])]
    for path, node in scan_scalars(root) if root is not None else []:
        if node.style is None and node.tag == "tag:yaml.org,2002:bool" and node.value.lower() in YAML11_BOOL_WORDS:
            out.append((path, f"unquoted '{node.value}' is a YAML 1.1 boolean; quote it or use another word"))
        elif SECRET_LIKE.search(node.value):
            out.append((path, "looks like a plaintext secret; use secret:// references"))
    return out


def validate(instance: dict, schema_path: Path, label: str) -> list[str]:
    schema = json.loads(schema_path.read_text(encoding="utf-8"))
    return [f"{label}: {'/'.join(map(str, e.path)) or '<root>'}: {e.message}"
            for e in Draft202012Validator(schema).iter_errors(instance)]


def schema_errors(instance: dict, schema_path: Path) -> list[tuple[str, str]]:
    """(key path, message) per violation; additionalProperties / required report the
    property itself, so the paths match the C# validator."""
    schema = json.loads(schema_path.read_text(encoding="utf-8"))
    out: list[tuple[str, str]] = []
    for e in Draft202012Validator(schema).iter_errors(instance):
        base = ""
        for part in e.path:
            base = f"{base}[{part}]" if isinstance(part, int) else (f"{base}.{part}" if base else str(part))
        if e.validator in ("additionalProperties", "required"):
            names = re.findall(r"'([^']+)'", e.message.split(" were unexpected")[0].split(" is a required")[0])
            out += [(f"{base}.{n}" if base else n, e.message) for n in names] or [(base, e.message)]
        else:
            out.append((base, e.message))
    return out


def run_fixtures(directory: Path) -> int:
    defaults: dict = {}
    for f in sorted((ROOT / "config/defaults").glob("*.yaml")):
        defaults.update(load(f))
    base = merge(defaults, load(ROOT / "config/profiles/dev.yaml"), "dev.yaml")
    cases = sorted(directory.glob("*.yaml"))
    failures = 0
    for case in cases:
        text = case.read_text(encoding="utf-8")
        found = [p for p, _ in text_problems(text)]
        try:
            over = yaml.safe_load(text) or {}
        except yaml.YAMLError:
            over = None
        if isinstance(over, dict):
            merge_errors: list = []
            merged = merge(base, over, case.name, merge_errors)
            found += [p for p, _ in merge_errors]
            for section, body in merged.items():
                found += [f"{section}.{p}" if p else section
                          for p, _ in schema_errors(body, ROOT / f"schema/config/{section}.schema.json")]
        expect = sorted(set(json.loads(case.with_suffix(".expect.json").read_text(encoding="utf-8"))["errors"]))
        got = sorted(set(found))
        if got != expect:
            failures += 1
            print(f"ERROR {case.name}: expected {expect}, got {got}")
    print(f"check_config fixtures: {len(cases)} case(s), {failures} mismatch(es)")
    return 1 if failures or not cases else 0


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--fixtures", nargs="?", const="core/tests/fixtures/config-invalid", metavar="DIR")
    args = parser.parse_args()
    if args.fixtures:
        return run_fixtures(ROOT / args.fixtures)

    errors: list[str] = []
    for f in [*ROOT.glob("config/**/*.yaml"), *ROOT.glob("content/**/*.yaml")]:
        text = f.read_text(encoding="utf-8")
        if SECRET_LIKE.search(text):
            errors.append(f"{f.relative_to(ROOT)}: looks like a plaintext secret; use secret:// references")
        errors += [f"{f.relative_to(ROOT)}: {p or '<root>'}: {m}" for p, m in text_problems(text)
                   if "YAML 1.1" in m or m == "duplicate key"]

    defaults: dict = {}
    for f in sorted((ROOT / "config/defaults").glob("*.yaml")):
        data = load(f)
        if len(data) != 1:
            errors.append(f"{f.name}: must contain exactly one top-level section")
        overlap = set(data) & set(defaults)
        if overlap:
            errors.append(f"{f.name}: section {overlap} defined twice")
        defaults.update(data)

    local = ROOT / "config/local/local.yaml"
    for profile in sorted((ROOT / "config/profiles").glob("*.yaml")):
        merged = merge(defaults, load(profile), profile.name)
        if local.exists():
            merged = merge(merged, load(local), "local.yaml")
        for section, body in merged.items():
            schema = ROOT / f"schema/config/{section}.schema.json"
            if not schema.exists():
                errors.append(f"section '{section}' has no schema at {schema.relative_to(ROOT)}")
                continue
            errors += validate(body, schema, f"{profile.stem}:{section}")

    for pack in sorted((ROOT / "content/packs").glob("*/pack.yaml")):
        errors += validate(load(pack), ROOT / "schema/content/pack.schema.json", str(pack.relative_to(ROOT)))
        persona = pack.parent / load(pack)["pack"]["persona"]
        errors += validate(load(persona), ROOT / "schema/content/persona.schema.json", str(persona.relative_to(ROOT)))

    for e in errors:
        print(f"ERROR {e}")
    print(f"check_config: {len(errors)} error(s)")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
