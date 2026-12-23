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
SECRET_LIKE = re.compile(r"\b(sk-[A-Za-z0-9_-]{16,}|AKIA[0-9A-Z]{16})")  # keep in sync with FileScanner.cs
REDACTED_KEY = "<redacted-key>"

# Plain scalars that YAML 1.1 and 1.2 parsers read differently (or that PyYAML reads as a number or timestamp
# although we treat them as strings). Quote them. Keep in sync with ScalarResolver.IsAmbiguous in the C# loader.
AMBIGUOUS = [re.compile(p) for p in (
    r"^[-+]?0[0-9]+$",                                               # leading zero (octal in YAML 1.1)
    r"^[-+]?[0-9][0-9_]*(\.[0-9_]*)?$",                              # digits with underscores (checked for '_' below)
    r"^[-+]?0[xX][0-9a-fA-F_]+$", r"^[-+]?0[bB][01_]+$", r"^[-+]?0[oO][0-7_]+$",
    r"^[-+]?[0-9][0-9_]*(:[0-5]?[0-9])+(\.[0-9_]*)?$",                # sexagesimal, e.g. 22:00
    r"^[0-9]{4}-[0-9]{2}-[0-9]{2}$",                                 # date
    r"^[0-9]{4}-[0-9]{1,2}-[0-9]{1,2}([Tt]|[ \t]+)[0-9]{1,2}:[0-9]{2}:[0-9]{2}(\.[0-9]*)?(\s*(Z|[-+][0-9]{1,2}(:[0-9]{2})?))?$",
    r"^[-+]?\.(inf|Inf|INF)$", r"^\.(nan|NaN|NAN)$",
    r"^[-+]?([0-9]+\.?[0-9]*|\.[0-9]+)[eE][-+]?[0-9]+$",             # exponent notation
    r"^=$",
)]


def is_ambiguous(value: str) -> bool:
    if re.fullmatch(r"[-+]?[0-9]+", value) and not -(2**63) <= int(value) < 2**63:
        return True                                                  # does not fit a 64-bit integer
    if AMBIGUOUS[1].match(value) and "_" not in value:
        return False                                                 # plain decimal numbers are fine
    return any(rx.match(value) for rx in AMBIGUOUS)


def safe_key(key) -> str:
    """Keys are echoed in error messages; a key that looks like an API key (e.g. a missing space after the colon) never is."""
    return REDACTED_KEY if SECRET_LIKE.search(str(key)) else str(key)


def load(path: Path) -> dict:
    try:
        data = yaml.safe_load(path.read_text(encoding="utf-8")) or {}
    except yaml.YAMLError as e:
        mark = getattr(e, "problem_mark", None)
        where = f":{mark.line + 1}" if mark else ""
        raise SystemExit(f"{path}{where}: YAML syntax error")      # never echo the parser's text, it may quote the file
    except UnicodeDecodeError:
        raise SystemExit(f"{path}: not valid UTF-8")
    if not isinstance(data, dict):
        raise SystemExit(f"{path}: top level must be a mapping")
    return data


def merge(base: dict, over: dict, where: str, errors: list | None = None, path: str = "") -> dict:
    """Object keys merge deeply, scalars and arrays replace. Unknown keys raise, or are
    collected as (key path, message) in `errors` when given (fixture mode)."""
    out = dict(base)
    for key, value in over.items():
        key_path = f"{path}.{safe_key(key)}" if path else safe_key(key)
        if key not in base:
            message = f"unknown key '{safe_key(key)}' (add it to config/defaults first)"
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
    """Yield (key path, scalar node, is_key) for every scalar of a composed YAML tree."""
    if isinstance(node, yaml.ScalarNode):
        yield path, node, False
    elif isinstance(node, yaml.MappingNode):
        for k, v in node.value:
            key = safe_key(k.value) if isinstance(k, yaml.ScalarNode) else "?"
            sub = f"{path}.{key}" if path else key
            if isinstance(k, yaml.ScalarNode):
                yield sub, k, True
            yield from scan_scalars(v, sub)
    elif isinstance(node, yaml.SequenceNode):
        for i, item in enumerate(node.value):
            yield from scan_scalars(item, f"{path}[{i}]")


def duplicate_keys(node, path: str = ""):
    """Yield the key path of every repeated mapping key (PyYAML would silently keep the last one)."""
    if isinstance(node, yaml.MappingNode):
        seen: set[str] = set()
        for k, v in node.value:
            key = safe_key(k.value) if isinstance(k, yaml.ScalarNode) else "?"
            sub = f"{path}.{key}" if path else key
            if key in seen:
                yield sub
            seen.add(key)
            yield from duplicate_keys(v, sub)
    elif isinstance(node, yaml.SequenceNode):
        for i, item in enumerate(node.value):
            yield from duplicate_keys(item, f"{path}[{i}]")


