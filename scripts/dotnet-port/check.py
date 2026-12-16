# /// script
# requires-python = ">=3.12"
# dependencies = [
#   "tree-sitter==0.27.0",
#   "tree-sitter-java==0.23.5",
#   "pyyaml==6.0.5",
# ]
# ///
"""Check the port ledger against the Java inventory and the C# under backend-dotnet/ (plan 025 §7, D18).

Fails (exit 1) when, for the selected modules (all when --module is not given):
  1. a Java type in java-inventory.tsv has no ledger row;
  2. a ported/generated/scaffolded row names a .NET type not declared under backend-dotnet/src or
     backend-dotnet/tests;
  3. a dropped row has no note;
  4. with --strict, a row is still pending — or is ported/generated/scaffolded with no dotnet_type;
and, always, when a row's disposition is not one of the five, or a java_type has two rows.

Prints per-module counts and, as information only, the contract operations with no Java method and
ledger rows whose Java type has left the inventory.

Usage: uv run scripts/dotnet-port/check.py [--module tenancy,storage] [--strict] [--root <repo>]
Exit: 0 clean · 1 failures · 2 usage (unknown module, inventory not generated).
"""

from __future__ import annotations

import argparse
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import _tsv  # noqa: E402

PORT = Path("backend-dotnet/port")
CS_ROOTS = (Path("backend-dotnet/src"), Path("backend-dotnet/tests"))
_SKIP_DIRS = {"bin", "obj"}

_COMMENT = re.compile(r"//[^\n]*|/\*.*?\*/", re.DOTALL)
_NAMESPACE = re.compile(r"\bnamespace\s+([A-Za-z_][\w.]*)\s*[;{]")
_DECL = re.compile(r"\b(?:class|record|struct|interface|enum)\s+(?:class\s+|struct\s+)?([A-Za-z_]\w*)")
_GENERIC = re.compile(r"<[^<>]*>|`\d+")


def strip_generics(name: str) -> str:
    prev = None
    while prev != name:
        prev, name = name, _GENERIC.sub("", name)
    return name.replace("+", ".").strip()


def csharp_declarations(root: Path) -> set[str]:
    """`Namespace.Name` for every class/record/struct/interface/enum under the C# roots. Regex, not a
    parser: a nested type is declared as `Namespace.Inner` and matched by `is_declared`."""
    found: set[str] = set()
    for rel in CS_ROOTS:
        base = root / rel
        if not base.exists():
            continue
        for path in base.rglob("*.cs"):
            if _SKIP_DIRS & set(path.relative_to(base).parts):
                continue
            text = _COMMENT.sub("", path.read_text(encoding="utf-8", errors="replace"))
            spans = [(m.start(), m.group(1)) for m in _NAMESPACE.finditer(text)]
            for m in _DECL.finditer(text):
                ns = ""
                for start, name in spans:
                    if start < m.start():
                        ns = name
                found.add(f"{ns}.{m.group(1)}" if ns else m.group(1))
    return found


def is_declared(dotnet_type: str, declared: set[str]) -> bool:
    """`A.B.Outer.Inner` is declared when `A.B.Outer` and `A.B.Inner` both are (one namespace)."""
    name = strip_generics(dotnet_type)
    if name in declared:
        return True
    parts = name.split(".")
    for i in range(1, len(parts)):
        ns, types = ".".join(parts[:i]), parts[i:]
        if all(f"{ns}.{t}" in declared for t in types):
            return True
    return False


