# /// script
# requires-python = ">=3.11"
# dependencies = ["pyyaml>=6", "jsonschema>=4.23"]
# ///
"""Validate layered config and content packs against schema/.

For every profile: merge config/defaults/*.yaml <- config/profiles/<profile>.yaml
(<- config/local/local.yaml if present) and validate each section against
schema/config/<section>.schema.json. Also validates content/packs/*/.
Usage: uv run scripts/check_config.py
"""
from __future__ import annotations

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


def merge(base: dict, over: dict, where: str) -> dict:
    out = dict(base)
    for key, value in over.items():
        if key not in base:
            raise SystemExit(f"{where}: unknown key '{key}' (add it to config/defaults first)")
        if isinstance(value, dict) and isinstance(base[key], dict):
            out[key] = merge(base[key], value, f"{where}.{key}")
        else:
            out[key] = value
    return out


def validate(instance: dict, schema_path: Path, label: str) -> list[str]:
    schema = json.loads(schema_path.read_text(encoding="utf-8"))
    return [f"{label}: {'/'.join(map(str, e.path)) or '<root>'}: {e.message}"
            for e in Draft202012Validator(schema).iter_errors(instance)]


def main() -> int:
    errors: list[str] = []
    for f in [*ROOT.glob("config/**/*.yaml"), *ROOT.glob("content/**/*.yaml")]:
        if SECRET_LIKE.search(f.read_text(encoding="utf-8")):
            errors.append(f"{f.relative_to(ROOT)}: looks like a plaintext secret; use secret:// references")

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