def structure_problems(text: str) -> list[tuple[str, str]]:
    """Anchors, aliases and explicit tags are not supported; reported with an empty key path (like the C# reader)."""
    out: list[tuple[str, str]] = []
    for ev in yaml.parse(text):
        if isinstance(ev, yaml.AliasEvent):
            out.append(("", "anchors and aliases are not supported"))
        elif getattr(ev, "anchor", None) or getattr(ev, "tag", None):
            out.append(("", "anchors and tags are not supported"))
    return out


def text_problems(text: str) -> list[tuple[str, str]]:
    """Key-path / message problems found by scanning the file. A YAML syntax error is reported with an empty key path.
    Messages never contain scalar text."""
    try:
        root = yaml.compose(text)
        out: list[tuple[str, str]] = structure_problems(text)
    except yaml.YAMLError as e:
        mark = getattr(e, "problem_mark", None)
        return [("", f"YAML syntax error at line {mark.line + 1}" if mark else "YAML syntax error")]
    out += [(p, "duplicate key") for p in (duplicate_keys(root) if root is not None else [])]
    for path, node, is_key in scan_scalars(root) if root is not None else []:
        plain = node.style is None
        if plain and is_key and node.value == "<<":
            out.append((path, "merge keys are not supported"))
        elif plain and node.tag == "tag:yaml.org,2002:bool" and node.value.lower() in YAML11_BOOL_WORDS:
            out.append((path, f"unquoted '{node.value}' is a YAML 1.1 boolean; quote it or use another word"))
        elif SECRET_LIKE.search(node.value):
            out.append((path, "looks like a plaintext secret; use secret:// references"))
        elif plain and not is_key and is_ambiguous(node.value):
            out.append((path, "ambiguous plain value (YAML versions disagree on how to read it); put it in quotes"))
    return out


def rule_message(e) -> str:
    """The violated rule only; never the offending value (it may be a secret)."""
    v = e.validator
    if v == "type":
        return f"must be of type {e.validator_value}"
    if v == "enum":
        return "must be one of " + json.dumps(e.validator_value)
    if v == "const":
        return "must be " + json.dumps(e.validator_value)
    if v == "pattern":
        return "does not match the required pattern"
    if v in ("minimum", "maximum", "minItems", "maxItems"):
        return f"violates {v} {e.validator_value}"
    return f"violates {v}"


def schema_errors(instance: dict, schema_path: Path) -> list[tuple[str, str]]:
    """(key path, message) per violation; additionalProperties / required report the
    property itself, so the paths match the C# validator."""
    schema = json.loads(schema_path.read_text(encoding="utf-8"))
    out: list[tuple[str, str]] = []
    for e in Draft202012Validator(schema).iter_errors(instance):
        base = ""
        for part in e.path:
            base = f"{base}[{part}]" if isinstance(part, int) else (f"{base}.{safe_key(part)}" if base else safe_key(part))
        if e.validator == "additionalProperties":
            known = e.schema.get("properties", {})
            names = [safe_key(k) for k in e.instance if k not in known]
            out += [(f"{base}.{n}" if base else n, "unknown key") for n in names]
        elif e.validator == "required":
            out += [(f"{base}.{n}" if base else n, "missing required key") for n in e.validator_value if n not in e.instance]
        else:
            out.append((base, rule_message(e)))
    return out


def validate(instance: dict, schema_path: Path, label: str) -> list[str]:
    return [f"{label}: {p or '<root>'}: {m}" for p, m in schema_errors(instance, schema_path)]


def run_fixtures(directory: Path) -> int:
    defaults: dict = {}
    for f in sorted((ROOT / "config/defaults").glob("*.yaml")):
        defaults.update(load(f))
    base = merge(defaults, load(ROOT / "config/profiles/dev.yaml"), "dev.yaml")
    cases = sorted(directory.glob("*.yaml"))
    failures = 0
    for case in cases:
        text = case.read_text(encoding="utf-8")
        problems = text_problems(text)
        found = [p for p, _ in problems]
        try:
            over = yaml.safe_load(text) or {}
        except yaml.YAMLError:
            over = None
        if any(p == "" for p, _ in problems):
            over = None                    # syntax / anchor / tag problems: the C# reader stops there too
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
        problems = text_problems(text)
        errors += [f"{f.relative_to(ROOT)}: {p or '<root>'}: {m}" for p, m in problems]
        # Comments are not scalars, so a key pasted into a comment is only found by scanning the raw text (file and line only).
        flagged_lines = {i for i, line in enumerate(text.splitlines(), 1) if SECRET_LIKE.search(line)}
        already = any("plaintext secret" in m for _, m in problems)
        for i in sorted(flagged_lines):
            if not already or "#" in text.splitlines()[i - 1]:
                errors.append(f"{f.relative_to(ROOT)}:{i}: looks like a plaintext secret (possibly in a comment); remove it and use secret:// references")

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