def run(root: Path, modules: list[str] | None, strict: bool, out=None) -> int:
    out = out if out is not None else sys.stdout  # read at call time, so a redirected stdout is honoured
    port = root / PORT
    inv_path, ledger_path, map_path = port / "java-inventory.tsv", port / "ledger.tsv", port / "endpoint-map.tsv"
    for p in (inv_path, ledger_path):
        if not p.exists():
            print(f"error: {p.relative_to(root)} is missing; run `uv run scripts/dotnet-port/inventory.py`",
                  file=sys.stderr)
            return 2
    inventory = _tsv.read(inv_path)
    ledger = _tsv.read(ledger_path)
    module_of = {r["java_type"]: r["module"] for r in inventory}
    known_modules = set(module_of.values()) | {r.get("module", "") for r in ledger}
    if modules:
        unknown = [m for m in modules if m not in known_modules]
        if unknown:
            print(f"error: unknown module(s) {', '.join(unknown)}; known: {', '.join(sorted(known_modules))}",
                  file=sys.stderr)
            return 2
    selected = set(modules) if modules else known_modules

    def module(row: dict[str, str]) -> str:
        return module_of.get(row["java_type"]) or row.get("module", "")

    failures: list[str] = []
    rows_by_type: dict[str, list[dict[str, str]]] = defaultdict(list)
    for r in ledger:
        rows_by_type[r["java_type"]].append(r)

    for java_type, mod in module_of.items():
        if mod in selected and java_type not in rows_by_type:
            failures.append(f"no ledger row: {java_type}")

    declared = csharp_declarations(root)
    for java_type, rows in rows_by_type.items():
        if module(rows[0]) not in selected:
            continue
        if len(rows) > 1:
            failures.append(f"{len(rows)} ledger rows: {java_type}")
        for r in rows:
            disp, dotnet, note = r.get("disposition", ""), r.get("dotnet_type", "").strip(), r.get("note", "").strip()
            if disp not in _tsv.DISPOSITIONS:
                failures.append(f"unknown disposition '{disp}': {java_type}")
            elif disp in _tsv.DONE and dotnet and not is_declared(dotnet, declared):
                failures.append(f"{disp} names {dotnet}, declared nowhere under backend-dotnet/src or tests: {java_type}")
            elif disp in _tsv.DONE and not dotnet and strict:
                failures.append(f"{disp} with no dotnet_type: {java_type}")
            elif disp == "dropped" and not note:
                failures.append(f"dropped with no note: {java_type}")
            elif disp == "pending" and strict:
                failures.append(f"pending: {java_type}")

    counts: dict[str, Counter[str]] = defaultdict(Counter)
    for r in ledger:
        mod = module(r)
        if mod in selected:
            counts[mod][r.get("disposition", "")] += 1
            counts[mod]["rows"] += 1
    columns = ["rows", *_tsv.DISPOSITIONS]
    print("module".ljust(14) + "".join(c.rjust(11) for c in columns), file=out)
    total: Counter[str] = Counter()
    for mod in sorted(counts):
        total.update(counts[mod])
        print(mod.ljust(14) + "".join(str(counts[mod][c]).rjust(11) for c in columns), file=out)
    print("total".ljust(14) + "".join(str(total[c]).rjust(11) for c in columns), file=out)

    stale = sorted(t for t in rows_by_type if t not in module_of and module(rows_by_type[t][0]) in selected)
    if stale:
        print(f"\nnote: {len(stale)} ledger row(s) name a Java type no longer in the inventory:", file=out)
        for t in stale:
            print(f"  {t}", file=out)

    if map_path.exists():
        endpoints = _tsv.read(map_path)
        ops = [e for e in endpoints if e.get("section") == "contract"]
        unmapped = [e for e in ops if not e.get("java_method")]
        print(f"\nendpoint map: {len(ops) - len(unmapped)}/{len(ops)} contract operations have a Java method",
              file=out)
        for e in unmapped:
            print(f"  no Java method: {e['method']} {e['path']} ({e.get('operation_id') or 'no operationId'})", file=out)

    if failures:
        print(f"\nFAILED — {len(failures)} problem(s):", file=out)
        for f in failures:
            print(f"  {f}", file=out)
        return 1
    print("\nok" + (" (strict)" if strict else ""), file=out)
    return 0


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--module", help="comma-separated modules to check (default: all)")
    ap.add_argument("--strict", action="store_true", help="also fail on pending rows of the selected modules")
    ap.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[2],
                    help="repository root (default: this checkout)")
    args = ap.parse_args(argv)
    modules = [m.strip() for m in args.module.split(",") if m.strip()] if args.module else None
    return run(args.root.resolve(), modules, args.strict)


if __name__ == "__main__":
    sys.exit(main())
